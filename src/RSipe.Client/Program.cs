using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RSipe.Client;
using RSipe.Client.Services;

// Before RunAsync, which loads the resource files of the current culture.
AppCulture.Apply();

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.Logging.AddClientErrorReporting();

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddLocalization();
builder.Services.AddSingleton<BrowserStorage>();
builder.Services.AddSingleton<StartTimeStore>();
// Scoped like the HttpClient it uses. In WebAssembly there is one scope, so one per app.
builder.Services.AddScoped<ApiStatus>();

await builder.Build().RunAsync();
