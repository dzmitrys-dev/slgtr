using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Services;

/// <summary>
/// The pipeline behind the two API calls: deterministic parsing and deadline arithmetic first,
/// then the model for meaning (what is expected, drafts), then deterministic ordering.
/// </summary>
public sealed class MailService(MailAgents agents)
{
    /// <summary>Well above any realistic paste; keeps a public endpoint cheap to serve.</summary>
    public const int MaxInputLength = 60_000;

    private static readonly TimeOnly DefaultNow = new(10, 0);

    private readonly MailAgents _agents = agents;

    public async Task<Summary> SummarizeAsync(string? emails, string? now, CancellationToken ct)
    {
        var threads = Parse(emails);
        var current = ParseNow(now);
        var outcome = await _agents.AnalyzeAsync(threads, current, ct);
        return SummaryBuilder.Build(threads, outcome.Analysis.Threads, outcome.Run);
    }

    public async Task<DraftResponse> DraftAsync(string? emails, string? now, string? key, CancellationToken ct)
    {
        var threads = Parse(emails);
        var current = ParseNow(now);
        var thread = threads.FirstOrDefault(t => t.Key == key)
            ?? throw new MailFormatException($"There is no thread with id \"{key}\" in these letters. Build the summary again.");

        var outcome = await _agents.DraftAsync(thread, current, ct);
        return new DraftResponse(outcome.Text, outcome.Language, outcome.GuardTriggered, outcome.Run);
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
}
