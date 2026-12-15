using System.Globalization;

namespace Slgtr.Mail;

/// <param name="NeedsReview">The quote did not confirm the model's time or date; show a warning instead of pretending certainty.</param>
public sealed record DeadlineDecision(
    TimeOnly? Current,
    DateOnly? Date,
    TimeOnly? Previous,
    string? Evidence,
    bool NeedsReview);

/// <summary>
/// Deadline arithmetic. The analyst picks the decisive quote and the date; this class verifies the numbers
/// inside the quote and does the ordering arithmetic. Language understanding stays with the model.
/// </summary>
public static class Deadlines
{
    public static DeadlineDecision Resolve(
        IReadOnlyList<Email> emails,
        TimeOnly? modelDeadline,
        string? modelDate,
        string? evidence,
        DateOnly today)
    {
        if (modelDeadline is not { } reported)
        {
            return new DeadlineDecision(null, null, null, evidence?.Trim(), false);
        }

        var quoted = DeadlineEvidence.ParseTime(evidence);
        var current = quoted ?? reported;
        var needsReview = quoted is null || quoted != reported;

        var date = ParseDate(modelDate);
        if (date is null && !string.IsNullOrWhiteSpace(modelDate))
        {
            needsReview = true;
        }

        date ??= RelativeDate(evidence, today) ?? today;

        var times = DeadlineEvidence.Times(evidence);
        var index = 0;
        while (index < times.Count && times[index] != current) index++;
        var previous = index > 0 ? times[index - 1] : (TimeOnly?)null;

        return new DeadlineDecision(current, date, previous, evidence?.Trim(), needsReview);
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

    public static DateOnly? TryParseDate(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static DateOnly? ParseDate(string? text) => TryParseDate(text);

    private static DateOnly? RelativeDate(string? evidence, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        if (evidence.Contains("завтра", StringComparison.OrdinalIgnoreCase) || evidence.Contains("tomorrow", StringComparison.OrdinalIgnoreCase))
        {
            return today.AddDays(1);
        }

        return evidence.Contains("сегодня", StringComparison.OrdinalIgnoreCase) || evidence.Contains("today", StringComparison.OrdinalIgnoreCase)
            ? today
            : null;
    }
}
