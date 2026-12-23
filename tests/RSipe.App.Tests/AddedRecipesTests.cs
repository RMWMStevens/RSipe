using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>"Add to my recipes" on the device: what a call that goes through changes in the list and the offline copy, and what a failed call leaves alone.</summary>
public sealed class AddedRecipesTests
{
    private readonly FakeRecipeCopies _backend = new();
    private readonly Answer _answer = new();
    private readonly RecipeListStore _list = new(new FakeStorage());
    private readonly RecipeCopyStore _store;
    private readonly AddedRecipes _adds;

    public AddedRecipesTests()
    {
        _store = new RecipeCopyStore(_backend, NullLogger<RecipeCopyStore>.Instance);
        var memory = new RecipeMemory();
        var http = new HttpClient(_answer) { BaseAddress = new Uri("http://localhost") };
        var api = new RecipeApi(http, NullLogger<RecipeApi>.Instance, memory, RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept());
        var copies = new RecipeCopies(api, _store, _list, new FakeStatus(), memory, RecipeKit.Account(_store, _list, memory), RecipeKit.Device());
        _adds = new AddedRecipes(api, _list, copies);
        _list.Update([new RecipeSummary(1, "Own soup", RecipeTypes.Dinner, null, "Me", false, true)]);
    }

    private sealed class FakeStatus() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public override bool IsUnreachable => false;
    }

    private sealed class Answer : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.NoContent;

        public List<string> Calls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            return Task.FromResult(new HttpResponseMessage(Status));
        }
    }

    // A recipe of another member, as the API sent it.
    private static RecipeDetails OfCleo(bool added = false) =>
        RecipeKit.Details(7, name: "Cleo soup") with { IsMine = false, AuthorName = "Cleo", IsAdded = added };

    private Task KeepCopyAsync(RecipeDetails recipe) => _store.PutAsync(recipe, _store.Epoch);

    [Fact]
    public void Summary_WithRatings_KeepsTheAverageAndCount()
    {
        var source = OfCleo() with { Ratings = new RecipeRatingsView(4.0, 2, 3.5, null, null, []) };

        var summary = AddedRecipes.Summary(source, "Cleo soup", DateTime.UtcNow, pinnedAt: null);

        Assert.Equal(4.0, summary.RatingAverage);
        Assert.Equal(2, summary.RatingCount);
    }

    [Fact]
    public void Summary_WithoutRatings_HasNoNumber()
    {
        var summary = AddedRecipes.Summary(OfCleo(), "Cleo soup", DateTime.UtcNow, pinnedAt: null);

        Assert.Equal((null, 0), (summary.RatingAverage, summary.RatingCount));
    }

    [Fact]
    public async Task SetAsync_AddOk_PutsTheRecipeOnTheList_AndSetsItsCopy()
    {
        await KeepCopyAsync(OfCleo());

        var result = await _adds.SetAsync(OfCleo(), "Cleo soup", add: true);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Contains("PUT /api/v1/recipes/7/add", _answer.Calls);
        var listed = Assert.Single(_list.Recipes!, recipe => recipe.Id == 7);
        Assert.Equal("Cleo", listed.AuthorName);
        Assert.False(listed.IsMine);
        Assert.False(listed.IsPinned);
        Assert.True((await _store.GetAsync(7))!.IsAdded);
    }

    [Fact]
    public async Task SetAsync_AddOk_KeepsTheContentStampOfTheRecipeOnTheList()
    {
        await _adds.SetAsync(OfCleo() with { ContentStamp = 4 }, "Cleo soup", add: true);

        Assert.Equal(4, Assert.Single(_list.Recipes!, recipe => recipe.Id == 7).ContentStamp);
    }

    [Fact]
    public async Task SetAsync_AddWithTranslatedName_KeepsTheOriginalNameWithTheTranslationBeside()
    {
        await _adds.SetAsync(OfCleo() with { Language = "nl" }, "Cleo soup in English", add: true);

        var listed = Assert.Single(_list.Recipes!, recipe => recipe.Id == 7);
        Assert.Equal("Cleo soup", listed.Name);
        Assert.Equal("Cleo soup in English", listed.TranslatedName);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ApiOutcome.Failed)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ApiOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ApiOutcome.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized, ApiOutcome.SignedOut)]
    public async Task SetAsync_AddNotOk_ChangesNothingOnTheDevice(HttpStatusCode status, ApiOutcome outcome)
    {
        await KeepCopyAsync(OfCleo());
        _answer.Status = status;

        var result = await _adds.SetAsync(OfCleo(), "Cleo soup", add: true);

        Assert.Equal(outcome, result.Outcome);
        Assert.DoesNotContain(_list.Recipes!, recipe => recipe.Id == 7);
        Assert.False((await _store.GetAsync(7))!.IsAdded);
    }

    [Fact]
    public async Task SetAsync_RemoveOk_LeavesTheListToTheNextFreshList()
    {
        await _adds.SetAsync(OfCleo(), "Cleo soup", add: true);

        var result = await _adds.SetAsync(OfCleo(added: true), "Cleo soup", add: false);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.Contains("DELETE /api/v1/recipes/7/add", _answer.Calls);
        Assert.Contains(_list.Recipes!, recipe => recipe.Id == 7);
    }

    [Fact]
    public async Task SetAsync_RemoveOk_SetsTheCopyBackToNotAdded()
    {
        await KeepCopyAsync(OfCleo(added: true));

        await _adds.SetAsync(OfCleo(added: true), "Cleo soup", add: false);

        Assert.False((await _store.GetAsync(7))!.IsAdded);
    }

    [Fact]
    public async Task SetAsync_RemoveFailed_LeavesTheCopyAdded()
    {
        await KeepCopyAsync(OfCleo(added: true));
        _answer.Status = HttpStatusCode.InternalServerError;

        var result = await _adds.SetAsync(OfCleo(added: true), "Cleo soup", add: false);

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.True((await _store.GetAsync(7))!.IsAdded);
    }
}
