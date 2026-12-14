using Slgtr.Agent;

namespace Slgtr.Tests;

public class CommitmentGuardTests
{
    [Theory]
    [InlineData("Hi Alex, we can confirm that we can sign the NDA as it stands.")]
    [InlineData("Let's proceed with signing the agreement.")]
    [InlineData("We have already sent the signed copy.")]
    [InlineData("That's confirmed on our side.")]
    [InlineData("Подтверждаем готовность подписать NDA.")]
    [InlineData("Мы согласны на предложенные условия.")]
    [InlineData("Договор подписан, счёт оплатили.")]
    [InlineData("Одобряем приложение в текущей редакции.")]
    [InlineData("Можно подписывать.")]
    public void Flags_a_draft_that_commits_to_something(string draft)
    {
        Assert.NotEmpty(CommitmentGuard.Find(draft));
    }

    [Theory]
    [InlineData("Thanks for the update on the 15:00 deadline. We are still reviewing the NDA as it stands, and the decision will follow.")]
    [InlineData("Лена, добрый день! Запрос получил, разбираюсь. Ответ направлю отдельным письмом.")]
    [InlineData("Ирина, спасибо, приняли к сведению.")]
    [InlineData("We cannot confirm the signing today; the decision will follow.")]
    [InlineData("Мы не подтверждаем согласие до внутреннего решения.")]
    public void Leaves_a_non_committal_draft_alone(string draft)
    {
        Assert.Empty(CommitmentGuard.Find(draft));
    }

    [Fact]
    public void Reports_the_offending_phrase_so_the_writer_can_be_told_what_to_remove()
    {
        var hits = CommitmentGuard.Find("We can confirm that we can sign the NDA.");

        Assert.Contains("can confirm", hits[0]);
    }
}
