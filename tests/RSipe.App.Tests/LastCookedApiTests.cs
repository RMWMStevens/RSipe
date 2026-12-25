using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The "Last cooked" filter: ?cooked= on the recipe list. Dirk wrote the recipes and is in no group. Mia and Robin are in
// the group "Home", Cleo is invited to it. The test clock stands at 8 December 2026; the cooked rows go in through the
// app's own call, and a test moves the clock to age them.
public sealed class LastCookedApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";
    private const string NotInFourWeeks = "?cooked=1";
    private const string Never = "?cooked=2";

    private static readonly DateOnly Today = WeekKit.Today;

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private HttpClient _cleo = null!;
    private int _robinId;
    private int _miaId;
    private int _cleoId;
    private int _soup;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        var dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _soup = await _app.AddPlainRecipeAsync(dirkId, "Soup");
        await _app.AddPlainRecipeAsync(dirkId, "Stew");

        var home = (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await GroupKit.JoinAsync(_mia, _robin, home, _robinId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, home, _cleoId, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task NotInFourWeeks_LeavesOutWhatWasHadUpTo28DaysAgo()
    {
        await CookAsync(_mia, _miaId);

        Assert.Equal(["Stew"], await NamesAsync(NotInFourWeeks));

        _app.Clock.Advance(TimeSpan.FromDays(28));
        Assert.Equal(["Stew"], await NamesAsync(NotInFourWeeks));

        _app.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(["Soup", "Stew"], await NamesAsync(NotInFourWeeks));
        Assert.Equal(["Stew"], await NamesAsync(Never));
    }

    [Fact]
    public async Task Never_CountsNoRowOlderThan12Months()
    {
        await CookAsync(_mia, _miaId);

        Assert.Equal(["Stew"], await NamesAsync(Never));

        _app.Clock.Advance(TimeSpan.FromDays(365));
        // The session is over by now: the second code mail to Mia signs in again.
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia, 2));
        Assert.Equal(["Stew"], await NamesAsync(Never));

        _app.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(["Soup", "Stew"], await NamesAsync(Never));
    }

    [Theory]
    [InlineData(NotInFourWeeks)]
    [InlineData(Never)]
    public async Task AMealOfSomeoneEating_Counts_AndOfAnInvitedPerson_DoesNot(string query)
    {
        await CookAsync(_cleo, _cleoId);

        Assert.Equal(["Soup", "Stew"], await NamesAsync(query));

        await CookAsync(_robin, _robinId);

        Assert.Equal(["Stew"], await NamesAsync(query));
        // With only Mia eating, Robin's meal counts for nothing.
        Assert.Equal(["Soup", "Stew"], await NamesAsync(query + "&eating=me"));
    }

    [Theory]
    [InlineData(NotInFourWeeks)]
    [InlineData(Never)]
    public async Task APersonWithTheSwitchOff_CountsForNothing(string query)
    {
        await CookAsync(_robin, _robinId);
        Assert.Equal(["Stew"], await NamesAsync(query));

        var off = await _robin.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], null, false));

        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.Equal(["Soup", "Stew"], await NamesAsync(query));
    }

    [Theory]
    [InlineData("?cooked=0")]
    [InlineData("?cooked=3")]
    [InlineData("?cooked=never")]
    public async Task BadParameter_Returns400(string query)
    {
        var response = await _mia.GetAsync(new Uri(RecipePaths.Recipes + query, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // The soup, marked by the person for themselves on the day of the test clock.
    private async Task CookAsync(HttpClient client, int person)
    {
        var response = await client.PutAsJsonAsync(RecipePaths.Cooked(_soup), new CookedSave(Today, [person]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<string[]> NamesAsync(string query)
    {
        var recipes = (await _mia.GetFromJsonAsync(RecipePaths.Recipes + query, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;
        return recipes.Select(recipe => recipe.Name).Order(StringComparer.Ordinal).ToArray();
    }
}
