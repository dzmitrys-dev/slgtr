using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Slgtr.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// A WebAssembly host has a single scope, so one client serves the whole page.
builder.Services.AddSingleton(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
    Timeout = TimeSpan.FromSeconds(110),
});
builder.Services.AddSingleton<ApiClient>();
builder.Services.AddSingleton<ReminderService>();

await builder.Build().RunAsync();
