namespace Slgtr.Contracts;

/// <summary>Body of POST /api/summary.</summary>
public sealed record SummaryRequest(string Emails, string Now);

/// <summary>Body of POST /api/draft. The emails are sent again so the server never keeps mail state.</summary>
public sealed record DraftRequest(string Emails, string Now, string Key, VerifiedDeadline? Deadline = null);

/// <summary>The deadline the summary verified; sent back with a draft so both features agree on it.</summary>
public sealed record VerifiedDeadline(TimeOnly? Time, DateOnly? Date, string? Evidence, bool NeedsReview);

/// <summary>A thread that waits for the user.</summary>
public sealed record TaskItem(
    string Key,
    string Subject,
    string From,
    string Language,
    string Action,
    TimeOnly? Deadline,
    TimeOnly? PreviousDeadline,
    int EmailCount,
    DateOnly? DeadlineDate = null,
    string? DeadlineEvidence = null,
    bool NeedsReview = false);

/// <summary>A thread forwarded for information only.</summary>
public sealed record FyiItem(string Key, string Subject, string From, string Language, string Action, int EmailCount);

/// <summary>How the last model call went: for the "collected in …" line in the UI.</summary>
public sealed record RunInfo(
    int ElapsedMs,
    string Model,
    string? Provider,
    bool FromCache,
    bool UsedFallback,
    int Attempts);

public sealed record Summary(IReadOnlyList<TaskItem> Tasks, IReadOnlyList<FyiItem> Fyi, RunInfo Run, DateOnly Today);

public sealed record DraftResponse(string Text, string Language, bool GuardTriggered, double GuardConfidence, RunInfo Run);

public sealed record HealthResponse(string Status, bool LlmConfigured);

/// <summary>Machine-readable error: the UI picks its own Russian wording by <see cref="Code"/>.</summary>
public sealed record ApiError(string Code, string Message);

public static class ApiErrors
{
    public const string BadMailFormat = "bad_mail_format";
    public const string LlmNotConfigured = "llm_not_configured";
    public const string LlmUnavailable = "llm_unavailable";
}

/// <summary>The four emails from the test assignment, pre-filled in the UI.</summary>
public static class Sample
{
    public const string Now = "10:00";

    public const string Emails =
        "09:00\nAlex, Orion\nCan you confirm by 12:00 today whether we can sign the NDA?\n\n"
        + "09:10\nИрина, счёт № 17\nСчёт оплатили. Пересылаю для сведения.\n\n"
        + "09:20\nЛена, Vega\nПришли правки к приложению сегодня до 14:00.\n\n"
        + "09:40\nAlex, Orion\nThe deadline has moved from 12:00 to 15:00 today. Can we sign the NDA as it stands?";
}
