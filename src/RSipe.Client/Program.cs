using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RSipe.Client;
using RSipe.Client.Scanning;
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
builder.Services.AddSingleton<StepTimerService>();
builder.Services.AddSingleton<CookingStore>();
builder.Services.AddSingleton<ShoppingStore>();
builder.Services.AddSingleton<TranslationChoice>();
builder.Services.AddSingleton<RecipeListStore>();
builder.Services.AddSingleton<RecipeMemory>();
builder.Services.AddSingleton<IRecipeCopyBackend, BrowserRecipeCopies>();
builder.Services.AddSingleton<RecipeCopyStore>();
builder.Services.AddSingleton<RecipeSearchState>();
builder.Services.AddSingleton<FindSearchState>();
builder.Services.AddSingleton<RecipeSortChoice>();
builder.Services.AddSingleton<FindSortChoice>();
builder.Services.AddSingleton<RecipeOwnerChoice>();
builder.Services.AddSingleton<FoodRulesStore>();
builder.Services.AddSingleton<EatingChoice>();
builder.Services.AddScoped<EatingCalls>();
builder.Services.AddSingleton<SwapStore>();
builder.Services.AddSingleton<RecipeEditor>();
builder.Services.AddSingleton<AccountStore>();
builder.Services.AddSingleton<WideScreen>();
// Scoped like the HttpClient they use. In WebAssembly there is one scope, so one per app.
builder.Services.AddScoped<ApiStatus>();
builder.Services.AddScoped<RecipeApi>();
builder.Services.AddScoped<RecipeCopies>();
builder.Services.AddScoped<AddedRecipes>();
builder.Services.AddScoped<ImportApi>();
builder.Services.AddScoped<ImportJobApi>();
builder.Services.AddScoped<AccountApi>();
builder.Services.AddScoped<AccountRefresh>();
builder.Services.AddScoped<GroupApi>();
builder.Services.AddScoped<InvitationStore>();
builder.Services.AddScoped<ProductApi>();
builder.Services.AddScoped<SwapApi>();
builder.Services.AddScoped<IngredientAdminApi>();
builder.Services.AddScoped<WeekApi>();

await builder.Build().RunAsync();
