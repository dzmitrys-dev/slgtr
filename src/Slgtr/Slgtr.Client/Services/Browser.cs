using Microsoft.JSInterop;

namespace Slgtr.Client.Services;

/// <summary>What the user typed, restored after a reload.</summary>
public sealed record SavedInput(string Emails, string Now);

/// <summary>
/// The two things the interface needs from the browser itself. Storage is best effort:
/// in a private window it may be refused, and the page then simply starts from the sample.
/// </summary>
public static class Browser
{
    private const string Module = "./js/app.js";

    public static async Task<SavedInput?> LoadInputAsync(IJSRuntime js)
    {
        try
        {
            return await (await js.InvokeAsync<IJSObjectReference>("import", Module))
                .InvokeAsync<SavedInput?>("loadInput");
        }
        catch (JSException)
        {
            return null;
        }
    }

    public static async Task SaveInputAsync(IJSRuntime js, string emails, string now)
    {
        try
        {
            await (await js.InvokeAsync<IJSObjectReference>("import", Module))
                .InvokeVoidAsync("saveInput", emails, now);
        }
        catch (JSException)
        {
            // Without storage the letters stay in the text box for as long as the page is open.
        }
    }

    public static async Task<bool> CopyAsync(IJSRuntime js, string text)
    {
        try
        {
            return await (await js.InvokeAsync<IJSObjectReference>("import", Module))
                .InvokeAsync<bool>("copyText", text);
        }
        catch (JSException)
        {
            return false;
        }
    }
}

/// <summary>Russian plural forms and short labels.</summary>
public static class Ru
{
    public static string Plural(int count, string one, string few, string many)
    {
        var last = count % 10;
        var penultimate = count / 10 % 10;
        return penultimate == 1 ? many : last == 1 ? one : last is >= 2 and <= 4 ? few : many;
    }

    private static readonly string[] Weekdays = ["вс", "пн", "вт", "ср", "чт", "пт", "сб"];
    private static readonly string[] Months =
    [
        "января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря",
    ];

    /// <summary>"пн, 14 декабря". Weekday and month names are listed by hand: the WebAssembly runtime has no culture data.</summary>
    public static string Date(DateTime date) => $"{Weekdays[(int)date.DayOfWeek]}, {date.Day} {Months[date.Month - 1]}";

    public static string Elapsed(int milliseconds) =>
        milliseconds < 1000 ? $"{milliseconds} мс" : $"{milliseconds / 1000.0:F1} с".Replace('.', ',');

    public static string Span(TimeSpan span)
    {
        var hours = (int)span.TotalHours;
        var minutes = span.Minutes;
        return hours == 0 ? $"{minutes} мин" : minutes == 0 ? $"{hours} ч" : $"{hours} ч {minutes} мин";
    }
}
