using System.Net.Http.Headers;
using System.Text.Json;

namespace Slgtr.Agent;

public enum DecisionBand
{
    No,
    Review,
    Yes,
}

/// <summary>
/// Semantic classification with calibrated probabilities. Uses OpenRouter's Decisions API, not chat completions,
/// so it is a plain HTTP client next to the MAF agents rather than another agent.
/// </summary>
public sealed class DecisionVerifier
{
    public const string Model = "microsoft/microsoft-decision-1.1";
    private const double ReviewFrom = 0.2;
    private const double YesFrom = 0.8;

    private readonly LlmOptions _options;
    private readonly HttpClient _http;

    public DecisionVerifier(LlmOptions options)
        : this(options, new HttpClient
        {
            BaseAddress = new Uri(options.Endpoint.TrimEnd('/') + "/"),
            Timeout = options.CallTimeout,
        })
    {
    }

    /// <summary>Inject a client in tests; DI only sees the single-argument constructor.</summary>
    public static DecisionVerifier ForHttpClient(LlmOptions options, HttpClient http) => new(options, http);

    private DecisionVerifier(LlmOptions options, HttpClient http)
    {
        _options = options;
        _http = http;
    }

    public static DecisionBand Band(double probability) =>
        probability >= YesFrom ? DecisionBand.Yes : probability >= ReviewFrom ? DecisionBand.Review : DecisionBand.No;

    public async Task<double> CommitmentAsync(string draft, CancellationToken ct)
    {
        var body = new
        {
            model = Model,
            state = "Draft reply:\n" + draft,
            questions = new Dictionary<string, object>
            {
                ["commits"] = new
                {
                    type = "noul",
                    instructions = "Does this draft agree to the sender's terms, confirm them, or promise to sign, pay, deliver or attend anything on behalf of the head?",
                },
            },
        };

        return (await SendAsync(body, "commits", ct))["commits"];
    }

    /// <summary>One request for all threads; each question asks whether its quote supports the extracted time.</summary>
    public async Task<IReadOnlyDictionary<string, double>> EvidenceAsync(
        IReadOnlyDictionary<string, (string State, string Time)> items,
        CancellationToken ct)
    {
        var questions = new Dictionary<string, object>();
        var lines = new List<string>();
        foreach (var (key, item) in items)
        {
            lines.Add($"{key}: {item.State} Extracted deadline: {item.Time}.");
            questions[key] = new
            {
                type = "noul",
                instructions = $"Does the quoted evidence for {key} establish that the deadline currently in force is {item.Time} (24-hour), not another time mentioned in the letters?",
            };
        }

        return await SendAsync(new { model = Model, state = string.Join("\n", lines), questions }, "evidence", ct);
    }

    private async Task<IReadOnlyDictionary<string, double>> SendAsync(object payload, string purpose, CancellationToken ct)
    {
        if (!_options.IsConfigured)
        {
            throw new LlmNotConfiguredException();
        }

        var json = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, "decisions")
        {
            Content = new StringContent(json),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new LlmFailedException($"The {purpose} decision failed ({(int)response.StatusCode}).");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (!document.RootElement.TryGetProperty("answers", out var answers))
        {
            throw new LlmFailedException($"The {purpose} decision returned no answers.");
        }

        var result = new Dictionary<string, double>();
        foreach (var property in answers.EnumerateObject())
        {
            if (property.Value.TryGetProperty("noul", out var probability) && probability.TryGetDouble(out var value))
            {
                result[property.Name] = value;
            }
        }

        if (result.Count == 0)
        {
            throw new LlmFailedException($"The {purpose} decision returned no probabilities.");
        }

        return result;
    }
}
