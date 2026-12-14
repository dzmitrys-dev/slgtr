using Slgtr.Contracts;
using Slgtr.Mail;

namespace Slgtr.Tests;

public class MailParserTests
{
    [Fact]
    public void Parses_the_spec_block_into_threads()
    {
        var threads = MailParser.Parse(Sample.Emails);

        Assert.Equal(new[] { "T1", "T2", "T3" }, threads.Select(t => t.Key));
        Assert.Equal(new[] { "Orion", "счёт № 17", "Vega" }, threads.Select(t => t.Subject));

        var orion = threads[0];
        Assert.Equal("Alex", orion.From);
        Assert.Equal(2, orion.Emails.Count);
        Assert.Equal(new TimeOnly(9, 0), orion.Emails[0].ReceivedAt);
        Assert.Equal("Can you confirm by 12:00 today whether we can sign the NDA?", orion.Emails[0].Body);
        Assert.Equal(new TimeOnly(9, 40), orion.Emails[1].ReceivedAt);
        Assert.Equal("The deadline has moved from 12:00 to 15:00 today. Can we sign the NDA as it stands?", orion.Emails[1].Body);

        Assert.Equal("Ирина", threads[1].From);
        Assert.Equal("Счёт оплатили. Пересылаю для сведения.", threads[1].Emails[0].Body);
        Assert.Equal("Лена", threads[2].From);
    }

    [Fact]
    public void Sorts_emails_inside_a_thread_by_time()
    {
        var threads = MailParser.Parse("09:40\nAlex, Orion\nLater\n\n09:00\nAlex, Orion\nEarlier");

        var thread = Assert.Single(threads);
        Assert.Equal(["Earlier", "Later"], thread.Emails.Select(e => e.Body));
    }

    [Fact]
    public void Same_subject_in_different_case_is_one_thread()
    {
        var threads = MailParser.Parse("09:00\nAlex, NDA\nOne\n\n09:30\nAlex,  nda \nTwo");

        Assert.Single(threads);
        Assert.Equal(2, threads[0].Emails.Count);
    }

    [Fact]
    public void Accepts_tab_separated_rows_without_blank_lines()
    {
        var threads = MailParser.Parse("Время\tОт кого и тема\tТекст письма\r\n09:00\tAlex, Orion\tCan you confirm?\r\n09:10\tИрина, счёт № 17\tСчёт оплатили.");

        Assert.Equal(2, threads.Count);
        Assert.Equal(new TimeOnly(9, 0), threads[0].Emails[0].ReceivedAt);
        Assert.Equal("Alex", threads[0].From);
        Assert.Equal("Orion", threads[0].Subject);
        Assert.Equal("Can you confirm?", threads[0].Emails[0].Body);
        Assert.Equal("Ирина", threads[1].From);
    }

    [Fact]
    public void Keeps_every_line_of_a_multi_line_body()
    {
        var threads = MailParser.Parse("09:00\nЛена, Vega\nFirst line.\nSecond line.\n\n09:30\nЛена, Vega\nReply");

        Assert.Equal("First line.\nSecond line.", threads[0].Emails[0].Body);
    }

    [Fact]
    public void Header_without_comma_is_the_subject_only()
    {
        var thread = Assert.Single(MailParser.Parse("09:00\nNewsletter\nHello there"));

        Assert.Equal("", thread.From);
        Assert.Equal("Newsletter", thread.Subject);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n  ")]
    [InlineData("hello world\nthis is not a mail block")]
    public void Throws_a_format_error_when_no_email_is_recognized(string text)
    {
        Assert.Throws<MailFormatException>(() => MailParser.Parse(text));
    }
}
