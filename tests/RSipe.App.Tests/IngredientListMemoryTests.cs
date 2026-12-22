using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.App.Tests;

/// <summary>
/// The ingredient list in memory: asked once, dropped after a call that can change it or that names its ingredients, and asked
/// again after an hour (docs/features/offline-drafts.md, The ingredient list).
/// </summary>
public sealed class IngredientListMemoryTests
{
    private static readonly RecipeSave Recipe = new("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, 30, StepLayout.PrepFirst, SourceKind.Own, null, null, null, 0, [], [], []);
    private static readonly ContributedVariationSave Variation = new(0, "Vegan", [], [], VariationCode.Vegan);
    private static readonly IngredientAdminSave Ingredient = new("linzen", null, "lentils", null, DietLevel.Vegan, Allergens.None);

    private readonly OutboxKit.ManualClock _clock = new();
    private readonly Server _server = new();
    private readonly KeptIngredients _kept;
    private readonly RecipeApi _recipes;
    private readonly IngredientAdminApi _admin;
    private readonly AccountApi _account;
    private readonly GroupApi _groups;
    private readonly SwapApi _swaps;

    public IngredientListMemoryTests()
    {
        var http = new HttpClient(_server) { BaseAddress = new Uri("http://localhost") };
        var status = new OutboxKit.FakeStatus();
        _kept = new KeptIngredients(new FakeStorage(), _clock);
        _recipes = new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), status, _kept);
        _admin = new IngredientAdminApi(http, NullLogger<IngredientAdminApi>.Instance, status, _kept);
        _groups = new GroupApi(http, NullLogger<GroupApi>.Instance, status, _kept);
        _account = new AccountApi(http, NullLogger<AccountApi>.Instance, RecipeKit.Eating(http), status, _kept);
        _swaps = new SwapApi(http, NullLogger<SwapApi>.Instance, status, _kept);
    }

    private async Task<string> ReadAsync()
    {
        var result = await _recipes.IngredientsAsync();
        return Assert.Single(result.Value!).NameNl!;
    }

    [Fact]
    public async Task IngredientsAsync_ASecondTime_SendsNoCall()
    {
        await ReadAsync();

        Assert.Equal(("linzen 1", 1), (await ReadAsync(), _server.Reads));
    }

    [Fact]
    public async Task IngredientsAsync_AfterAnHour_AsksAgain()
    {
        await ReadAsync();
        _clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(("linzen 1", 1), (await ReadAsync(), _server.Reads));

        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(("linzen 2", 2), (await ReadAsync(), _server.Reads));
    }

    public static TheoryData<string, HttpStatusCode> Changes()
    {
        var data = new TheoryData<string, HttpStatusCode>();
        foreach (var call in (string[])["create", "save", "publish", "delete", "add variation", "save variation", "remove variation", "admin add", "admin change", "admin remove", "food rules", "group food rules", "add swap"])
        {
            data.Add(call, HttpStatusCode.NoContent);
            data.Add(call, HttpStatusCode.InternalServerError);
        }

        return data;
    }

    private Task CallAsync(string call) => call switch
    {
        "create" => _recipes.CreateAsync(Recipe),
        "save" => _recipes.SaveAsync(1, Recipe),
        "publish" => _recipes.PublishAsync(1),
        "delete" => _recipes.DeleteAsync(1),
        "add variation" => _recipes.AddVariationAsync(1, Variation),
        "save variation" => _recipes.SaveVariationAsync(1, 2, Variation),
        "remove variation" => _recipes.RemoveVariationAsync(1, 2),
        "admin add" => _admin.AddAsync(Ingredient),
        "admin change" => _admin.ChangeAsync(1, Ingredient),
        "admin remove" => _admin.RemoveAsync(1, null),
        "food rules" => _account.SaveFoodRulesAsync(new FoodRulesSave(null, Allergens.None, [1], [])),
        "group food rules" => _groups.SaveFoodRulesAsync(3, new GroupFoodRulesSave(null, Allergens.None, [1])),
        "add swap" => _swaps.AddAsync(new SwapSave(1, 2, 1m, null, null, null)),
        _ => throw new ArgumentOutOfRangeException(nameof(call)),
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task ACallThatChangesOrNamesTheList_DropsIt_WhateverTheAnswer(string call, HttpStatusCode status)
    {
        await ReadAsync();
        _server.ChangeStatus = status;

        await CallAsync(call);

        Assert.Equal(("linzen 2", 2), (await ReadAsync(), _server.Reads));
    }

    [Fact]
    public async Task IngredientsAsync_AnAnswerThatAChangeOvertook_IsNotKept()
    {
        await ReadAsync();
        _clock.Advance(KeptIngredients.MemoryAge);
        var held = _server.Hold();
        var reading = ReadAsync();
        await CallAsync("delete");
        held.SetResult();

        Assert.Equal("linzen 2", await reading);

        Assert.Equal("linzen 1", Assert.Single(_kept.Ingredients!).NameNl);
        Assert.Equal(("linzen 3", 3), (await ReadAsync(), _server.Reads));
    }

    [Fact]
    public async Task IngredientsAsync_AnAnswerThatASignOutOvertook_IsNotKept()
    {
        var held = _server.Hold();
        var reading = ReadAsync();
        _kept.Clear();
        held.SetResult();

        await reading;

        Assert.Null(_kept.Ingredients);
        Assert.Null(_kept.InMemory);
    }

    /// <summary>Answers each read of the list with one ingredient that holds the number of the read.</summary>
    private sealed class Server : HttpMessageHandler
    {
        private TaskCompletionSource? _hold;

        public int Reads { get; private set; }

        public HttpStatusCode ChangeStatus { get; set; } = HttpStatusCode.NoContent;

        /// <summary>The next read waits until the result is set.</summary>
        public TaskCompletionSource Hold() => _hold = new TaskCompletionSource();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Get)
                return new HttpResponseMessage(ChangeStatus);

            var number = ++Reads;
            if (_hold is { } hold)
            {
                _hold = null;
                await hold.Task;
            }

            var json = $$"""[{"id":1,"nameNl":"linzen {{number}}","pluralNl":null,"nameEn":"lentils","pluralEn":null}]""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
