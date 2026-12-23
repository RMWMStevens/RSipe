using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// Ratings of recipes: PUT and DELETE /api/v1/recipes/{id}/rating, and the ratings in the recipe read and the list.
// Dirk wrote the recipe. Mia and Robin are in the group "Home", Cleo is invited to it, and Dirk is in no group.
public sealed class RecipeRatingApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private HttpClient _cleo = null!;
    private HttpClient _dirk = null!;
    private int _miaId;
    private int _robinId;
    private int _cleoId;
    private int _dirkId;
    private int _home;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _dirk = _app.ClientWithSession(await _app.SignInAsync(Dirk));
        _recipe = await _app.AddPlainRecipeAsync(_dirkId, "Dirk soup");

        _home = (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await GroupKit.JoinAsync(_mia, _robin, _home, _robinId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _home, _cleoId, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> PutAsync(HttpClient client, RecipeRatingSave save, int? recipe = null) =>
        client.PutAsJsonAsync(RecipePaths.Rating(recipe ?? _recipe), save, RSipeJsonContext.Default.RecipeRatingSave, Token);

    private async Task<RecipeRatingsView> SaveAsync(HttpClient client, int wouldMakeAgain, int? taste = null, int? recipe = null)
    {
        var response = await PutAsync(client, new RecipeRatingSave(wouldMakeAgain, taste), recipe);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeRatingsView, Token))!;
    }

    private async Task<RecipeDetails> ReadAsync(HttpClient client, int? recipe = null) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(recipe ?? _recipe), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private async Task<RecipeRatingsView?> RatingsAsync(HttpClient client) => (await ReadAsync(client)).Ratings;

    private Task<List<(int UserId, int WouldMakeAgain, int? ContributedVariationId, string? AuthorVariationName)>> StoredAsync() =>
        _app.WithDatabaseAsync(database => database.RecipeRatings
            .OrderBy(rating => rating.Id)
            .Select(rating => new ValueTuple<int, int, int?, string?>(rating.UserId, rating.WouldMakeAgain, rating.ContributedVariationId, rating.AuthorVariationName))
            .ToListAsync(Token));

    [Fact]
    public async Task Save_WithoutWouldMakeAgain_IsRefusedAtTheRow()
    {
        var response = await PutAsync(_mia, new RecipeRatingSave(null, 4));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(response))[RecipeRatingRules.WouldMakeAgainField]);
        Assert.Empty(await StoredAsync());
    }

    [Theory]
    [InlineData(0, null, null, null, "wouldMakeAgain")]
    [InlineData(6, null, null, null, "wouldMakeAgain")]
    [InlineData(4, 0, null, null, "taste")]
    [InlineData(4, 6, null, null, "taste")]
    [InlineData(4, null, 6, null, "timeRight")]
    [InlineData(4, null, null, 0, "ease")]
    public async Task Save_StarsOutsideOneToFive_AreRefusedAtTheRow(int wouldMakeAgain, int? taste, int? timeRight, int? ease, string field)
    {
        var response = await PutAsync(_mia, new RecipeRatingSave(wouldMakeAgain, taste, timeRight, ease));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["OutOfRange"], (await RecipeApiKit.ErrorsAsync(response))[field]);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_TheOtherRows_MayStayEmpty()
    {
        var saved = await SaveAsync(_mia, 4);

        Assert.Equal((4, null, null, null), (saved.Stars[0].WouldMakeAgain, saved.Stars[0].Taste, saved.Stars[0].TimeRight, saved.Stars[0].Ease));
        Assert.Null(saved.TasteAverage);
    }

    [Fact]
    public async Task Save_EachRow_KeepsItsOwnStarsAndAverage()
    {
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_robin, new RecipeRatingSave(4, 3, 2, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, new RecipeRatingSave(5, 4, 3, 2))).StatusCode);

        var mine = (await RatingsAsync(_mia))!;

        var own = mine.Stars[0];
        Assert.Equal((5, 4, 3, 2), (own.WouldMakeAgain, own.Taste, own.TimeRight, own.Ease));
        Assert.Equal((4.5, 3.5, 2.5, 1.5), (mine.WouldMakeAgainAverage, mine.TasteAverage, mine.TimeRightAverage, mine.EaseAverage));
    }

    [Fact]
    public async Task ARating_DoesNotShowOnTheSharePage()
    {
        await SaveAsync(_mia, 5);
        await SaveAsync(_robin, 3);

        var response = await _dirk.PostAsJsonAsync(SharePaths.Share(_recipe), new ShareLinkRequest(true), RSipeJsonContext.Default.ShareLinkRequest, Token);
        var link = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ShareLinkInfo, Token))!;
        using var nobody = _app.NewClient();
        var page = await nobody.GetStringAsync(new Uri(link.Url).PathAndQuery, Token);

        Assert.Contains("Dirk soup", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin", page, StringComparison.Ordinal);
        Assert.DoesNotContain("rating", page, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheLog_HoldsNoTextOfARefusedRating()
    {
        await PutAsync(_mia, new RecipeRatingSave(4, AuthorVariationName: "sambal@example.com"));
        await _mia.PutAsync(RecipePaths.Rating(_recipe), new StringContent("{\"authorVariationName\":\"sambal", System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.NotEmpty(_app.Logs.Lines);
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("sambal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ASecondSave_ReplacesTheRating()
    {
        await SaveAsync(_mia, 2);
        await SaveAsync(_mia, 5, 4);

        var stored = Assert.Single(await StoredAsync());
        Assert.Equal((_miaId, 5), (stored.UserId, stored.WouldMakeAgain));
    }

    [Fact]
    public async Task SavesAtTheSameTime_LeaveOneRating()
    {
        var saves = await Task.WhenAll(Enumerable.Range(1, 6).Select(number => PutAsync(_mia, new RecipeRatingSave(number % 5 + 1))));

        Assert.All(saves, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task TheAverageAndCount_TakeEveryMember_TheStarsOnlyTheReaderAndTheAcceptedGroupmates()
    {
        await SaveAsync(_mia, 5, 4);
        await SaveAsync(_robin, 3, 2);
        await SaveAsync(_cleo, 1); // Invited, not accepted: counts in the average, not in the stars.
        await SaveAsync(_dirk, 4); // The author, in no group: the same.

        var mine = await RatingsAsync(_mia);
        Assert.NotNull(mine);
        Assert.Equal(3.3, mine.WouldMakeAgainAverage); // (5 + 3 + 1 + 4) / 4, with one decimal.
        Assert.Equal(4, mine.Count);
        Assert.Equal(3.0, mine.TasteAverage); // Only Mia and Robin filled the row: (4 + 2) / 2.
        Assert.Equal([null, "Robin"], mine.Stars.Select(star => star.By));
        Assert.Equal([5, 3], mine.Stars.Select(star => star.WouldMakeAgain));

        // A member in none of the reader's groups sees only their own stars.
        var dirk = await RatingsAsync(_dirk);
        Assert.Equal(4, dirk!.Count);
        Assert.Equal([null], dirk.Stars.Select(star => star.By));
    }

    [Fact]
    public async Task AGroupmateWhoLeavesTheGroup_IsHiddenAtTheNextRead_TheAverageStays()
    {
        await SaveAsync(_robin, 3);
        Assert.Equal(["Robin"], (await RatingsAsync(_mia))!.Stars.Select(star => star.By));

        Assert.Equal(HttpStatusCode.NoContent, (await _robin.DeleteAsync(GroupPaths.Member(_home, _robinId), Token)).StatusCode);

        var mine = await RatingsAsync(_mia);
        Assert.Empty(mine!.Stars);
        Assert.Equal(1, mine.Count);
    }

    [Fact]
    public async Task Save_OwnPublishedRecipe_CountsLikeAnyOther()
    {
        var own = await _app.AddPlainRecipeAsync(_miaId, "Mia soup");

        var saved = await SaveAsync(_mia, 4, recipe: own);

        Assert.Equal(4.0, saved.WouldMakeAgainAverage);
        Assert.Equal(1, saved.Count);
    }

    [Fact]
    public async Task Save_KeepsThePickedContributedVariationById_AndTheAuthorsByName()
    {
        var milk = await _app.IngredientIdAsync("melk");
        var rice = await _app.IngredientIdAsync("rijst");
        var recipe = await _app.AddRecipeUsingAsync(_dirkId, "Dirk stew", milk, ["Stir the milk."]);
        await _app.AddVariationUsingAsync(recipe, rice, "Stir the rice.");
        var contribution = await _app.AddContributionAsync(recipe, _miaId, milk, rice, "Stir the milk.", "Stir the rice.");

        var response = await PutAsync(_robin, new RecipeRatingSave(4, ContributedVariationId: contribution), recipe);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var byName = await PutAsync(_mia, new RecipeRatingSave(5, AuthorVariationName: "Extra"), recipe);
        Assert.Equal(HttpStatusCode.OK, byName.StatusCode);

        var stored = await StoredAsync();
        Assert.Equal((_robinId, contribution, null), (stored[0].UserId, stored[0].ContributedVariationId, stored[0].AuthorVariationName));
        Assert.Equal((_miaId, null, "Extra"), (stored[1].UserId, stored[1].ContributedVariationId, stored[1].AuthorVariationName));
    }

    [Theory]
    [InlineData(999, null, "contributedVariationId")]
    [InlineData(null, "No such variation", "authorVariationName")]
    public async Task Save_AnUnknownVariation_IsRefused(int? contributed, string? authorName, string field)
    {
        var response = await PutAsync(_mia, new RecipeRatingSave(4, ContributedVariationId: contributed, AuthorVariationName: authorName));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["UnknownValue"], (await RecipeApiKit.ErrorsAsync(response))[field]);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_WithBothVariations_IsRefused()
    {
        var response = await PutAsync(_mia, new RecipeRatingSave(4, ContributedVariationId: 1, AuthorVariationName: "Extra"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task ADeletedContributedVariation_LeavesTheRating()
    {
        var milk = await _app.IngredientIdAsync("melk");
        var rice = await _app.IngredientIdAsync("rijst");
        var recipe = await _app.AddRecipeUsingAsync(_dirkId, "Dirk stew", milk, ["Stir the milk."]);
        var contribution = await _app.AddContributionAsync(recipe, _miaId, milk, rice, "Stir the milk.", "Stir the rice.");
        await PutAsync(_robin, new RecipeRatingSave(4, ContributedVariationId: contribution), recipe);

        // The creator removes their contributed variation.
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(RecipePaths.Variation(recipe, contribution), Token)).StatusCode);

        var stored = Assert.Single(await StoredAsync());
        Assert.Equal(contribution, stored.ContributedVariationId);
    }

    [Fact]
    public async Task Delete_RemovesOnlyTheCallersRating_AndAnswersTheOthers()
    {
        await SaveAsync(_mia, 5);
        await SaveAsync(_robin, 3);

        var response = await _mia.DeleteAsync(RecipePaths.Rating(_recipe), Token);
        var again = await _mia.DeleteAsync(RecipePaths.Rating(_recipe), Token);

        var left = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeRatingsView, Token))!;
        Assert.Equal("Robin", Assert.Single(left.Stars).By);
        Assert.Equal(3.0, left.WouldMakeAgainAverage);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Delete_TheLastRating_AnswersNoContent()
    {
        await SaveAsync(_mia, 5);

        var response = await _mia.DeleteAsync(RecipePaths.Rating(_recipe), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await StoredAsync());
        Assert.Null(await RatingsAsync(_mia));
    }

    [Fact]
    public async Task ADraft_AndARecipeThatIsNotThere_TakeNoRating_AndSendNoRatings()
    {
        var draft = await _app.AddPlainRecipeAsync(_miaId, "Mia draft", published: false);

        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_mia, new RecipeRatingSave(4), recipe: draft)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_mia, new RecipeRatingSave(4), recipe: draft + 100)).StatusCode);
        Assert.Null((await ReadAsync(_mia, draft)).Ratings);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Calls_NeedASignedInMember()
    {
        using var nobody = _app.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await PutAsync(nobody, new RecipeRatingSave(4))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync(RecipePaths.Rating(_recipe), Token)).StatusCode);
    }

    [Fact]
    public async Task ARating_ChangesNeitherTheVersionNorTheContentStamp()
    {
        var before = await ReadAsync(_dirk);

        await SaveAsync(_mia, 4);

        var after = await ReadAsync(_dirk);
        Assert.Equal((before.Version, before.ContentStamp), (after.Version, after.ContentStamp));
    }

    [Fact]
    public async Task TheList_SendsTheAverageAndTheCount()
    {
        var unrated = await _app.AddPlainRecipeAsync(_dirkId, "Dirk salad");
        await SaveAsync(_mia, 5);
        await SaveAsync(_robin, 3);

        var list = await RecipeApiKit.ListAsync(_mia);
        var rated = Assert.Single(list, recipe => recipe.Id == _recipe);
        Assert.Equal(4.0, rated.RatingAverage);
        Assert.Equal(2, rated.RatingCount);
        var plain = Assert.Single(list, recipe => recipe.Id == unrated);
        Assert.Equal((null, 0), (plain.RatingAverage, plain.RatingCount));
    }

    // The list reads a count and a sum kept on the recipe, so every way a rating goes has to count them again.
    [Fact]
    public async Task TheList_Follows_AChangedRating_ARemovedOne_AndAMemberWhoLeaves()
    {
        await SaveAsync(_mia, 5);
        await SaveAsync(_robin, 3);

        await SaveAsync(_mia, 4);
        Assert.Equal((3.5, 2), await ListedRatingAsync());

        Assert.Equal(HttpStatusCode.OK, (await _mia.DeleteAsync(RecipePaths.Rating(_recipe), Token)).StatusCode);
        Assert.Equal((3.0, 1), await ListedRatingAsync());

        await SaveAsync(_mia, 5);
        Assert.Equal(HttpStatusCode.NoContent, (await _robin.DeleteAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal((5.0, 1), await ListedRatingAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(RecipePaths.Rating(_recipe), Token)).StatusCode);
        Assert.Equal((null, 0), await ListedRatingAsync());
    }

    private async Task<(double?, int)> ListedRatingAsync()
    {
        var listed = Assert.Single(await RecipeApiKit.ListAsync(_dirk), recipe => recipe.Id == _recipe);
        return (listed.RatingAverage, listed.RatingCount);
    }

    // The list holds every recipe: two empty fields on each unrated one made the answer 70 KiB larger at 1,900 recipes.
    [Fact]
    public async Task TheList_SendsNoRatingFields_ForARecipeWithoutRatings()
    {
        var list = await _mia.GetStringAsync(new Uri(RecipePaths.Recipes, UriKind.Relative), Token);

        Assert.Contains("Dirk soup", list, StringComparison.Ordinal);
        Assert.DoesNotContain("\"rating", list, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Leaving_DeletesTheMembersRatings_AndDeletingTheRecipeDeletesAllOfThem()
    {
        await SaveAsync(_mia, 5);
        await SaveAsync(_robin, 3);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal([_robinId], (await StoredAsync()).Select(row => row.UserId));

        Assert.Equal(HttpStatusCode.NoContent, (await _dirk.DeleteAsync(RecipePaths.Recipe(_recipe), Token)).StatusCode);
        Assert.Empty(await StoredAsync());
    }
}
