using System.Globalization;
using System.Text.RegularExpressions;

namespace Slgtr.Mail;

/// <param name="Corrected">The model named a time that is not in the letters; the last mentioned time was used instead.</param>
public sealed record DeadlineDecision(TimeOnly? Current, TimeOnly? Previous, bool WasMoved, bool Corrected);

/// <summary>
/// Deadline arithmetic. The model decides whether a thread has a deadline; the letters decide which time it is
/// and whether it was moved. Keeping the arithmetic here makes "the deadline moved to 11:00" independent of model variance.
/// </summary>
public static partial class Deadlines
{
    [GeneratedRegex(@"(?<![\d:.])([01]?\d|2[0-3]):([0-5]\d)(?![\d:.])")]
    private static partial Regex ClockTime();

    /// <summary>Every clock time mentioned in the thread, in order of first appearance.</summary>
    public static IReadOnlyList<TimeOnly> Mentioned(IReadOnlyList<Email> emails) =>
        [.. emails.SelectMany(e => ClockTime().Matches(e.Body)).Select(m => TimeOnly.Parse(m.Value)).Distinct()];

    public static DeadlineDecision Resolve(IReadOnlyList<Email> emails, TimeOnly? modelDeadline)
    {
        if (modelDeadline is not { } reported)
        {
            return new DeadlineDecision(null, null, false, false);
        }

        var mentions = Mentioned(emails);
        var current = reported;
        var corrected = false;
        if (mentions.Count > 0 && !mentions.Contains(current))
        {
            current = mentions[^1];
            corrected = true;
        }

        var index = 0;
        while (index < mentions.Count && mentions[index] != current) index++;

        var previous = index > 0 && index < mentions.Count ? mentions[index - 1] : (TimeOnly?)null;
        return new DeadlineDecision(current, previous, previous is not null, corrected);
    }

    /// <summary>Accepts "9:05" and "09:05"; anything else is null.</summary>
    public static TimeOnly? TryParse(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return TimeOnly.TryParseExact(value, ["H:mm", "HH:mm"], null, DateTimeStyles.None, out var time) ? time : null;
    }
}
