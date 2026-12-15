using Slgtr.Mail;

namespace Slgtr.Tests;

public class DeadlinesTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static readonly Email[] Thread =
    [
        new(new TimeOnly(9, 0), "Alex", "Orion", "Нужны замечания по проекту договора к 12:00 сегодня."),
        new(new TimeOnly(9, 40), "Alex", "Orion", "Срок перенесли с 12:00 на 15:00."),
    ];

    [Fact]
    public void Evidence_gives_the_current_time_and_keeps_the_old_one()
    {
        var decision = Deadlines.Resolve(Thread, new TimeOnly(15, 0), null, "Срок перенесли с 12:00 на 15:00.", Today);

        Assert.Equal(new TimeOnly(15, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.Equal(Today, decision.Date);
        Assert.False(decision.NeedsReview);
    }

    [Fact]
    public void Reported_case_with_a_final_period_is_resolved_from_the_quote()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Ирина", "Договор", "Нужны замечания по проекту договора к 17:00 сегодня."),
            new Email(new TimeOnly(9, 30), "Ирина", "Договор", "Срок по замечаниям перенесли с 17:00 на 11:00."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(11, 0), null, "Срок по замечаниям перенесли с 17:00 на 11:00.", Today);

        Assert.Equal(new TimeOnly(11, 0), decision.Current);
        Assert.Equal(new TimeOnly(17, 0), decision.Previous);
        Assert.False(decision.NeedsReview);
    }

    [Theory]
    [InlineData("Deadline moved from 12:00 PM to 3:00 PM.", "15:00", "12:00")]
    [InlineData("Deadline moved to 11:00 PM today.", "23:00", null)]
    [InlineData("Срок перенесли с 12:00 на 15:00, а встречу — на 17:00.", "15:00", "12:00")]
    [InlineData("Срок сдвинули на 16:00.", "16:00", null)]
    public void English_and_compound_phrasings_produce_the_right_time(string evidence, string expected, string? previous)
    {
        var decision = Deadlines.Resolve(Thread, TimeOnly.Parse(expected), null, evidence, Today);

        Assert.Equal(TimeOnly.Parse(expected), decision.Current);
        Assert.Equal(previous is null ? null : TimeOnly.Parse(previous), decision.Previous);
    }

    [Fact]
    public void An_iso_date_from_the_model_becomes_the_absolute_deadline()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Alex", "Orion", "Нужны правки до 22 декабря к 17:00."),
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "Срок перенесли на 11:00 того же дня."),
        };
        var evidence = "Нужны правки до 22 декабря к 17:00. Срок перенесли на 11:00 того же дня.";

        var decision = Deadlines.Resolve(emails, new TimeOnly(11, 0), "2026-12-22", evidence, Today);

        Assert.Equal(new DateOnly(2026, 12, 22), decision.Date);
        Assert.Equal(new TimeOnly(11, 0), decision.Current);
        Assert.False(decision.NeedsReview);
    }

    [Fact]
    public void Unparseable_evidence_is_kept_but_flagged_for_review()
    {
        var emails = new[] { new Email(new TimeOnly(9, 5), "Оля", "Отчёт", "Нужен отчёт до конца дня.") };

        var decision = Deadlines.Resolve(emails, new TimeOnly(18, 0), null, "до конца дня", Today);

        Assert.Equal(new TimeOnly(18, 0), decision.Current);
        Assert.True(decision.NeedsReview);
    }

    [Fact]
    public void Model_is_the_authority_on_whether_a_deadline_exists()
    {
        var decision = Deadlines.Resolve(Thread, null, null, null, Today);

        Assert.Null(decision.Current);
        Assert.Null(decision.Date);
        Assert.False(decision.NeedsReview);
    }
}
