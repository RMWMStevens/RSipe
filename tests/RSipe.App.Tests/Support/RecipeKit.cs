using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Health;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>Builds the recipe, and the calls around it, that a client test works with.</summary>
internal static class RecipeKit
{
    /// <summary>
    /// An <see cref="ApiStatus"/> whose health check answers 200 at once: a failed call starts that check and the
    /// app stays online, so a test that does not look at the connection state sees nothing of it.
    /// </summary>
    public static ApiStatus Status()
    {
        var http = new HttpClient(new HealthHandler()) { BaseAddress = new Uri("http://localhost") };
        return new ApiStatus(http, new FakeStorage(), null!, NullLogger<ApiStatus>.Instance);
    }

    // Answers every request with the health JSON, so the status's own check settles at once.
    private sealed class HealthHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new HealthResponse(HealthStatus.Ok, "1.0"), RSipeJsonContext.Default.HealthResponse),
            });
    }

    /// <summary>Returns the who's eating calls of a device where nobody is picked: a call goes out once, as it is.</summary>
    public static EatingCalls Eating(HttpClient http)
    {
        var storage = new FakeStorage();
        var choice = new EatingChoice(storage, new FoodRulesStore(), new RecipeListStore(storage), new RecipeSearchState(), new FindSearchState());
        return new EatingCalls(choice, new GroupApi(http, NullLogger<GroupApi>.Instance, Status(), Kept()));
    }

    /// <summary>Returns the account store of a device with nobody signed in, over fake storage: it clears <paramref name="copies"/> when a session ends.</summary>
    public static AccountStore Account(RecipeCopyStore copies, RecipeListStore list, RecipeMemory memory) =>
        Account(new FakeStorage(), copies, list, memory);

    /// <summary>Returns an account store over <paramref name="storage"/>, where a test can read and write <c>rsipe.account</c>.</summary>
    public static AccountStore Account(FakeStorage storage, PendingPhotoStore? photos = null) =>
        Account(storage, new RecipeCopyStore(new FakeRecipeCopies(), NullLogger<RecipeCopyStore>.Instance), new RecipeListStore(storage), new RecipeMemory(), photos: photos);

    /// <summary>Returns an account store that clears <paramref name="kept"/> when a session ends.</summary>
    public static AccountStore Account(FakeStorage storage, KeptIngredients kept) =>
        Account(storage, new RecipeCopyStore(new FakeRecipeCopies(), NullLogger<RecipeCopyStore>.Instance), new RecipeListStore(storage), new RecipeMemory(), kept);

    private static AccountStore Account(FakeStorage storage, RecipeCopyStore copies, RecipeListStore list, RecipeMemory memory, KeptIngredients? kept = null,
        PendingPhotoStore? photos = null)
    {
        var food = new FoodRulesStore();
        var search = new RecipeSearchState();
        var find = new FindSearchState();
        return new AccountStore(storage, list, new RecipeEditor(), new StepTimerService(storage, NullLogger<StepTimerService>.Instance),
            new CookingStore(storage), search, find, food, new ShoppingStore(storage), copies, memory,
            new EatingChoice(storage, food, list, search, find), Device(storage), kept ?? new KeptIngredients(storage),
            new KeptAtHome(storage),
            photos ?? new PendingPhotoStore(storage, new FakePhotoFiles()), new FakeNotifications(), new ShortMessages());
    }

    /// <summary>Returns the kept ingredient lists of an empty device.</summary>
    public static KeptIngredients Kept() => new(new FakeStorage());

    /// <summary>Returns the unsent recipes of a device, over <paramref name="storage"/> or an empty one.</summary>
    public static DeviceRecipeStore Device(FakeStorage? storage = null) =>
        new(storage ?? new FakeStorage(), NullLogger<DeviceRecipeStore>.Instance);

    /// <summary>Returns the unsent recipes of an empty device, and its storage.</summary>
    public static DeviceRecipeStore Device(out FakeStorage storage) => Device(storage = new FakeStorage());

    /// <summary>Returns a published recipe of the author "Cook", with no lines, steps or labels.</summary>
    public static RecipeDetails Details(int id, int version = 1, string name = "Soup", RecipeTranslated? translated = null) =>
        new(id, name, null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Cook", version, [], [], [], [], Translated: translated);
}
