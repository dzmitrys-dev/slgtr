using System.Text;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Agent;

/// <summary>
/// Everything the models are told. The instructions are a stable prefix (good for prompt caching) and the
/// user messages depend only on the pasted letters and the chosen time, so an identical paste produces an
/// identical request and hits OpenRouter's exact-response cache.
/// </summary>
internal static class Prompts
{
    public const string Analyst = """
        You are the mail analyst for the head of a legal department. The user pastes emails; emails with the same subject form one thread.
        Report every thread as one JSON object with these fields:
        - "Id": the thread id exactly as given, for example "T1".
        - "ExpectsAction": true when the sender waits for something from the head: an answer, a decision, a document.
        - "IsFyi": true when the letter is for information only and nothing is expected from the head.
        - "Action": ONE short sentence written in Russian, without the time: what the head must do, or for a letter that is only for information what it says (for example: "Счёт № 17 оплачен, действий не требуется.").
        - "DeadlineTime": the deadline currently in force as "HH:mm" in 24-hour time, or null when the letters mention no deadline. Convert 12-hour times: 3:00 PM is 15:00, 11:00 PM is 23:00, 12:00 AM is 00:00.
        - "DeadlineDate": that deadline's date as "YYYY-MM-DD", or null when the letters say only today. Resolve "today", "tomorrow", "22 декабря" and "того же дня" against the current date given in the prompt.
        - "DeadlineEvidence": the exact words from the letters that establish the deadline currently in force, at most 240 characters. Quote only the decisive clause, not a later meeting time; for a move quote the phrase that contains the new time. The words must appear verbatim in the letters.
        - "Language": "ru" when the letters are written in Russian, "en" when they are written in English.
        A letter marked "для сведения" or "FYI" is never a task. Write "Action" in Russian even when the letters are in English.
        The answer is one JSON object: { "Threads": [ ... ] }.
        """;

    public const string Writer = """
        You draft short email replies for the head of a legal department. The head decides; you only acknowledge.
        Rules:
        - Reply in the language of the letters: Russian letters get a Russian reply, English letters get an English reply.
        - Two or three short sentences. Start with the sender's name.
        - Acknowledge the request and say that the answer or decision will follow. You may mention the deadline from the letters.
        - Never agree to, confirm, approve or accept terms, and never promise to sign, pay, deliver or attend anything.
        - Never state new dates, amounts or conditions, and never claim that anything was sent, paid or decided.
        - Output only the reply text: no subject, no "Reply:" label, no signature.

        Letters: 09:20 — Лена: Пришли правки к приложению сегодня до 14:00. (language ru, sender Лена)
        Reply:
        Лена, добрый день! Запрос получил, разбираюсь. Ответ по правкам и срокам направлю отдельным письмом.

        Letters: 09:40 — Alex: The deadline has moved from 12:00 to 15:00 today. Can we sign the NDA as it stands? (language en, sender Alex)
        Reply:
        Alex, thanks for the update on the 15:00 deadline. We are still reviewing the NDA as it stands, and I will come back to you with our decision.
        """;

    public static string Analysis(IReadOnlyList<MailThread> threads, TimeOnly now, DateOnly today)
    {
        var text = new StringBuilder()
            .Append("Current date: ").Append(today.ToString("yyyy-MM-dd")).Append(". Current time: ").Append(now.ToString("HH:mm"))
            .AppendLine(". All emails were received today unless a letter says otherwise. Threads:");

        foreach (var thread in threads)
        {
            text.Append("[thread ").Append(thread.Key)
                .Append(" | subject: ").Append(thread.Subject)
                .Append(" | from: ").Append(thread.From)
                .AppendLine("]");
            foreach (var email in thread.Emails)
            {
                text.Append(email.ReceivedAt.ToString("HH:mm")).Append(" — ").AppendLine(email.Body);
            }

            text.AppendLine("[/thread]");
        }

        return text.Append("Report every thread: ").AppendLine(string.Join(", ", threads.Select(t => t.Key))).ToString();
    }

    /// <summary>Appended to the analysis prompt for the one repair round.</summary>
    public static string Repair(IReadOnlyList<string> problems) => new StringBuilder()
        .AppendLine()
        .AppendLine("Your previous answer had these problems. Answer again with every thread and without them:")
        .AppendLine(string.Join('\n', problems.Select(p => "- " + p)))
        .ToString();

    public static string Draft(MailThread thread, string language, TimeOnly now, DateOnly today, VerifiedDeadline? deadline)
    {
        var text = new StringBuilder()
            .Append("Current date: ").Append(today.ToString("yyyy-MM-dd")).Append(". Current time: ").Append(now.ToString("HH:mm")).AppendLine(".")
            .Append("Language: ").Append(language)
            .Append(". Sender: ").AppendLine(thread.From);

        if (deadline is { Time: { } time })
        {
            text.Append("The verified deadline in force is ").Append(time.ToString("HH:mm"))
                .Append(" on ").Append((deadline.Date ?? today).ToString("yyyy-MM-dd"))
                .AppendLine(". Mention only this time and date, never another time from the letters.");
        }
        else if (deadline?.NeedsReview == true)
        {
            text.AppendLine("The deadline is uncertain: do not state any time or date in the reply.");
        }

        text.AppendLine("Letters:");
        foreach (var email in thread.Emails)
        {
            text.Append(email.ReceivedAt.ToString("HH:mm")).Append(" — ").AppendLine(email.Body);
        }

        return text.AppendLine("Reply:").ToString();
    }

    /// <summary>Appended for the one rewrite round when the guard finds a commitment.</summary>
    public static string Rewrite(IReadOnlyList<string> phrases) => new StringBuilder()
        .AppendLine()
        .Append("This part of your reply commits the head to something and must not be sent: ")
        .AppendLine(string.Join("; ", phrases.Select(p => "\"" + p + "\"")))
        .AppendLine("Write a new reply that only acknowledges the letters and says the decision will follow.")
        .AppendLine("Reply:")
        .ToString();

    /// <summary>Rewrite note when the decision classifier, rather than a phrase list, found a commitment.</summary>
    public static string Rewrite() => new StringBuilder()
        .AppendLine()
        .AppendLine("A safety check found that this reply commits the head to something and must not be sent.")
        .AppendLine("Write a new reply that only acknowledges the letters and says the decision will follow.")
        .AppendLine("Reply:")
        .ToString();

    public static string Translate(string language) => new StringBuilder()
        .AppendLine()
        .Append("Your previous reply was not written in the language of the letters (").Append(language).AppendLine(").")
        .AppendLine("Write the same reply in that language.")
        .AppendLine("Reply:")
        .ToString();
}
