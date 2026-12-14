using Slgtr.Mail;

namespace Slgtr.Tests;

public class LanguageDetectorTests
{
    [Theory]
    [InlineData("Can you confirm by 12:00 today whether we can sign the NDA?", "en")]
    [InlineData("Пришли правки к приложению сегодня до 14:00.", "ru")]
    [InlineData("Счёт № 17 по договору NDA-2026 оплачен", "ru")]
    [InlineData("NDA-2026", "en")]
    public void Detects_the_script_of_a_thread(string text, string expected)
    {
        Assert.Equal(expected, LanguageDetector.Detect(text));
    }
}
