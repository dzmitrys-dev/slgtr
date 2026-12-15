using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Tests;

public class SummaryBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly RunInfo Run = new(5400, "muse-ember-1.1:free", "Meta", false, false, 1);
    private const string OrionEvidence = "The deadline has moved from 12:00 to 15:00 today.";
    private const string VegaEvidence = "Пришли правки к приложению сегодня до 14:00.";

    private static IReadOnlyList<MailThread> SpecThreads() => MailParser.Parse(Sample.Emails);

    private static ThreadAnalysis Analysis(
        string id, bool action, bool fyi, string text, string? deadline, string language,
        string? evidence = null, string? date = null) =>
        new()
        {
            Id = id,
            ExpectsAction = action,
            IsFyi = fyi,
            Action = text,
            DeadlineTime = deadline,
            DeadlineEvidence = evidence,
            DeadlineDate = date,
            Language = language,
        };

    [Fact]
    public void Spec_order_is_Vega_then_Orion_and_the_invoice_is_for_information()
    {
        var analysis = new[]
        {
            Analysis("T1", true, false, "Подтвердить, можно ли подписать NDA.", "15:00", "en", OrionEvidence),
            Analysis("T2", false, true, "Принять к сведению, что счёт оплачен.", null, "ru"),
            Analysis("T3", true, false, "Прислать правки к приложению.", "14:00", "ru", VegaEvidence),
        };

        var summary = SummaryBuilder.Build(SpecThreads(), analysis, Run, Today);

        Assert.Equal(["T3", "T1"], summary.Tasks.Select(t => t.Key));
        Assert.Equal(["Vega", "Orion"], summary.Tasks.Select(t => t.Subject));
        Assert.Equal(new TimeOnly(14, 0), summary.Tasks[0].Deadline);
        Assert.Equal(new TimeOnly(15, 0), summary.Tasks[1].Deadline);
        Assert.Equal(new TimeOnly(12, 0), summary.Tasks[1].PreviousDeadline);
        Assert.Equal(Today, summary.Today);
        Assert.Equal("Прислать правки к приложению.", summary.Tasks[0].Action);
        Assert.Equal("Лена", summary.Tasks[0].From);
        Assert.Equal("en", summary.Tasks[1].Language);
        Assert.False(summary.Tasks[0].NeedsReview);

        var invoice = Assert.Single(summary.Fyi);
        Assert.Equal("счёт № 17", invoice.Subject);
        Assert.Equal("Ирина", invoice.From);
        Assert.Same(Run, summary.Run);
    }

    [Fact]
    public void Edited_deadline_puts_Orion_first()
    {
        var edited = Sample.Emails.Replace("to 15:00", "to 11:00");
        var analysis = new[]
        {
            Analysis("T1", true, false, "Подтвердить, можно ли подписать NDA.", "11:00", "en", "The deadline has moved from 12:00 to 11:00 today."),
            Analysis("T2", false, true, "Принять к сведению.", null, "ru"),
            Analysis("T3", true, false, "Прислать правки к приложению.", "14:00", "ru", VegaEvidence),
        };

        var summary = SummaryBuilder.Build(MailParser.Parse(edited), analysis, Run, Today);

        Assert.Equal(["T1", "T3"], summary.Tasks.Select(t => t.Key));
        Assert.Equal(new TimeOnly(11, 0), summary.Tasks[0].Deadline);
    }

    [Fact]
    public void Tasks_without_a_deadline_go_last()
    {
        var threads = MailParser.Parse("09:00\nA, Alpha\nПервое\n\n09:10\nB, Beta\nВторое\n\n09:20\nC, Gamma\nТретье");
        var analysis = new[]
        {
            Analysis("T1", true, false, "Первое.", null, "ru"),
            Analysis("T2", true, false, "Второе.", "16:00", "ru", "Второе"),
            Analysis("T3", true, false, "Третье.", "15:00", "ru", "Третье"),
        };

        var summary = SummaryBuilder.Build(threads, analysis, Run, Today);

        Assert.Equal(["T3", "T2", "T1"], summary.Tasks.Select(t => t.Key));
    }

    [Fact]
    public void Equal_deadlines_keep_arrival_order()
    {
        var threads = MailParser.Parse("09:00\nA, Alpha\nПервое\n\n09:10\nB, Beta\nВторое");
        var analysis = new[]
        {
            Analysis("T1", true, false, "Первое.", "15:00", "ru", "Первое"),
            Analysis("T2", true, false, "Второе.", "15:00", "ru", "Второе"),
        };

        var summary = SummaryBuilder.Build(threads, analysis, Run, Today);

        Assert.Equal(["T1", "T2"], summary.Tasks.Select(t => t.Key));
    }

    [Fact]
    public void A_later_date_sorts_after_todays_earlier_time()
    {
        var threads = MailParser.Parse("09:00\nA, Alpha\nПервое\n\n09:10\nB, Beta\nВторое");
        var analysis = new[]
        {
            Analysis("T1", true, false, "Первое.", "09:00", "ru", "Первое"),
            Analysis("T2", true, false, "Второе.", "08:00", "ru", "Второе", "2026-12-22"),
        };

        var summary = SummaryBuilder.Build(threads, analysis, Run, Today);

        Assert.Equal(["T1", "T2"], summary.Tasks.Select(t => t.Key));
        Assert.Equal(new DateOnly(2026, 12, 22), summary.Tasks[1].DeadlineDate);
    }

    [Fact]
    public void Low_confidence_from_the_decision_model_flags_the_task()
    {
        var analysis = new[]
        {
            Analysis("T1", true, false, "Подтвердить, можно ли подписать NDA.", "15:00", "en", OrionEvidence),
            Analysis("T2", false, true, "Принять к сведению.", null, "ru"),
            Analysis("T3", true, false, "Прислать правки к приложению.", "14:00", "ru", VegaEvidence),
        };

        var summary = SummaryBuilder.Build(SpecThreads(), analysis, Run, Today, new Dictionary<string, double> { ["T1"] = 0.4, ["T3"] = 0.99 });

        Assert.True(summary.Tasks.Single(t => t.Key == "T1").NeedsReview);
        Assert.False(summary.Tasks.Single(t => t.Key == "T3").NeedsReview);
    }

    [Fact]
    public void For_information_keeps_arrival_order()
    {
        var threads = MailParser.Parse("09:20\nA, Alpha\nПервое\n\n09:00\nB, Beta\nВторое");
        var analysis = new[]
        {
            Analysis("T1", false, true, "Первое для сведения.", null, "ru"),
            Analysis("T2", false, false, "Второе, действий не требуется.", null, "ru"),
        };

        var summary = SummaryBuilder.Build(threads, analysis, Run, Today);

        Assert.Empty(summary.Tasks);
        Assert.Equal(["T2", "T1"], summary.Fyi.Select(t => t.Key));
    }
}
