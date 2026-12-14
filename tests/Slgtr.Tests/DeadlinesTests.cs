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
}
