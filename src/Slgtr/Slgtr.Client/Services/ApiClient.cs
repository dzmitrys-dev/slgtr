using System.Net.Http.Json;
using System.Text.Json;
using Slgtr.Contracts;

namespace Slgtr.Client.Services;

/// <summary>A non-success answer from the API; <see cref="Code"/> is the machine-readable reason.</summary>
public sealed class ApiException(int statusCode, string? code, string? message)
    : Exception(message ?? $"HTTP {statusCode}")
{
    public int StatusCode { get; } = statusCode;

    public string? Code { get; } = code;
}

/// <summary>
/// Calls the server on behalf of the browser. The server may be asleep (Railway stops idle services and wakes
/// them on the next request), so every real call is preceded by a health probe loop.
/// </summary>
public sealed class ApiClient(HttpClient http)
{
    /// <summary>How long a wake-up may take before the UI gives up and says so.</summary>
    public static readonly TimeSpan WakeBudget = TimeSpan.FromSeconds(75);

    private static readonly TimeSpan HealthTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WakeRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestBudget = TimeSpan.FromSeconds(100);

    /// <summary>Asks whether the server is up. Never throws: an unreachable server is a normal state here.</summary>
    public async Task<HealthResponse> HealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(HealthTimeout);

            // The query string defeats any cache: a wake-up probe must always reach the server.
            var health = await http.GetFromJsonAsync<HealthResponse>($"api/healthz?t={Guid.NewGuid():N}", timeout.Token);
            return health ?? new HealthResponse("unreachable", false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            return new HealthResponse("unreachable", false);
        }
    }

    /// <summary>
    /// Probes until the server answers or <see cref="WakeBudget"/> runs out. <paramref name="onFirstMiss"/> runs
    /// once, right after the first failed probe, so the UI can switch to "waking the server".
    /// </summary>
    public async Task<HealthResponse> WaitUntilAwakeAsync(Action? onFirstMiss = null, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow + WakeBudget;
        HealthResponse last;
        do
        {
            last = await HealthAsync(ct);
            if (last.Status == "ok")
            {
                return last;
            }

            onFirstMiss?.Invoke();
            onFirstMiss = null;
            if (DateTime.UtcNow >= deadline)
            {
                return last;
            }

            await Task.Delay(WakeRetryDelay, ct);
        }
        while (!ct.IsCancellationRequested);

        return last;
    }

    public async Task<T> PostAsync<T>(string url, object body, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestBudget);

        using var response = await http.PostAsJsonAsync(url, body, timeout.Token);
        if (response.IsSuccessStatusCode)
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: timeout.Token)
                   ?? throw new ApiException((int)response.StatusCode, "empty", "The server returned an empty answer.");
        }

        var error = await ReadErrorAsync(response, timeout.Token);
        throw new ApiException((int)response.StatusCode, error?.Code, error?.Message);
    }

    private static async Task<ApiError?> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiError>(cancellationToken: ct);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
