namespace Slgtr.Agent;

/// <summary>Model routing for one OpenRouter key. Everything can be overridden with environment variables.</summary>
public sealed record LlmOptions
{
    public const string DefaultPrimaryModel = "deepseek/deepseek-v4.1-flash-1214";
    public const string DefaultFallbackModel = "deepseek/deepseek-v4.1-flash-1017";

    /// <summary>Server-side only; never reaches the browser.</summary>
    public string ApiKey { get; init; } = "";

    public string Endpoint { get; init; } = "https://openrouter.ai/api/v1";

    /// <summary>Cheap model that serves a normal request.</summary>
    public string PrimaryModel { get; init; } = DefaultPrimaryModel;

    /// <summary>Paid model that takes over when the primary one fails. Routed to the cheapest provider.</summary>
    public string FallbackModel { get; init; } = DefaultFallbackModel;

    /// <summary>Lifetime of OpenRouter's exact-response cache; identical pastes are answered from cache for free.</summary>
    public int CacheTtlSeconds { get; init; } = 3600;

    public TimeSpan CallTimeout { get; init; } = TimeSpan.FromSeconds(40);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public static LlmOptions FromEnvironment()
    {
        var primary = Environment.GetEnvironmentVariable("OPENROUTER_PRIMARY_MODEL");
        var fallback = Environment.GetEnvironmentVariable("OPENROUTER_FALLBACK_MODEL");
        var ttl = Environment.GetEnvironmentVariable("OPENROUTER_CACHE_TTL_SECONDS");

        return new LlmOptions
        {
            ApiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY") ?? "",
            PrimaryModel = primary is { Length: > 0 } ? primary : DefaultPrimaryModel,
            FallbackModel = fallback is { Length: > 0 } ? fallback : DefaultFallbackModel,
            CacheTtlSeconds = int.TryParse(ttl, out var seconds) && seconds > 0 ? seconds : 3600,
        };
    }
}
