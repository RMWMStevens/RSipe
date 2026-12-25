using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Localization;
using RSipe.Client;
using RSipe.Client.Scanning;
using RSipe.Client.Services;

// Before RunAsync, which loads the resource files of the current culture.
AppCulture.Apply();

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.Logging.AddClientErrorReporting();

// The timeout is 30 s, not the .NET default of 100 s: Apache cuts a request at 30 s, so no call needs to
// wait longer, and a save that hangs gives up instead of holding the editor. Calls with their own limit
// (the health check, the recipe lists, the Me call) keep it. Photo sends go through js/photo.js and have no limit.
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress), Timeout = TimeSpan.FromSeconds(30) });
// The app's own localizer reads the .resx files, because the package Microsoft.Extensions.Localization makes the first download larger.
builder.Services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxLocalizer<>));
builder.Services.AddSingleton<BrowserStorage>();
builder.Services.AddSingleton<BrowserNotifications>();
builder.Services.AddSingleton<StartTimeStore>();
builder.Services.AddSingleton<StepTimerService>();
builder.Services.AddSingleton<CookingStore>();
builder.Services.AddSingleton<ShoppingStore>();
builder.Services.AddSingleton<TranslationChoice>();
builder.Services.AddSingleton<RecipeListStore>();
builder.Services.AddSingleton<RecipeMemory>();
builder.Services.AddSingleton<ShortMessages>();
builder.Services.AddSingleton<IRecipeCopyBackend, BrowserRecipeCopies>();
builder.Services.AddSingleton<RecipeCopyStore>();
builder.Services.AddSingleton<RecipeSearchState>();
builder.Services.AddSingleton<FindSearchState>();
builder.Services.AddSingleton<RecipeSortChoice>();
builder.Services.AddSingleton<FindSortChoice>();
builder.Services.AddSingleton<RecipeOwnerChoice>();
builder.Services.AddSingleton<HistoryChoice>();
builder.Services.AddSingleton<GroupByStoreChoice>();
builder.Services.AddScoped<OffersState>();
builder.Services.AddSingleton<FoodRulesStore>();
builder.Services.AddSingleton<EatingChoice>();
builder.Services.AddScoped<EatingCalls>();
builder.Services.AddSingleton<SwapStore>();
builder.Services.AddSingleton<RecipeEditor>();
builder.Services.AddSingleton<DeviceRecipeStore>();
builder.Services.AddSingleton<IPhotoFiles, BrowserPhotoFiles>();
builder.Services.AddSingleton<PendingPhotoStore>();
builder.Services.AddSingleton<KeptIngredients>();
builder.Services.AddSingleton<KeptAtHome>();
builder.Services.AddSingleton<AccountStore>();
builder.Services.AddSingleton<WideScreen>();
// Scoped like the HttpClient they use. In WebAssembly there is one scope, so one per app.
builder.Services.AddScoped<ApiStatus>();
builder.Services.AddScoped<RecipeApi>();
builder.Services.AddScoped<RecipeCopies>();
builder.Services.AddScoped<AddedRecipes>();
builder.Services.AddScoped<DeletedRecipes>();
builder.Services.AddScoped<ImportApi>();
builder.Services.AddScoped<ImportJobApi>();
builder.Services.AddScoped<Outbox>();
builder.Services.AddScoped<AccountApi>();
builder.Services.AddScoped<AccountRefresh>();
builder.Services.AddScoped<GroupApi>();
builder.Services.AddScoped<InvitationStore>();
builder.Services.AddScoped<ProductApi>();
builder.Services.AddScoped<SwapApi>();
builder.Services.AddScoped<IngredientAdminApi>();
builder.Services.AddScoped<WeekApi>();
builder.Services.AddScoped<AtHomeApi>();
builder.Services.AddScoped<CookedApi>();
builder.Services.AddScoped<OffersApi>();

await builder.Build().RunAsync();
