using System.Text.RegularExpressions;

namespace Slgtr.Mail;

public sealed record Email(TimeOnly ReceivedAt, string From, string Subject, string Body);

/// <summary>
/// One conversation: every pasted email that shares a subject.
/// <see cref="Key"/> is a stable id (T1, T2, …) in order of first appearance, used by the API and the model output.
/// </summary>
public sealed record MailThread(string Key, string Subject, IReadOnlyList<Email> Emails)
{
    /// <summary>Distinct senders, comma separated.</summary>
    public string From => string.Join(", ", Emails.Select(e => e.From).Where(f => f.Length > 0).Distinct());
}

public sealed class MailFormatException(string message) : Exception(message);

/// <summary>
/// Turns the pasted block into emails and threads without any model help.
/// An email starts with a line holding only a time (09:00), followed by a "From, Subject" line,
/// followed by the body. Emails are separated by blank lines. A tab-separated row
/// "time&lt;TAB&gt;from, subject&lt;TAB&gt;body" (a table pasted from a document) is accepted as well.
/// </summary>
public static partial class MailParser
{
    [GeneratedRegex(@"^\s*([01]?\d|2[0-3]):([0-5]\d)\s*$")]
    private static partial Regex BareTime();

    [GeneratedRegex(@"^\s*([01]?\d|2[0-3]):([0-5]\d)\t")]
    private static partial Regex TabRow();

    public static IReadOnlyList<MailThread> Parse(string? text)
    {
        var emails = new List<Email>();
        var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');

        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (BareTime().IsMatch(line))
            {
                var time = TimeOnly.Parse(line.Trim());
                var header = i + 1;
                while (header < lines.Length && string.IsNullOrWhiteSpace(lines[header])) header++;

                if (header >= lines.Length) break;

                var (from, subject) = SplitHeader(lines[header]);
                var body = new List<string>();
                var next = header + 1;
                while (next < lines.Length && !StartsEmail(lines[next]))
                {
                    if (!string.IsNullOrWhiteSpace(lines[next])) body.Add(lines[next].Trim());
                    next++;
                }

                emails.Add(new Email(time, from, subject, string.Join('\n', body)));
                i = next;
            }
            else if (TabRow().IsMatch(line))
            {
                var cells = line.Split('\t', 3);
                var (from, subject) = cells.Length > 1 ? SplitHeader(cells[1]) : ("", "");
                emails.Add(new Email(TimeOnly.Parse(cells[0].Trim()), from, subject, cells.Length > 2 ? cells[2].Trim() : ""));
                i++;
            }
            else
            {
                // A table heading, a note or any other line that is not an email is skipped.
                i++;
            }
        }

        if (emails.Count == 0)
        {
            throw new MailFormatException(
                "No emails found: every email must start with a line that contains only a time, for example 09:00.");
        }

        return Group(emails);
    }

    private static bool StartsEmail(string line) => BareTime().IsMatch(line) || TabRow().IsMatch(line);

    /// <summary>"Alex, Orion" is sender "Alex" and subject "Orion"; without a comma the whole line is the subject.</summary>
    private static (string From, string Subject) SplitHeader(string header)
    {
        var trimmed = header.Trim();
        var comma = trimmed.LastIndexOf(',');
        return comma <= 0 ? ("", trimmed) : (trimmed[..comma].Trim(), trimmed[(comma + 1)..].Trim());
    }

    private static IReadOnlyList<MailThread> Group(List<Email> emails)
    {
        var order = new List<string>();
        var groups = new Dictionary<string, List<Email>>();
        foreach (var email in emails)
        {
            var normalized = Normalize(email.Subject);
            if (!groups.TryGetValue(normalized, out var list))
            {
                list = [];
                groups[normalized] = list;
                order.Add(normalized);
            }

            list.Add(email);
        }

        return
        [
            .. order.Select((subject, index) =>
                new MailThread($"T{index + 1}", groups[subject][0].Subject, [.. groups[subject].OrderBy(e => e.ReceivedAt)])),
        ];
    }

    private static string Normalize(string subject) =>
        string.Join(' ', subject.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
