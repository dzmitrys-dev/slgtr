using Slgtr.Agent;

namespace Slgtr.Tests;

public class MailAgentsTests
{
    [Fact]
    public void Clean_strips_a_code_fence()
    {
        const string text = "```\nThanks, we are reviewing it.\n```";

        Assert.Equal("Thanks, we are reviewing it.", MailAgents.Clean(text));
    }

    [Theory]
    [InlineData("Reply: Thanks, we are reviewing it.", "Thanks, we are reviewing it.")]
    [InlineData("Ответ: Спасибо, разбираемся.", "Спасибо, разбираемся.")]
    [InlineData("  Thanks, we are reviewing it.  \n  ", "Thanks, we are reviewing it.")]
    public void Clean_strips_a_leading_label_and_outer_whitespace(string text, string expected)
    {
        Assert.Equal(expected, MailAgents.Clean(text));
    }

    [Fact]
    public void Clean_keeps_the_lines_of_a_multi_line_draft()
    {
        const string text = "Лена, добрый день!  \nЗапрос получил.  ";

        Assert.Equal("Лена, добрый день!\nЗапрос получил.", MailAgents.Clean(text));
    }

    [Theory]
    [InlineData("meta/muse-ember-1.1:free", "muse-ember-1.1:free")]
    [InlineData("deepseek/deepseek-v4.1-flash-1017", "deepseek-v4.1-flash-1017")]
    [InlineData("no-vendor", "no-vendor")]
    public void Short_model_name_drops_the_vendor(string model, string expected)
    {
        Assert.Equal(expected, MailAgents.ShortModelName(model));
    }
}
