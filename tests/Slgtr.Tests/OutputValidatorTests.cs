using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Tests;

public class OutputValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly IReadOnlyList<MailThread> Threads = MailParser.Parse(Sample.Emails);

    private static AnalysisResult Result(params ThreadAnalysis[] threads) => new() { Threads = [.. threads] };

    private static ThreadAnalysis Entry(
        string id,
        string action = "Подтвердить, можно ли подписать NDA.",
        string? deadline = "15:00",
        string? evidence = "The deadline has moved from 12:00 to 15:00 today.",
        string? date = null,
        string language = "en") =>
        new()
        {
            Id = id, ExpectsAction = true, Action = action,
            DeadlineTime = deadline, DeadlineEvidence = evidence, DeadlineDate = date, Language = language,
        };

    [Fact]
    public void A_complete_answer_has_no_problems()
    {
        var result = Result(
            Entry("T1"),
            Entry("T2", "Принять к сведению.", null, null, null, "ru"),
            Entry("T3", "Прислать правки к приложению.", "14:00", "Пришли правки к приложению сегодня до 14:00.", null, "ru"));

        Assert.Empty(OutputValidator.Validate(result, Threads, Today));
    }

    [Fact]
    public void Missing_thread_is_reported_by_key()
    {
        var problems = OutputValidator.Validate(Result(Entry("T1"), Entry("T2", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(problems, p => p.Contains("T3"));
    }

    [Fact]
    public void Action_written_in_English_is_reported()
    {
        var result = Result(
            Entry("T1", action: "Confirm whether the NDA can be signed"),
            Entry("T2", deadline: null, evidence: null),
            Entry("T3", "Прислать правки к приложению.", "14:00", "Пришли правки к приложению сегодня до 14:00.", null, "ru"));

        Assert.Contains(OutputValidator.Validate(result, Threads, Today), p => p.Contains("T1") && p.Contains("Russian"));
    }

    [Fact]
    public void Unparsable_deadline_and_unknown_language_are_reported()
    {
        var badDeadline = OutputValidator.Validate(
            Result(Entry("T1", deadline: "tomorrow"), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);
        var badLanguage = OutputValidator.Validate(
            Result(Entry("T1", language: "fr"), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(badDeadline, p => p.Contains("T1") && p.Contains("deadline"));
        Assert.Contains(badLanguage, p => p.Contains("T1") && p.Contains("language"));
    }

    [Fact]
    public void Duplicate_thread_is_reported()
    {
        var problems = OutputValidator.Validate(
            Result(Entry("T1"), Entry("T1"), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(problems, p => p.Contains("more than once"));
    }

    [Fact]
    public void Null_deadline_is_valid()
    {
        var result = Result(
            Entry("T1", deadline: null, evidence: null),
            Entry("T2", deadline: null, evidence: null),
            Entry("T3", deadline: null, evidence: null));

        Assert.Empty(OutputValidator.Validate(result, Threads, Today));
    }

    [Fact]
    public void A_deadline_without_evidence_or_with_a_wrong_quote_is_reported()
    {
        var missing = OutputValidator.Validate(
            Result(Entry("T1", evidence: null), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);
        var invented = OutputValidator.Validate(
            Result(Entry("T1", evidence: "The deadline has moved to 16:00."), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(missing, p => p.Contains("T1") && p.Contains("quote"));
        Assert.Contains(invented, p => p.Contains("T1") && p.Contains("not in the letters"));
    }

    [Fact]
    public void A_quote_whose_time_disagrees_with_the_model_is_reported()
    {
        var problems = OutputValidator.Validate(
            Result(Entry("T1", deadline: "16:00", evidence: "The deadline has moved from 12:00 to 15:00 today."),
                Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(problems, p => p.Contains("T1") && p.Contains("differs"));
    }

    [Fact]
    public void An_implausible_date_is_reported()
    {
        var problems = OutputValidator.Validate(
            Result(Entry("T1", date: "2020-01-01"), Entry("T2", deadline: null, evidence: null), Entry("T3", deadline: null, evidence: null)), Threads, Today);

        Assert.Contains(problems, p => p.Contains("T1") && p.Contains("DeadlineDate"));
    }
}
