using System.Globalization;
using System.Text.RegularExpressions;

namespace Slgtr.Mail;

/// <summary>
/// Parses the clock time inside a short quote that the analyst points at as the effective deadline.
/// Regex is a number parser here, not a language model: the model chooses the clause and says why.
/// </summary>
public static partial class DeadlineEvidence
{
    [GeneratedRegex(@"(?<![\d:.])(?<hour>[01]?\d|2[0-3]):(?<minute>[0-5]\d)(?![\d:]|\.\d)(?<marker>\s*(?:AM|PM|a\.m\.|p\.m\.|утра|вечера|дня|ночи))?", RegexOptions.IgnoreCase)]
    private static partial Regex ClockInEvidence();

    [GeneratedRegex(@"[,;]\s*(?:а|but|and|однако)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OtherClause();

    /// <summary>Last time in the decisive clause; a meeting time after "а встречу" is not the deadline.</summary>
    public static TimeOnly? ParseTime(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        var cut = OtherClause().Match(evidence);
        var decisive = cut.Success ? evidence[..cut.Index] : evidence;
        var times = ClockInEvidence().Matches(decisive).Select(Value).ToList();
        return times.Count == 0 ? null : times[^1];
    }

    /// <summary>Every time in the quote, in order, for the "moved from X to Y" caption.</summary>
    public static IReadOnlyList<TimeOnly> Times(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return [];
        }

        return [.. ClockInEvidence().Matches(evidence).Select(Value).Distinct()];
    }

    public static bool ContainsVerbatim(string? evidence, IReadOnlyList<Email> emails)
    {
        var quote = evidence?.Trim().Trim('"', '\'', '«', '»');
        return !string.IsNullOrWhiteSpace(quote) && emails.Any(e => e.Body.Contains(quote, StringComparison.Ordinal));
    }

    private static TimeOnly Value(Match match)
    {
        var hour = int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture);
        var minute = int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture);
        var marker = match.Groups["marker"].Value.Trim();
        var evening = new[] { "PM", "p.m.", "вечера", "ночи" }.Any(m => marker.Equals(m, StringComparison.OrdinalIgnoreCase));
        var morning = new[] { "AM", "a.m.", "утра" }.Any(m => marker.Equals(m, StringComparison.OrdinalIgnoreCase));
        if (evening && hour < 12)
        {
            hour += 12;
        }
        else if (morning && hour == 12)
        {
            hour = 0;
        }

        return new TimeOnly(hour, minute);
    }
}
