using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Slgtr.Agent;
using Slgtr.Contracts;
using Slgtr.Mail;
using Slgtr.Services;

namespace Slgtr.Endpoints;

/// <summary>The JSON API the WebAssembly client calls. Letter texts never reach the log.</summary>
public static class ApiEndpoints
{
    public const string SummaryPolicy = "summary";
    public const string DraftPolicy = "draft";

    public static RateLimiterOptions AddMailRateLimits(this RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, ct) =>
            await context.HttpContext.Response.WriteAsJsonAsync(
                new ApiError("rate_limited", "Too many requests, try again in a minute."), ct);

        options.AddPolicy(SummaryPolicy, context =>
            RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

        options.AddPolicy(DraftPolicy, context =>
            RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

        return options;
    }

    public static IEndpointRouteBuilder MapMailApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/healthz", (MailAgents agents) => Results.Json(new HealthResponse("ok", agents.IsConfigured)));

        api.MapPost("/summary", async (SummaryRequest request, MailService mail, ILogger<Program> log, CancellationToken ct) =>
                await TryAsync(async () => Results.Ok(await mail.SummarizeAsync(request.Emails, request.Now, ct)), log, ct))
            .RequireRateLimiting(SummaryPolicy);

        api.MapPost("/draft", async (DraftRequest request, MailService mail, ILogger<Program> log, CancellationToken ct) =>
                await TryAsync(async () => Results.Ok(await mail.DraftAsync(request.Emails, request.Now, request.Key, request.Deadline, ct)), log, ct))
            .RequireRateLimiting(DraftPolicy);

        return app;
    }

    /// <summary>Maps failures to a short machine-readable error; the client picks the user's wording by code.</summary>
    private static async Task<IResult> TryAsync(Func<Task<IResult>> work, ILogger log, CancellationToken ct)
    {
        try
        {
            return await work();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Results.StatusCode(499);
        }
        catch (MailFormatException e)
        {
            return Error(StatusCodes.Status400BadRequest, ApiErrors.BadMailFormat, e.Message);
        }
        catch (LlmNotConfiguredException)
        {
            return Error(StatusCodes.Status503ServiceUnavailable, ApiErrors.LlmNotConfigured, "The server has no OpenRouter API key.");
        }
        catch (LlmFailedException e)
        {
            return Error(StatusCodes.Status502BadGateway, ApiErrors.LlmUnavailable, e.Message);
        }
        catch (Exception e)
        {
            log.LogError(e, "Unhandled failure in the mail API.");
            return Error(StatusCodes.Status502BadGateway, ApiErrors.LlmUnavailable, $"The model call failed unexpectedly ({e.GetType().Name}).");
        }
    }

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new ApiError(code, message), statusCode: status);

    private static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
