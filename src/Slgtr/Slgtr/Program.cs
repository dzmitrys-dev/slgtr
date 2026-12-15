using Microsoft.AspNetCore.HttpOverrides;
using Slgtr.Agent;
using Slgtr.Client.Services;
using Slgtr.Components;
using Slgtr.Endpoints;
using Slgtr.Services;

var builder = WebApplication.CreateBuilder(args);

// Railway injects the port; outside a container the launch settings decide.
var injectedPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(injectedPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{injectedPort}");
}

// The app sits behind the platform's TLS proxy: the real client address is needed for the rate limits.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options => options.AddMailRateLimits());

// The key stays on the server; the browser only talks to /api.
builder.Services.AddSingleton(LlmOptions.FromEnvironment());
builder.Services.AddSingleton<DecisionVerifier>();
builder.Services.AddSingleton<MailAgents>();
builder.Services.AddSingleton<MailService>();

// Prerendering runs the client's components on the server once, so the services they inject must exist here too.
// They are never called during prerendering; the browser has its own copies.
builder.Services.AddSingleton<ReminderService>();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://prerender.invalid/") });
builder.Services.AddScoped<ApiClient>();

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseRateLimiter();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapMailApi();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Slgtr.Client._Imports).Assembly);

app.Run();
