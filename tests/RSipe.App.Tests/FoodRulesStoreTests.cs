using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The client's copy of the food rules: loaded once per sign-in, in memory only, and an answer that was on its
/// way when the member signed out is dropped, so it never reaches the next member on the device.
/// </summary>
public sealed class FoodRulesStoreTests
{
    private static readonly FoodRules Rules = new(DietLevel.Vegan, Allergens.Milk, [new IngredientName(1, "boter", null, null, null)], []);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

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
        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (store.Rules.Diet, store.Rules.AvoidAllergens));
        Assert.Equal("boter", Assert.Single(store.Rules.AvoidIngredients).NameNl);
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
        Assert.False(store.Rules.HasRules);
    }

    [Fact]
    public async Task Set_WhileTheLoadIsOnItsWay_KeepsTheNewRules()
    {
        var gate = new TaskCompletionSource();
        var handler = new Handler(HttpStatusCode.OK) { Gate = gate.Task };
        var store = new FoodRulesStore();
        var newRules = new FoodRules(null, Allergens.Eggs, [], []);

        var loading = store.EnsureLoadedAsync(Api(handler));
        store.Set(newRules);
        gate.SetResult();
        await loading;

        Assert.True(store.Loaded);
        Assert.Equal(Allergens.Eggs, store.Rules.AvoidAllergens);
        Assert.Empty(store.Rules.AvoidIngredients);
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
        store.Set(Rules);

        store.PickOriginal(7);
        Assert.True(store.PickedOriginal(7));
        Assert.False(store.PickedOriginal(8));

        store.Set(Rules);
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

        store.Set(Rules);

        Assert.False(store.PickedOriginal(7));
    }

    private static AccountApi Api(Handler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost") }, NullLogger<AccountApi>.Instance);

    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;

        public Task? Gate { get; init; }

        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Gate is not null)
                await Gate;

            return Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status) { Content = JsonContent.Create(Rules, RSipeJsonContext.Default.FoodRules) }
                : new HttpResponseMessage(Status);
        }
    }
}
