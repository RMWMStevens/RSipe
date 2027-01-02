using Microsoft.AspNetCore.HttpOverrides;
using RSipe.App.AtHome;
using RSipe.App.ClientErrors;
using RSipe.App.Food;
using RSipe.App.Groups;
using RSipe.App.Health;
using RSipe.App.Hosting;
using RSipe.App.Import;
using RSipe.App.Ingredients;
using RSipe.App.Login;
using RSipe.App.Offers;
using RSipe.App.Photos;
using RSipe.App.Products;
using RSipe.App.Push;
using RSipe.App.Recipes;
using RSipe.App.Security;
using RSipe.App.Sharing;
using RSipe.App.Statistics;
using RSipe.App.Swaps;
using RSipe.App.Telemetry;
using RSipe.App.Translations;
using RSipe.App.Week;
using RSipe.DAL;

// RecipeRules.BodyMax (the size budget of a recipe save) is below this, and Apache has the same limit
// (deploy/rsipe-com-ssl.conf): keep it that way.
const long MaxRequestBodyBytes = 1024 * 1024;
const string ConnectionStringName = "RSipe";

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
});

builder.Services.AddSystemd();
builder.Services.AddProblemDetails();
builder.AddRSipeTelemetry();

// Apache runs on the same server and calls the app through a socket file. Such a connection has no
// address, and ASP.NET Core then takes the headers without a check of the proxy; over TCP it trusts
// loopback only. Apache and Cloudflare redirect to https, so the app does no redirect of its own.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"The setting 'ConnectionStrings:{ConnectionStringName}' is missing. " +
        $"Set it, for example with the environment variable ConnectionStrings__{ConnectionStringName}.");
}

builder.Services.AddRSipeDatabase(connectionString);
builder.Services.AddRSipeRequestLimits();
builder.AddRSipeLogin();
builder.AddRSipePhotos(connectionString);
builder.Services.AddScoped<RecipeOrchestrator>();
builder.Services.AddScoped<RecipeActivityOrchestrator>();
builder.Services.AddScoped<PersonalNoteOrchestrator>();
builder.Services.AddScoped<RecipeRatingOrchestrator>();
builder.Services.AddScoped<CookedOrchestrator>();
builder.Services.AddScoped<StatisticsOrchestrator>();
builder.Services.AddSingleton<RecipeViewSweepService>();
builder.Services.AddHostedService(services => services.GetRequiredService<RecipeViewSweepService>());
builder.Services.AddSingleton<CookedSweepService>();
builder.Services.AddHostedService(services => services.GetRequiredService<CookedSweepService>());
builder.Services.AddScoped<ContributionOrchestrator>();
builder.Services.AddScoped<ShareOrchestrator>();
builder.Services.AddScoped<FoodRulesOrchestrator>();
builder.Services.AddScoped<GroupOrchestrator>();
builder.Services.AddScoped<GroupFoodRulesOrchestrator>();
builder.Services.AddScoped<SwapOrchestrator>();
builder.Services.AddScoped<IngredientAdminOrchestrator>();
builder.Services.AddSingleton<UnusedIngredientSweepService>();
builder.Services.AddHostedService(services => services.GetRequiredService<UnusedIngredientSweepService>());
builder.Services.AddScoped<WeekOrchestrator>();
builder.Services.AddScoped<DayEntryOrchestrator>();
builder.Services.AddSingleton<DayEntryRemovals>();
builder.Services.AddSingleton<WeekMealSweepService>();
builder.Services.AddScoped<AtHomeOrchestrator>();
builder.Services.AddSingleton<AtHomeRemovals>();
builder.Services.AddSingleton<AtHomeTakes>();
builder.Services.AddHostedService(services => services.GetRequiredService<WeekMealSweepService>());
builder.AddRSipeImport();
builder.AddRSipeProducts();
builder.AddRSipeOffers(connectionString);
builder.AddRSipeTranslation();
builder.AddRSipePush();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseErrorHandling();
app.UseLandingPageLanguage();

// Rewrites / to /index.html (the English landing page, unless the line above chose Dutch), and
// redirects /app to /app/. Routing runs after it, so the rewritten path finds its static file.
app.UseDefaultFiles();
app.UseRouting();
// Finds the signed-in member. While Login:Enabled is off, Production has no sign-in, so there
// every member-only endpoint answers 401.
app.UseAuthentication();

app.MapStaticAssets();
app.MapClientErrorEndpoint();
app.MapHealthEndpoint();
app.MapThirdPartyNotices();
app.MapRecipeEndpoints();
app.MapFoodRulesEndpoints();
app.MapSwapEndpoints();
app.MapIngredientAdminEndpoints();
app.MapGroupEndpoints();
app.MapWeekEndpoints();
app.MapDayEntryEndpoints();
app.MapAtHomeEndpoints();
app.MapPushEndpoints();
app.MapShareEndpoints();
app.MapPhotoEndpoints();
app.MapImportEndpoints();
app.MapProductEndpoints();
app.MapOffersEndpoints();
app.MapStatisticsEndpoints();
app.MapLoginEndpoints();
#if DEVELOPMENT_TOOLS
app.MapDevelopmentSignIn();
#endif
app.MapClientFallback();

app.Run();
