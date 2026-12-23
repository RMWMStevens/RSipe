using RSipe.App.Tests.Support;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>When a save keeps the recipe as it was, and how many versions stay (docs/features/recipe-history.md).</summary>
public sealed class RecipeHistoryKeepTests : RecipeHistoryApiBase
{
    [Theory]
    [InlineData(3 * 60 - 1, 0)]
    [InlineData(3 * 60, 1)]
    public async Task Save_KeepsTheRecipeAsItWas_WhenTheLastChangeIsThreeHoursOld(int minutes, int kept)
    {
        var start = _app.Clock.GetUtcNow().UtcDateTime;
        var recipe = await CreateAsync(_mia, Satay());
        _app.Clock.Advance(TimeSpan.FromMinutes(minutes));

        await SaveAsync(recipe.Id, Satay() with { Name = "Satay" });

        var history = await HistoryAsync(recipe.Id);
        Assert.Equal(kept, history.Length);
        Assert.All(history, revision => Assert.Equal((start, DateTimeKind.Utc), (revision.SavedAt, revision.SavedAt.Kind)));
    }

    // Each change moves the three hours, so a long round of editing is one version.
    [Fact]
    public async Task Save_AfterSavesLessThanThreeHoursApart_KeepsNothing()
    {
        var recipe = await CreateAsync(_mia, Satay());
        for (var hour = 1; hour <= 5; hour++)
        {
            _app.Clock.Advance(TimeSpan.FromHours(2));
            await SaveAsync(recipe.Id, Satay() with { Name = $"Satay {hour}" });
        }

        Assert.Empty(await HistoryAsync(recipe.Id));
    }

    [Fact]
    public async Task SaveWithoutChange_AndPublish_KeepNothing_AndDoNotRestartTheThreeHours()
    {
        var start = _app.Clock.GetUtcNow().UtcDateTime;
        var recipe = await CreateAsync(_mia, Satay());
        NextRound();
        await SaveAsync(recipe.Id, Satay());
        NextRound();
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, recipe.Id)).StatusCode);
        Assert.Empty(await HistoryAsync(recipe.Id));

        await SaveAsync(recipe.Id, Satay() with { Name = "Satay" });

        Assert.Equal(start, Assert.Single(await HistoryAsync(recipe.Id)).SavedAt);
    }

    [Fact]
    public async Task RefusedAndStaleSaves_KeepNothing()
    {
        var recipe = await CreateAsync(_mia, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, recipe.Id)).StatusCode);
        NextRound();

        var refused = await PutAsync(_mia, recipe.Id, Satay(version: 2) with { Steps = [] });
        var stale = await PutAsync(_mia, recipe.Id, Satay(version: 1) with { Name = "Satay" });

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.Conflict), (refused.StatusCode, stale.StatusCode));
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task TheNewestTwentyStay_AndTheOldestOfThemCanStillBeRestored()
    {
        var recipe = await CreateAsync(_mia, Satay() with { Name = "Satay 0" });
        for (var round = 1; round <= 22; round++)
        {
            NextRound();
            await SaveAsync(recipe.Id, Satay() with { Name = $"Satay {round}" });
        }

        var history = await HistoryAsync(recipe.Id);
        Assert.Equal(20, history.Length);
        Assert.Equal(20, (await RowsAsync()).Count);
        Assert.Equal("Satay 21", (await RevisionAsync(recipe.Id, history[0].Id)).Recipe.Name);
        Assert.Equal("Satay 2", (await RevisionAsync(recipe.Id, history[^1].Id)).Recipe.Name);

        // The restore keeps the recipe as it is, which drops the version being restored: it was read before that.
        var restored = await RestoreAsync(recipe.Id, history[^1].Id);

        Assert.Equal("Satay 2", restored.Name);
        var after = await HistoryAsync(recipe.Id);
        Assert.Equal(20, after.Length);
        Assert.Equal("Satay 22", (await RevisionAsync(recipe.Id, after[0].Id)).Recipe.Name);
        Assert.DoesNotContain(history[^1].Id, after.Select(revision => revision.Id));
    }

    [Fact]
    public async Task DeletingTheRecipe_DeletesItsVersions()
    {
        var recipe = await CreateAsync(_mia, Satay());
        NextRound();
        await SaveAsync(recipe.Id, Satay() with { Name = "Satay" });
        Assert.Single(await RowsAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(_mia, recipe.Id)).StatusCode);

        Assert.Empty(await RowsAsync());
    }

    // The published recipes of a member who leaves stay, without their history.
    [Fact]
    public async Task Leaving_DeletesTheVersionsOfTheMembersRecipes_KeepsTheOthers()
    {
        var hers = await CreateAsync(_mia, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, hers.Id)).StatusCode);
        var his = await CreateAsync(_bas, Satay());
        NextRound();
        await SaveAsync(hers.Id, Satay() with { Name = "Satay" });
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_bas, his.Id, Satay(version: 1) with { Name = "Satay" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(new Uri(Lib.Accounts.AccountPaths.Me, UriKind.Relative), Token)).StatusCode);

        Assert.Equal(his.Id, Assert.Single(await RowsAsync()).RecipeId);
        Assert.Equal("Satay", (await GetAsync(_bas, hers.Id)).Name);
    }
}
