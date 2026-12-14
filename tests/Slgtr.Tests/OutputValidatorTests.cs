using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Tests;

public class OutputValidatorTests
{
    private static readonly IReadOnlyList<MailThread> Threads = MailParser.Parse(Sample.Emails);

    private static AnalysisResult Result(params ThreadAnalysis[] threads) => new() { Threads = [.. threads] };

    private static ThreadAnalysis Entry(string id, string action = "Подтвердить, можно ли подписать NDA.", string? deadline = "15:00", string language = "en") =>
        new() { Id = id, ExpectsAction = true, Action = action, DeadlineTime = deadline, Language = language };

    [Fact]
    public void A_complete_answer_has_no_problems()
    {
        var result = Result(Entry("T1"), Entry("T2", "Принять к сведению."), Entry("T3", "Прислать правки к приложению.", "14:00", "ru"));

        Assert.Empty(OutputValidator.Validate(result, Threads));
    }

    [Fact]
    public void Missing_thread_is_reported_by_key()
    {
        var problems = OutputValidator.Validate(Result(Entry("T1"), Entry("T2")), Threads);

        Assert.Contains(problems, p => p.Contains("T3"));
    }

    [Fact]
    public void Action_written_in_English_is_reported()
    {
        var problems = OutputValidator.Validate(Result(Entry("T1", action: "Confirm whether the NDA can be signed"), Entry("T2"), Entry("T3")), Threads);

        Assert.Contains(problems, p => p.Contains("T1") && p.Contains("Russian"));
    }

    [Fact]
    public void Unparsable_deadline_and_unknown_language_are_reported()
    {
        var badDeadline = OutputValidator.Validate(Result(Entry("T1", deadline: "tomorrow"), Entry("T2"), Entry("T3")), Threads);
        var badLanguage = OutputValidator.Validate(Result(Entry("T1", language: "fr"), Entry("T2"), Entry("T3")), Threads);

        Assert.Contains(badDeadline, p => p.Contains("T1") && p.Contains("deadline"));
        Assert.Contains(badLanguage, p => p.Contains("T1") && p.Contains("language"));
    }

    [Fact]
    public void Duplicate_thread_is_reported()
    {
        var problems = OutputValidator.Validate(Result(Entry("T1"), Entry("T1"), Entry("T2"), Entry("T3")), Threads);

        Assert.Contains(problems, p => p.Contains("more than once"));
    }

    [Fact]
    public void Null_deadline_is_valid()
    {
        var result = Result(Entry("T1", deadline: null), Entry("T2"), Entry("T3"));

        Assert.Empty(OutputValidator.Validate(result, Threads));
    }
}
