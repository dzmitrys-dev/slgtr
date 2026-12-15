using Slgtr.Mail;

namespace Slgtr.Tests;

public class DeadlineEvidenceTests
{
    [Theory]
    [InlineData("Срок перенесли с 17:00 на 11:00.", "11:00")]
    [InlineData("Deadline moved from 12:00 to 15:00 today.", "15:00")]
    [InlineData("Deadline moved from 12:00 PM to 3:00 PM.", "15:00")]
    [InlineData("Deadline moved to 11:00 PM today.", "23:00")]
    [InlineData("Срок до 23:00 ночи.", "23:00")]
    [InlineData("Срок к 9:00 утра.", "09:00")]
    [InlineData("Правки к 12:00 (полдень).", "12:00")]
    [InlineData("Записано в таймкоде 14:00.30.", null)]
    public void ParseTime_reads_the_time_a_deadline_quote_points_to(string evidence, string? expected)
    {
        Assert.Equal(expected is null ? (TimeOnly?)null : TimeOnly.Parse(expected), DeadlineEvidence.ParseTime(evidence));
    }

    [Fact]
    public void ParseTime_takes_the_last_time_when_the_quote_contains_two_clauses()
    {
        Assert.Equal(new TimeOnly(15, 0), DeadlineEvidence.ParseTime("Срок перенесли с 12:00 на 15:00, а встречу — на 17:00."));
    }

    [Fact]
    public void Times_ignores_a_clock_with_fractional_seconds()
    {
        Assert.Empty(DeadlineEvidence.Times("Записано в таймкоде 14:00.30."));
    }

    [Fact]
    public void ContainsVerbatim_accepts_only_a_real_quote_from_the_thread()
    {
        var emails = new[] { new Email(new TimeOnly(9, 0), "Alex", "Orion", "Deadline moved to 3:00 PM.") };

        Assert.True(DeadlineEvidence.ContainsVerbatim("Deadline moved to 3:00 PM.", emails));
        Assert.False(DeadlineEvidence.ContainsVerbatim("Deadline moved to 5:00 PM.", emails));
    }
}
