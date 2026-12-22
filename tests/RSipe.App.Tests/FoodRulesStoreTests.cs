using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The client's copy of the food rules: loaded once per sign-in, in memory only, and an answer that was on its
/// way when the member signed out is dropped, so it never reaches the next member on the device. The copy holds the
/// member's own rules and the part of their default group.
/// </summary>
public sealed class FoodRulesStoreTests
{
    private static readonly FoodRules Mine = new(DietLevel.Vegan, Allergens.Milk, [new IngredientName(1, "boter", null, null, null)], []);
    private static readonly GroupFoodRulePart Part = new(4, "Home", DietLevel.Vegetarian, Allergens.Peanuts, [new IngredientName(2, "gehakt", null, null, null)]);
    private static readonly CheckedFoodRules Loaded = new(Mine, Part);

    [Fact]
    public async Task EnsureLoadedAsync_LoadsOnce_AndRaisesChanged()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new FoodRulesStore();
        var changed = 0;
        store.Changed += () => changed++;

        await store.EnsureLoadedAsync(Api(handler));
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.Loaded);
        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (store.Checked.Mine.Diet, store.Checked.Mine.AvoidAllergens));
        Assert.Equal("boter", Assert.Single(store.Checked.Mine.AvoidIngredients).NameNl);
        Assert.Equal("Home", store.Checked.Group!.GroupName);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task EnsureLoadedAsync_TwoPagesAtOnce_ShareOneCall()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new FoodRulesStore();
        var api = Api(handler);

        await Task.WhenAll(store.EnsureLoadedAsync(api), store.EnsureLoadedAsync(api));

        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task EnsureLoadedAsync_AfterAFailure_TriesAgain()
    {
        var handler = new Handler(HttpStatusCode.InternalServerError);
        var store = new FoodRulesStore();

        await store.EnsureLoadedAsync(Api(handler));
        Assert.False(store.Loaded);
        handler.Status = HttpStatusCode.OK;
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.Loaded);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Forget_WhileTheCallIsOnItsWay_DropsTheAnswer()
    {
        var gate = new TaskCompletionSource();
        var handler = new Handler(HttpStatusCode.OK) { Gate = gate.Task };
        var store = new FoodRulesStore();

        var loading = store.EnsureLoadedAsync(Api(handler));
        store.Forget();
        gate.SetResult();
        await loading;

        Assert.False(store.Loaded);
        Assert.False(store.Checked.Mine.HasRules);
        Assert.Null(store.Checked.Group);
    }

    [Fact]
    public async Task Set_WhileTheLoadIsOnItsWay_KeepsTheNewRules()
    {
        var gate = new TaskCompletionSource();
        var handler = new Handler(HttpStatusCode.OK) { Gate = gate.Task };
        var store = new FoodRulesStore();
        var newRules = new CheckedFoodRules(new FoodRules(null, Allergens.Eggs, [], []), null);

        var loading = store.EnsureLoadedAsync(Api(handler));
        store.Set(newRules);
        gate.SetResult();
        await loading;

        Assert.True(store.Loaded);
        Assert.Equal(Allergens.Eggs, store.Checked.Mine.AvoidAllergens);
        Assert.Empty(store.Checked.Mine.AvoidIngredients);
        Assert.Null(store.Checked.Group);
    }

    [Fact]
    public void SetMine_ReplacesTheOwnRules_AndKeepsTheGroupPart()
    {
        var store = new FoodRulesStore();
        store.Set(Loaded);

        store.SetMine(new FoodRules(null, Allergens.Eggs, [], []));

        Assert.Equal(Allergens.Eggs, store.Checked.Mine.AvoidAllergens);
        Assert.Equal("Home", store.Checked.Group!.GroupName);
        Assert.Equal(Allergens.Eggs | Allergens.Peanuts, store.Checked.Merged.AvoidAllergens);
    }

    [Fact]
    public async Task Invalidate_KeepsTheRulesInUse_AndTheNextEnsureLoadedReadsThemAgain()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new FoodRulesStore();
        await store.EnsureLoadedAsync(Api(handler));

        store.Invalidate();
        Assert.False(store.Loaded);
        Assert.Equal("Home", store.Checked.Group!.GroupName);

        await store.EnsureLoadedAsync(Api(handler));
        Assert.True(store.Loaded);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Invalidate_WhileTheCallIsOnItsWay_DropsTheOldAnswer()
    {
        var gate = new TaskCompletionSource();
        var handler = new Handler(HttpStatusCode.OK) { Gate = gate.Task };
        var store = new FoodRulesStore();

        var loading = store.EnsureLoadedAsync(Api(handler));
        store.Invalidate();
        gate.SetResult();
        await loading;

        Assert.False(store.Loaded);
    }

    [Fact]
    public async Task Forget_ThenEnsureLoaded_LoadsForTheNextMember()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new FoodRulesStore();
        await store.EnsureLoadedAsync(Api(handler));

        store.Forget();
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.Loaded);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void PickOriginal_IsKept_UntilTheRulesAreSetAgain_OrTheMemberIsForgotten()
    {
        var store = new FoodRulesStore();
        store.Set(Loaded);

        store.PickOriginal(7);
        Assert.True(store.PickedOriginal(7));
        Assert.False(store.PickedOriginal(8));

        store.Set(Loaded);
        Assert.False(store.PickedOriginal(7));

        store.PickOriginal(7);
        store.Forget();
        Assert.False(store.PickedOriginal(7));
    }

    [Fact]
    public void UnpickOriginal_DropsThePick_OfThatRecipeOnly()
    {
        var store = new FoodRulesStore();
        store.PickOriginal(7);
        store.PickOriginal(8);

        store.UnpickOriginal(7);

        Assert.False(store.PickedOriginal(7));
        Assert.True(store.PickedOriginal(8));
    }

    [Fact]
    public async Task EnsureLoadedAsync_TheFirstLoad_KeepsAPickMadeBeforeTheRulesArrived()
    {
        var store = new FoodRulesStore();
        store.PickOriginal(7);

        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.OK)));

        Assert.True(store.PickedOriginal(7));
    }

    [Fact]
    public void Set_BeforeTheFirstLoad_DropsAPickOfTheOriginal()
    {
        var store = new FoodRulesStore();
        store.PickOriginal(7);

        store.Set(Loaded);

        Assert.False(store.PickedOriginal(7));
    }

    [Fact]
    public async Task EnsureLoadedAsync_AnAnswerThatIsNotOk_SetsLoadFailed_AndRaisesChanged_AndAGoodLoadClearsIt()
    {
        var handler = new Handler(HttpStatusCode.InternalServerError);
        var store = new FoodRulesStore();
        var changed = 0;
        store.Changed += () => changed++;

        await store.EnsureLoadedAsync(Api(handler));
        Assert.True(store.LoadFailed);
        Assert.Equal(1, changed);

        // A second failure changes nothing, so the page does not draw again.
        await store.EnsureLoadedAsync(Api(handler));
        Assert.True(store.LoadFailed);
        Assert.Equal(1, changed);

        handler.Status = HttpStatusCode.OK;
        await store.EnsureLoadedAsync(Api(handler));
        Assert.False(store.LoadFailed);
        Assert.True(store.Loaded);
    }

    [Fact]
    public async Task EnsureLoadedAsync_ANetworkError_SetsLoadFailed()
    {
        var store = new FoodRulesStore();

        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.OK) { Throws = true }));

        Assert.True(store.LoadFailed);
    }

    [Fact]
    public async Task EnsureLoadedAsync_A401_SetsNothing()
    {
        var store = new FoodRulesStore();

        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.Unauthorized)));

        Assert.False(store.LoadFailed);
    }

    [Fact]
    public async Task EnsureLoadedAsync_ADroppedAnswer_SetsNothing()
    {
        var gate = new TaskCompletionSource();
        var store = new FoodRulesStore();

        var loading = store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.InternalServerError) { Gate = gate.Task }));
        store.Forget();
        gate.SetResult();
        await loading;

        Assert.False(store.LoadFailed);
    }

    [Fact]
    public async Task EnsureLoadedAsync_AfterInvalidate_AFailedReloadKeepsTheOldRules_AndSetsNothing()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new FoodRulesStore();
        await store.EnsureLoadedAsync(Api(handler));

        store.Invalidate();
        handler.Status = HttpStatusCode.InternalServerError;
        await store.EnsureLoadedAsync(Api(handler));

        Assert.False(store.LoadFailed);
        Assert.Equal("Home", store.Checked.Group!.GroupName);
    }

    [Fact]
    public async Task SetAndForget_AfterAFailedLoad_ClearLoadFailed()
    {
        var store = new FoodRulesStore();
        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.InternalServerError)));
        Assert.True(store.LoadFailed);
        store.Set(Loaded);
        Assert.False(store.LoadFailed);

        store.Forget();
        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.InternalServerError)));
        Assert.True(store.LoadFailed);
        store.Forget();
        Assert.False(store.LoadFailed);
    }

    // Nobody is picked as eating, so the call goes out as it is.
    private static AccountApi Api(Handler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var storage = new FakeStorage();
        var choice = new EatingChoice(storage, new FoodRulesStore(), new RecipeListStore(storage), new RecipeSearchState(), new FindSearchState());
        var groups = new GroupApi(http, NullLogger<GroupApi>.Instance, RecipeKit.Status(), RecipeKit.Kept());
        return new AccountApi(http, NullLogger<AccountApi>.Instance, new EatingCalls(choice, groups), RecipeKit.Status(), RecipeKit.Kept());
    }

    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;

        public Task? Gate { get; init; }

        /// <summary>The call fails like a lost connection.</summary>
        public bool Throws { get; init; }

        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Throws)
            {
                throw new HttpRequestException("offline");
            }

            if (Gate is not null)
            {
                await Gate;
            }

            return Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status) { Content = JsonContent.Create(Loaded, RSipeJsonContext.Default.CheckedFoodRules) }
                : new HttpResponseMessage(Status);
        }
    }
}
