using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Hosting;
using RSipe.App.Photos;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>
/// What one member may add in a day. A test counts all but the last one straight in <see cref="RequestLimits"/>, so
/// it need not make a hundred recipes.
/// </summary>
public sealed class DailyLimitApiTests : ContributedVariationApiBase
{
    private async Task UseUpAsync(string what, string email, int count)
    {
        var id = await IdOfAsync(email);
        var limits = _app.Services.GetRequiredService<RequestLimits>();
        for (var i = 0; i < count; i++)
        {
            Assert.Null(limits.TryCountDay(what, id, count));
        }
    }

    private Task<HttpResponseMessage> CreateRecipeAsync(RecipeSave save) =>
        _ann.PostAsJsonAsync(RecipePaths.Recipes, save, RSipeJsonContext.Default.RecipeSave, Token);

    private static void AssertWaitsADay(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromDays(1), response.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Create_AboveTheDaysRecipes_Returns429_AndAResendStillAnswers()
    {
        await UseUpAsync("recipe", "ann@example.com", DailyLimits.NewRecipes - 1);
        var last = RecipeApiKit.Draft("The last one") with { CreateKey = Guid.NewGuid() };

        Assert.Equal(HttpStatusCode.Created, (await CreateRecipeAsync(last)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CreateRecipeAsync(last)).StatusCode);
        AssertWaitsADay(await CreateRecipeAsync(RecipeApiKit.Draft("One too many")));
    }

    [Fact]
    public async Task AddVariation_AboveTheDaysVariations_Returns429()
    {
        var recipe = await PublishedSatayAsync();
        await UseUpAsync("variation", BoEmail, DailyLimits.NewVariations - 1);
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        AssertWaitsADay(await AddAsync(_bo, recipe.Id, Vegan(recipe.Version, "Second")));
        // A save of one that is there already is not a new one.
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(_bo, recipe.Id, added.Id, Vegan(recipe.Version, "Renamed"))).StatusCode);
    }

    [Fact]
    public async Task Groups_AboveTheDaysGroupsAndInvitations_Return429()
    {
        var boId = await IdOfAsync(BoEmail);
        var cyId = await IdOfAsync("cy@example.com");
        await UseUpAsync("group", "ann@example.com", DailyLimits.NewGroups - 1);
        var created = await _ann.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var group = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;

        AssertWaitsADay(await _ann.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Away"), RSipeJsonContext.Default.GroupRequest, Token));

        await UseUpAsync("invitation", "ann@example.com", DailyLimits.Invitations - 1);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_ann, group.Id, boId, Token)).StatusCode);
        AssertWaitsADay(await GroupKit.InviteAsync(_ann, group.Id, cyId, Token));
        // Bo is invited already, so this asks for nothing new.
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_ann, group.Id, boId, Token)).StatusCode);
    }

    [Fact]
    public async Task PutPhoto_AboveTheDaysUploads_Returns429()
    {
        var recipe = await RecipeApiKit.CreateAsync(_ann, RecipeApiKit.Draft("Soup"));
        await UseUpAsync("photo", "ann@example.com", DailyLimits.Photos - 1);

        await _ann.AddPhotoAsync(recipe.Id);

        AssertWaitsADay(await _ann.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoKit.Body()));
    }

    [Fact]
    public async Task PutPhoto_OnAFullDisk_Returns429AndWarns()
    {
        var recipe = await RecipeApiKit.CreateAsync(_ann, RecipeApiKit.Draft("Soup"));
        _app.FreeBytes = PhotoOrchestrator.MinFreeBytes - 1;

        var response = await _ann.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoKit.Body());

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromHours(1), response.Headers.RetryAfter?.Delta);
        Assert.Contains(_app.Logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("data disk", StringComparison.Ordinal));
        _app.FreeBytes = PhotoOrchestrator.MinFreeBytes;
        await _ann.AddPhotoAsync(recipe.Id);
    }

    private Task<int> IdOfAsync(string email) =>
        _app.WithDatabaseAsync(database => database.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(Token));
}
