using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Services;

/// <summary>
/// The pipeline behind the two API calls: deterministic parsing first, the model for meaning, a semantic
/// decision check, then deterministic ordering. No mail state is kept on the server.
/// </summary>
public sealed class MailService(MailAgents agents, DecisionVerifier verifier)
{
    /// <summary>Well above any realistic paste; keeps a public endpoint cheap to serve.</summary>
    public const int MaxInputLength = 60_000;

    private const int DecisionStateLimit = 4000;

    private readonly MailAgents _agents = agents;
    private readonly DecisionVerifier _verifier = verifier;

    public async Task<Summary> SummarizeAsync(string? emails, string? now, CancellationToken ct)
    {
        var threads = Parse(emails);
        var current = ParseNow(now);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var outcome = await _agents.AnalyzeAsync(threads, current, today, ct);
        var scores = await VerifyEvidenceAsync(threads, outcome.Analysis.Threads, ct);
        return SummaryBuilder.Build(threads, outcome.Analysis.Threads, outcome.Run, today, scores);
    }

    public async Task<DraftResponse> DraftAsync(string? emails, string? now, string? key, VerifiedDeadline? deadline, CancellationToken ct)
    {
        var threads = Parse(emails);
        var current = ParseNow(now);
        var thread = threads.FirstOrDefault(t => t.Key == key)
            ?? throw new MailFormatException($"There is no thread with id \"{key}\" in these letters. Build the summary again.");

        var verified = VerifyDeadline(thread, deadline);
        var outcome = await _agents.DraftAsync(thread, current, DateOnly.FromDateTime(DateTime.Today), verified, ct);
        return new DraftResponse(outcome.Text, outcome.Language, outcome.GuardTriggered, outcome.GuardConfidence, outcome.Run);
    }

    private async Task<IReadOnlyDictionary<string, double>?> VerifyEvidenceAsync(
        IReadOnlyList<MailThread> threads, IReadOnlyList<ThreadAnalysis> analysis, CancellationToken ct)
    {
        var items = new Dictionary<string, (string State, string Time)>();
        foreach (var entry in analysis)
        {
            if (string.IsNullOrWhiteSpace(entry.DeadlineEvidence) || entry.DeadlineTime is null)
            {
                continue;
            }

            var thread = threads.FirstOrDefault(t => t.Key == entry.Id);
            if (thread is null)
            {
                continue;
            }

            var letters = string.Join(" | ", thread.Emails.Select(e => e.Body));
            var state = $"Letters: {Clamp(letters)}\nQuoted evidence: {entry.DeadlineEvidence}";
            items[entry.Id ?? ""] = (state, entry.DeadlineTime);
        }

        return items.Count == 0 ? null : await _verifier.EvidenceAsync(items, ct);
    }

    /// <summary>A client cannot invent a deadline: the quote must exist in these letters and parse to the same time.</summary>
    private static VerifiedDeadline? VerifyDeadline(MailThread thread, VerifiedDeadline? deadline)
    {
        if (deadline?.Time is not { } time || deadline.Date is null)
        {
            return null;
        }

        if (deadline.Date < DateOnly.FromDateTime(DateTime.Today).AddDays(-1)
            || deadline.Date > DateOnly.FromDateTime(DateTime.Today).AddYears(1)
            || string.IsNullOrWhiteSpace(deadline.Evidence)
            || !DeadlineEvidence.ContainsVerbatim(deadline.Evidence, thread.Emails)
            || DeadlineEvidence.ParseTime(deadline.Evidence) != time)
        {
            return null;
        }

        return deadline;
    }

    private static IReadOnlyList<MailThread> Parse(string? emails)
    {
        if (emails?.Length > MaxInputLength)
        {
            throw new MailFormatException($"The pasted block is too long: {emails.Length} characters, the limit is {MaxInputLength}.");
        }

        return MailParser.Parse(emails);
    }

    private static TimeOnly ParseNow(string? now) =>
        Deadlines.TryParse(now) ?? throw new MailFormatException("The current time must look like 10:00.");

    private static string Clamp(string text) => text.Length <= DecisionStateLimit ? text : text[..DecisionStateLimit] + "…";
}
