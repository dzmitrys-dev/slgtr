using Slgtr.Mail;

namespace Slgtr.Agent;

/// <summary>
/// Checks the analyst's structured answer against the pasted letters. Problems come back as short English notes
/// that are fed to the model for one repair round; the user never sees them.
/// </summary>
public static class OutputValidator
{
    public const int MaxEvidenceLength = 240;

    public static IReadOnlyList<string> Validate(AnalysisResult result, IReadOnlyList<MailThread> threads, DateOnly today)
    {
        var problems = new List<string>();
        var entries = result.Threads ?? [];

        foreach (var group in entries.GroupBy(e => e.Id ?? ""))
        {
            if (group.Count() > 1)
            {
                problems.Add($"thread {group.Key} appears more than once");
            }
        }

        foreach (var thread in threads)
        {
            var entry = entries.LastOrDefault(e => e.Id == thread.Key);
            if (entry is null)
            {
                problems.Add($"thread {thread.Key} is missing");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.Action))
            {
                problems.Add($"thread {thread.Key}: action is empty");
            }
            else if (!HasCyrillic(entry.Action))
            {
                problems.Add($"thread {thread.Key}: action must be written in Russian");
            }

            if (entry.Language is not ("ru" or "en"))
            {
                problems.Add($"thread {thread.Key}: language must be \"ru\" or \"en\"");
            }

            ValidateDeadline(thread, entry, today, problems);
        }

        return problems;
    }

    private static void ValidateDeadline(MailThread thread, ThreadAnalysis entry, DateOnly today, List<string> problems)
    {
        var time = Deadlines.TryParse(entry.DeadlineTime);
        if (!string.IsNullOrWhiteSpace(entry.DeadlineTime) && time is null)
        {
            problems.Add($"thread {thread.Key}: deadline must be HH:mm or null");
        }

        if (time is null)
        {
            if (!string.IsNullOrWhiteSpace(entry.DeadlineEvidence))
            {
                problems.Add($"thread {thread.Key}: evidence without a deadline");
            }

            return;
        }

        var evidence = entry.DeadlineEvidence;
        if (string.IsNullOrWhiteSpace(evidence) || evidence.Length > MaxEvidenceLength)
        {
            problems.Add($"thread {thread.Key}: quote the exact words that set the deadline ({MaxEvidenceLength} characters maximum)");
        }
        else
        {
            if (!DeadlineEvidence.ContainsVerbatim(evidence, thread.Emails))
            {
                problems.Add($"thread {thread.Key}: the quoted evidence is not in the letters");
            }

            if (DeadlineEvidence.ParseTime(evidence) != time)
            {
                problems.Add($"thread {thread.Key}: the quoted time differs from DeadlineTime; count 12 AM/PM and Russian day parts");
            }
        }

        if (!string.IsNullOrWhiteSpace(entry.DeadlineDate))
        {
            var date = Deadlines.TryParseDate(entry.DeadlineDate);
            if (date is null || date < today.AddDays(-1) || date > today.AddYears(1))
            {
                problems.Add($"thread {thread.Key}: DeadlineDate must be a plausible YYYY-MM-DD date");
            }
        }
    }

    public static bool HasCyrillic(string? text) => text?.Any(c => c is >= 'А' and <= 'я' or 'Ё' or 'ё') == true;
}
