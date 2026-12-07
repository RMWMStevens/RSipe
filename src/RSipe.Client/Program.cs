using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RSipe.Client;
using RSipe.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddLocalization();
builder.Services.AddSingleton<BrowserStorage>();
builder.Services.AddSingleton<StartTimeStore>();

await builder.Build().RunAsync();
