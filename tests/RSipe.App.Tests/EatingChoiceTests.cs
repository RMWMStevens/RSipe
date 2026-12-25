using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// Who's eating on the device (docs/features/whos-eating.md): the pick that is kept, what goes when it changes, and the
/// second try of a call when the server answers that it does not know the pick.
/// </summary>
public sealed class EatingChoiceTests
{
    private const string Key = "rsipe.eating";

    private readonly FakeStorage _storage = new();
    private readonly RecipeListStore _list;
    private readonly RecipeSearchState _search = new();
    private readonly FindSearchState _find = new();
    private readonly FoodRulesStore _food = new();
    private readonly EatingChoice _choice;

    public EatingChoiceTests()
    {
        _list = new RecipeListStore(_storage);
        _choice = NewChoice();
    }

    private EatingChoice NewChoice() => new(_storage, _food, _list, _search, _find);

    [Fact]
    public void Set_AGroup_IsKeptWithItsName()
    {
        _choice.Set(EatingPick.Group(3), "Home");

        var next = NewChoice();

        Assert.Equal(EatingPick.Group(3), next.Pick);
        Assert.Equal("Home", next.GroupName);
    }

    [Fact]
    public void Set_APickThatWasChecked_DropsItsMarksAndResults()
    {
        _list.Update([new RecipeSummary(1, "Dal", RecipeTypes.Dinner, 30, "Ben", false, false, BreaksRules: true, Dislikes: 2, FitsWithVariation: true)]);
        _search.Results = _list.Recipes;
        _find.All = _list.Recipes;
        _find.Results = _list.Recipes;
        _food.Set(CheckedFoodRules.None);
        var version = _choice.Version;

        _choice.Set(EatingPick.OnlyMe);

        var recipe = Assert.Single(_list.Recipes!);
        Assert.False(recipe.BreaksRules);
        Assert.Equal(0, recipe.Dislikes);
        Assert.False(recipe.FitsWithVariation);
        // The marks are gone, the list is still the API's: the offline copies go on.
        Assert.False(_list.HasMarks);
        Assert.True(_list.IsFresh);
        Assert.Null(_search.Results);
        Assert.Null(_find.All);
        Assert.Null(_find.Results);
        Assert.False(_food.Loaded);
        Assert.Equal(version + 1, _choice.Version);
    }

    [Fact]
    public void Forget_AfterAPick_KeepsNone()
    {
        _choice.Set(EatingPick.Of([4, 2]));

        _choice.Forget();

        Assert.Null(_choice.Pick);
        Assert.Null(NewChoice().Pick);
        Assert.Equal("", _storage.Get(Key));
    }

    [Fact]
    public async Task SendAsync_APickTheServerDoesNotKnow_IsFittedAndSentOnceMore()
    {
        _choice.Set(EatingPick.Group(3), "Home");
        var calls = CallsWithGroups(HttpStatusCode.OK, []);
        var sent = new List<EatingPick?>();

        var result = await calls.SendAsync(pick =>
        {
            sent.Add(pick);
            return Task.FromResult(new ApiResult<bool>(pick is null ? ApiOutcome.Ok : ApiOutcome.NotFound, pick is null, []));
        });

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Equal([EatingPick.Group(3), null], sent);
        Assert.Null(_choice.Pick);
    }

    [Fact]
    public void Fit_RulesLoadedForTheOldPick_AreMarkedOld()
    {
        _choice.Set(EatingPick.Group(3), "Home");
        _food.Set(CheckedFoodRules.None);
        Assert.True(_food.Loaded);

        _choice.Fit(null);

        Assert.False(_food.Loaded);
    }

    [Fact]
    public async Task SendAsync_WhenTheGroupsCannotBeRead_KeepsThePick()
    {
        _choice.Set(EatingPick.Group(3), "Home");
        var calls = CallsWithGroups(HttpStatusCode.ServiceUnavailable, []);
        var sent = 0;

        var result = await calls.SendAsync(_ =>
        {
            sent++;
            return Task.FromResult(new ApiResult<bool>(ApiOutcome.NotFound, false, []));
        });

        Assert.Equal(ApiOutcome.NotFound, result.Outcome);
        Assert.Equal(1, sent);
        Assert.Equal(EatingPick.Group(3), _choice.Pick);
    }

    private EatingCalls CallsWithGroups(HttpStatusCode status, GroupSummary[] groups)
    {
        var http = FakeFetch.Client(new Groups(status, groups));
        return new EatingCalls(_choice, new GroupApi(http, NullLogger<GroupApi>.Instance, RecipeKit.Status(), RecipeKit.Kept()));
    }

    private sealed class Groups(HttpStatusCode status, GroupSummary[] groups) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = JsonContent.Create(groups, RSipeJsonContext.Default.GroupSummaryArray) });
    }
}
