using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Agent;

public sealed record AnalysisOutcome(AnalysisResult Analysis, RunInfo Run);

public sealed record DraftOutcome(string Text, string Language, bool GuardTriggered, double GuardConfidence, RunInfo Run);

public sealed class LlmNotConfiguredException()
    : Exception("OPENROUTER_API_KEY is not set on the server.");

public sealed class LlmFailedException(string message) : Exception(message);

/// <summary>
/// The two model roles of the assistant: the analyst (what each thread expects) and the writer (a draft reply).
/// Each role has a chain agent — the free model with the paid model as OpenRouter fallback — and a paid-only
/// agent that takes over when the chain keeps returning unusable output.
/// </summary>
public sealed partial class MailAgents
{
    private sealed record Stage(ChatClientAgent Agent, CapturingChatClient Capture, bool Fallback);

    private sealed record CallMeta(string Model, string? Provider, bool ZeroUsage);

    private readonly LlmOptions _options;
    private readonly DecisionVerifier _verifier;

    /// <summary>One model call at a time: each stage reuses its capture, and it keeps inside the free plan's per-minute limit.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    private readonly Stage? _analystChain;
    private readonly Stage? _analystPaid;
    private readonly Stage? _writerChain;
    private readonly Stage? _writerPaid;
    private readonly string? _chainModels;

    public bool IsConfigured => _analystChain is not null;

    public MailAgents(LlmOptions options, DecisionVerifier verifier)
    {
        _options = options;
        _verifier = verifier;
        if (!options.IsConfigured)
        {
            return;
        }

        _chainModels = JsonSerializer.Serialize(new[] { options.PrimaryModel, options.FallbackModel });
        _analystChain = Create(Prompts.Analyst, "analyst", fallback: false);
        _analystPaid = Create(Prompts.Analyst, "analyst-paid", fallback: true);
        _writerChain = Create(Prompts.Writer, "writer", fallback: false);
        _writerPaid = Create(Prompts.Writer, "writer-paid", fallback: true);
    }

    /// <summary>
    /// Asks the analyst for every thread, checks the answer, asks once more with the problems listed,
    /// then switches to the paid model. Throws <see cref="LlmFailedException"/> when nothing usable comes back.
    /// </summary>
    public async Task<AnalysisOutcome> AnalyzeAsync(IReadOnlyList<MailThread> threads, TimeOnly now, DateOnly today, CancellationToken ct)
    {
        EnsureConfigured();
        var prompt = Prompts.Analysis(threads, now, today);
        IReadOnlyList<string> problems = [];
        var clock = Stopwatch.StartNew();
        var attempts = 0;

        foreach (var stage in new[] { _analystChain!, _analystPaid! })
        {
            for (var round = 0; round < 2; round++)
            {
                attempts++;
                AnalysisResult result;
                CallMeta meta;
                try
                {
                    (result, meta) = await TypedAsync(stage, round == 0 ? prompt : prompt + Prompts.Repair(problems), ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    // The agent itself failed (rate limit, timeout, refused key): do not retry it, move to the next one.
                    problems = [$"the previous call failed ({e.GetType().Name}: {e.Message})"];
                    break;
                }

                var found = OutputValidator.Validate(result, threads, today);
                if (found.Count == 0)
                {
                    return new AnalysisOutcome(result, ToRun(clock, meta, stage, attempts));
                }

                problems = found;
            }
        }

        throw new LlmFailedException("The analyst returned no usable answer: " + string.Join("; ", problems));
    }

    /// <summary>
    /// Writes a draft for one thread. The commitment guard gets one rewrite; if phrases remain, the draft is
    /// returned with <see cref="DraftOutcome.GuardTriggered"/> set so the UI can warn the user.
    /// </summary>
    public async Task<DraftOutcome> DraftAsync(
        MailThread thread, TimeOnly now, DateOnly today, VerifiedDeadline? deadline, CancellationToken ct)
    {
        EnsureConfigured();
        var language = LanguageDetector.Detect(string.Join('\n', thread.Emails.Select(e => e.Body)));
        var prompt = Prompts.Draft(thread, language, now, today, deadline);
        var clock = Stopwatch.StartNew();
        var attempts = 0;

        foreach (var stage in new[] { _writerChain!, _writerPaid! })
        {
            attempts++;
            string text;
            CallMeta meta;
            try
            {
                (text, meta) = await TextAsync(stage, prompt, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                continue;
            }

            var probability = await _verifier.CommitmentAsync(text, ct);
            var band = DecisionVerifier.Band(probability);
            if (band != DecisionBand.No || LanguageDetector.Detect(text) != language)
            {
                attempts++;
                var note = band != DecisionBand.No ? Prompts.Rewrite() : Prompts.Translate(language);
                try
                {
                    (text, meta) = await TextAsync(stage, prompt + note, ct);
                    if (band != DecisionBand.No)
                    {
                        probability = await _verifier.CommitmentAsync(text, ct);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    // Keep the first draft; the probability still decides whether the UI warns.
                }
            }

            return new DraftOutcome(
                text, language, DecisionVerifier.Band(probability) != DecisionBand.No, probability,
                ToRun(clock, meta, stage, attempts));
        }

        throw new LlmFailedException("The writer returned no draft.");
    }

    private Stage Create(string instructions, string name, bool fallback)
    {
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(_options.Endpoint) };
        clientOptions.AddPolicy(new OpenRouterHeadersPolicy(_options.CacheTtlSeconds), PipelinePosition.PerCall);

        var openAi = new OpenAIClient(new ApiKeyCredential(_options.ApiKey), clientOptions);
        var model = fallback ? _options.FallbackModel : _options.PrimaryModel;
        var capture = new CapturingChatClient(openAi.GetChatClient(model).AsIChatClient());
        return new Stage(capture.AsAIAgent(instructions, name: name), capture, fallback);
    }

    private Task<(AnalysisResult Value, CallMeta Meta)> TypedAsync(Stage stage, string prompt, CancellationToken ct) =>
        UnderGateAsync(
            stage,
            async token => (await stage.Agent.RunAsync<AnalysisResult>(prompt, options: RunOptions(stage, 0.2f), cancellationToken: token)).Result,
            ct);

    private Task<(string Value, CallMeta Meta)> TextAsync(Stage stage, string prompt, CancellationToken ct) =>
        UnderGateAsync(
            stage,
            async token => Clean((await stage.Agent.RunAsync(prompt, options: RunOptions(stage, 0.3f), cancellationToken: token)).Text),
            ct);

    private async Task<(T Value, CallMeta Meta)> UnderGateAsync<T>(Stage stage, Func<CancellationToken, Task<T>> call, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.CallTimeout);
        await _gate.WaitAsync(timeout.Token);
        try
        {
            return (await call(timeout.Token), Meta(stage.Capture));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Per-call options. The raw representation carries the OpenRouter routing fields that the OpenAI SDK does not model:
    /// cheapest provider first, and on chain agents the paid model as an automatic fallback.
    /// </summary>
    private ChatClientAgentRunOptions RunOptions(Stage stage, float temperature) => new(new ChatOptions
    {
        Temperature = temperature,
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
        RawRepresentationFactory = _ =>
        {
            var raw = new ChatCompletionOptions();
            raw.Patch.Set("$.provider"u8, BinaryData.FromString("""{"sort":"price"}"""));
            if (!stage.Fallback && _chainModels is not null)
            {
                raw.Patch.Set("$.models"u8, BinaryData.FromString(_chainModels));
            }

            return raw;
        },
    });

    private static CallMeta Meta(CapturingChatClient capture)
    {
        var response = capture.Last;
        string? provider = null;
        if (response?.RawRepresentation is ChatCompletion completion)
        {
            provider = completion.Patch.GetString("$.provider"u8);
        }

        return new CallMeta(response?.ModelId ?? "", provider, response?.Usage is { TotalTokenCount: 0 });
    }

    private RunInfo ToRun(Stopwatch clock, CallMeta meta, Stage stage, int attempts)
    {
        // The chain may be served by the paid model without telling us in any other way; compare the model ids.
        var primaryFamily = _options.PrimaryModel.Split(':')[0];
        var servedByFallback = stage.Fallback || (meta.Model.Length > 0 && !meta.Model.StartsWith(primaryFamily, StringComparison.Ordinal));
        var model = meta.Model.Length > 0 ? meta.Model : (stage.Fallback ? _options.FallbackModel : _options.PrimaryModel);

        return new RunInfo(
            (int)clock.Elapsed.TotalMilliseconds,
            ShortModelName(model),
            meta.Provider,
            FromCache: meta.ZeroUsage,
            UsedFallback: servedByFallback,
            Attempts: attempts);
    }

    /// <summary>"deepseek/deepseek-v4.1-flash-1214" becomes "deepseek-v4.1-flash-1214".</summary>
    internal static string ShortModelName(string model)
    {
        var slash = model.IndexOf('/');
        return slash >= 0 ? model[(slash + 1)..] : model;
    }

    /// <summary>Drops code fences and a leading "Reply:" label that small models like to add.</summary>
    internal static string Clean(string? text)
    {
        var value = (text ?? "").Trim();
        if (value.StartsWith("```", StringComparison.Ordinal) && value.EndsWith("```", StringComparison.Ordinal))
        {
            var firstBreak = value.IndexOf('\n');
            value = firstBreak < 0 ? "" : value[(firstBreak + 1)..^3].Trim();
        }

        value = Label().Replace(value, "");
        return string.Join('\n', value.Split('\n').Select(line => line.TrimEnd())).Trim();
    }

    private void EnsureConfigured()
    {
        if (_analystChain is null || _analystPaid is null || _writerChain is null || _writerPaid is null)
        {
            throw new LlmNotConfiguredException();
        }
    }

    [GeneratedRegex(@"^(?:reply|draft|ответ|черновик)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Label();
}
