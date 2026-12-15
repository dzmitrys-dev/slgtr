using Slgtr.Mail;

namespace Slgtr.Tests;

public class DeadlinesTests
{
    private static readonly Email First = new(new TimeOnly(9, 0), "Alex", "Orion", "Can you confirm by 12:00 today whether we can sign the NDA?");

    [Fact]
    public void Moved_deadline_takes_the_latest_mention_and_remembers_the_old_one()
    {
        var emails = new[]
        {
            First,
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "The deadline has moved from 12:00 to 15:00 today. Can we sign the NDA as it stands?"),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(15, 0));

        Assert.Equal(new TimeOnly(15, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.True(decision.WasMoved);
        Assert.False(decision.Corrected);
    }

    [Fact]
    public void Edited_deadline_in_the_last_letter_wins()
    {
        var emails = new[]
        {
            First,
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "The deadline has moved from 12:00 to 11:00 today. Can we sign the NDA as it stands?"),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(11, 0));

        Assert.Equal(new TimeOnly(11, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.True(decision.WasMoved);
    }

    [Fact]
    public void Single_mention_is_not_a_move()
    {
        var emails = new[] { new Email(new TimeOnly(9, 20), "Лена", "Vega", "Пришли правки к приложению сегодня до 14:00.") };

        var decision = Deadlines.Resolve(emails, new TimeOnly(14, 0));

        Assert.Equal(new TimeOnly(14, 0), decision.Current);
        Assert.Null(decision.Previous);
        Assert.False(decision.WasMoved);
    }

    [Fact]
    public void Deadline_from_an_earlier_letter_survives_a_later_letter_without_one()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 20), "Лена", "Vega", "Пришли правки к приложению сегодня до 14:00."),
            new Email(new TimeOnly(9, 50), "Лена", "Vega", "Если есть вопросы — пишите."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(14, 0));

        Assert.Equal(new TimeOnly(14, 0), decision.Current);
        Assert.False(decision.WasMoved);
    }

    [Fact]
    public void Deadline_the_model_invented_is_corrected_to_the_last_mention()
    {
        var emails = new[]
        {
            First,
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "The deadline has moved from 12:00 to 15:00 today."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(16, 0));

        Assert.Equal(new TimeOnly(15, 0), decision.Current);
        Assert.True(decision.Corrected);
    }

    [Fact]
    public void Model_is_the_authority_on_whether_a_deadline_exists()
    {
        var emails = new[] { new Email(new TimeOnly(9, 5), "Оля", "Созвон", "Позвоню в 11:30, чтобы обсудить встречу.") };

        var decision = Deadlines.Resolve(emails, null);

        Assert.Null(decision.Current);
        Assert.Null(decision.Previous);
        Assert.False(decision.WasMoved);
    }

    [Fact]
    public void Deadline_without_any_time_in_the_text_is_kept_as_the_model_reported_it()
    {
        var emails = new[] { new Email(new TimeOnly(9, 5), "Оля", "Отчёт", "Нужен отчёт до конца дня.") };

        var decision = Deadlines.Resolve(emails, new TimeOnly(18, 0));

        Assert.Equal(new TimeOnly(18, 0), decision.Current);
        Assert.False(decision.Corrected);
    }

    [Fact]
    public void Mentioned_lists_times_in_order_of_appearance()
    {
        var emails = new[]
        {
            First,
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "The deadline has moved from 12:00 to 15:00 today."),
        };

        Assert.Equal([new TimeOnly(12, 0), new TimeOnly(15, 0)], Deadlines.Mentioned(emails));
    }

    [Fact]
    public void Trailing_period_after_rescheduled_time_does_not_hide_the_new_deadline()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Ирина", "Договор", "Нужны замечания по проекту договора к 17:00 сегодня."),
            new Email(new TimeOnly(9, 30), "Ирина", "Договор", "Срок по замечаниям перенесли с 17:00 на 11:00."),
        };

        Assert.Equal([new TimeOnly(17, 0), new TimeOnly(11, 0)], Deadlines.Mentioned(emails));

        var decision = Deadlines.Resolve(emails, new TimeOnly(11, 0));
        Assert.Equal(new TimeOnly(11, 0), decision.Current);
        Assert.Equal(new TimeOnly(17, 0), decision.Previous);
        Assert.True(decision.WasMoved);
        Assert.False(decision.Corrected);
    }

    [Fact]
    public void Second_reported_case_keeps_the_new_deadline_after_a_period()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Alex", "Orion", "Нужны правки к 12:00 сегодня."),
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "Срок перенесли с 12:00 на 16:00."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(16, 0));

        Assert.Equal(new TimeOnly(16, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.True(decision.WasMoved);
    }

    [Theory]
    [InlineData("Правки к 14:00.")]
    [InlineData("Правки к 14:00,")]
    [InlineData("Правки к 14:00!")]
    [InlineData("Правки к 14:00?")]
    [InlineData("Правки к 14:00)")]
    [InlineData("Правки к 14:00;")]
    public void Mentioned_accepts_a_clock_time_before_sentence_punctuation(string body)
    {
        var emails = new[] { new Email(new TimeOnly(9, 0), "Лена", "Vega", body) };

        Assert.Equal([new TimeOnly(14, 0)], Deadlines.Mentioned(emails));
    }

    [Fact]
    public void Mentioned_does_not_treat_a_clock_with_seconds_as_a_deadline()
    {
        var emails = new[] { new Email(new TimeOnly(9, 0), "Лена", "Vega", "Записано в таймкоде 14:00.30.") };

        Assert.Empty(Deadlines.Mentioned(emails));
    }

    [Theory]
    [InlineData("Срок ещё раз перенесли на 16:00.")]
    [InlineData("The deadline has been rescheduled to 16:00.")]
    public void Repeated_move_wins_over_an_earlier_time_reported_by_the_model(string lastEmail)
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Alex", "Orion", "Нужны замечания к 17:00 сегодня."),
            new Email(new TimeOnly(9, 30), "Alex", "Orion", "Срок перенесли с 17:00 на 11:00."),
            new Email(new TimeOnly(9, 40), "Alex", "Orion", lastEmail),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(11, 0));

        Assert.Equal(new TimeOnly(16, 0), decision.Current);
        Assert.Equal(new TimeOnly(11, 0), decision.Previous);
        Assert.True(decision.WasMoved);
        Assert.True(decision.Corrected);
    }

    [Fact]
    public void A_meeting_time_later_in_the_move_email_does_not_become_the_deadline()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Alex", "Orion", "Нужны замечания к 12:00 сегодня."),
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "Срок перенесли с 12:00 на 15:00. Позвоним в 18:00, чтобы обсудить."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(15, 0));

        Assert.Equal(new TimeOnly(15, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.False(decision.Corrected);
    }

    [Fact]
    public void A_later_unrelated_time_does_not_override_the_rescheduled_deadline()
    {
        var emails = new[]
        {
            new Email(new TimeOnly(9, 0), "Alex", "Orion", "Нужны замечания к 12:00 сегодня."),
            new Email(new TimeOnly(9, 40), "Alex", "Orion", "Срок перенесли с 12:00 на 15:00."),
            new Email(new TimeOnly(9, 50), "Alex", "Orion", "Позвоним в 18:00, чтобы обсудить детали."),
        };

        var decision = Deadlines.Resolve(emails, new TimeOnly(15, 0));

        Assert.Equal(new TimeOnly(15, 0), decision.Current);
        Assert.Equal(new TimeOnly(12, 0), decision.Previous);
        Assert.False(decision.Corrected);
    }
}
