using Slgtr.Mail;

namespace Slgtr.Agent;

/// <summary>
/// Checks the analyst's structured answer against the parsed letters. Problems come back as short English notes
/// that are fed to the model for one repair round; the user never sees them.
/// </summary>
public static class OutputValidator
{
    public static IReadOnlyList<string> Validate(AnalysisResult result, IReadOnlyList<MailThread> threads)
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

            if (!string.IsNullOrWhiteSpace(entry.DeadlineTime) && Deadlines.TryParse(entry.DeadlineTime) is null)
            {
                problems.Add($"thread {thread.Key}: deadline must be HH:mm or null");
            }
        }

        return problems;
    }

    public static bool HasCyrillic(string? text) => text?.Any(c => c is >= 'А' and <= 'я' or 'Ё' or 'ё') == true;
}
