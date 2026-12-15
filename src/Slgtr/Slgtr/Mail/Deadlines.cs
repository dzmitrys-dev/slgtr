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
    // A dot after the clock is usually sentence punctuation ("до 11:00."), not part of a longer number.
    // Reject it only when it starts fractional seconds ("11:00.30").
    [GeneratedRegex(@"(?<![\d:.])([01]?\d|2[0-3]):([0-5]\d)(?![\d:]|\.\d)")]
    private static partial Regex ClockTime();

    [GeneratedRegex(@"перенес|перенос|новый срок|moved|rescheduled|postponed|push(?:ed)? back", RegexOptions.IgnoreCase)]
    private static partial Regex MoveCue();

    [GeneratedRegex(@"[^.!?\n]+")]
    private static partial Regex Sentence();

    /// <summary>Every clock time mentioned in the thread, in order of first appearance.</summary>
    public static IReadOnlyList<TimeOnly> Mentioned(IReadOnlyList<Email> emails) =>
        [.. emails.SelectMany(e => ClockTimes(e.Body)).Distinct()];

    private static IEnumerable<TimeOnly> ClockTimes(string text) =>
        ClockTime().Matches(text).Select(m => TimeOnly.Parse(m.Value));

    public static DeadlineDecision Resolve(IReadOnlyList<Email> emails, TimeOnly? modelDeadline)
    {
        if (modelDeadline is not { } reported)
        {
            return new DeadlineDecision(null, null, false, false);
        }

        var mentions = Mentioned(emails);
        // The last explicit reschedule outranks every earlier mention, even when the model reports one of those.
        var move = emails.LastOrDefault(e => MoveCue().IsMatch(e.Body));
        var moveSentence = move is null ? null : Sentence().Matches(move.Body).LastOrDefault(m => MoveCue().IsMatch(m.Value))?.Value;
        var movedTimes = moveSentence is null ? [] : ClockTimes(moveSentence).Distinct().ToList();
        var current = movedTimes.Count > 0 ? movedTimes[^1] : reported;
        var corrected = current != reported;
        if (move is null && mentions.Count > 0 && !mentions.Contains(current))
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
