namespace Slgtr.Mail;

/// <summary>Script of a letter by letter count: enough Cyrillic letters means Russian, anything else means English.</summary>
public static class LanguageDetector
{
    public static string Detect(string? text)
    {
        var cyrillic = 0;
        var latin = 0;
        foreach (var c in text ?? "")
        {
            if (c is >= 'А' and <= 'я' or 'Ё' or 'ё') cyrillic++;
            else if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z') latin++;
        }

        return cyrillic > 0 && cyrillic * 3 >= latin ? "ru" : "en";
    }
}
