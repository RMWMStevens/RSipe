using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RSipe.App.AtHome;
using RSipe.App.Offers;
using RSipe.App.Recipes;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// A cooked save that runs while the "Remember what I ate" switch goes off (R15's proof case). The save holds the
/// database's write lock from its first statement (BEGIN IMMEDIATE), so the switch-off cannot store between its read
/// and its write: it waits, and then deletes what the save stored. A test of the API can't make that moment, so this
/// calls the orchestrator, as GroupInviteRaceTests does.
/// </summary>
public sealed class CookedRaceTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _miaId;
    private int _robinId;
    private int _recipe;
    private HttpClient _robin = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        var home = (await (await mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await GroupKit.JoinAsync(mia, _robin, home, _robinId, Token);
        _recipe = await _app.AddPlainRecipeAsync(_miaId, "Mia soup");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // Robin's switch off, as FoodRulesOrchestrator.SaveAsync does it: the switch and the delete of his rows in one go.
    private void TurnOff(RSipeDbContext database)
    {
        var robin = database.Users.Single(user => user.Id == _robinId);
        robin.RememberWhatIAte = false;
        database.CookedMeals.Where(row => row.UserId == _robinId).ExecuteDelete();
        database.SaveChanges();
    }

    [Fact]
    public async Task Save_WhileTheSwitchGoesOff_LeavesNoRowOfTheMemberBehind()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        // The switch-off plays right before the save stores its rows, as GroupInviteRaceTests plays the other invite.
        var lockedOut = false;
        var switchOff = new BeforeSave(() =>
        {
            try
            {
                using var second = _app.NewContext();
                TurnOff(second);
            }
            catch (SqliteException)
            {
                // The save holds the database's write lock from its first statement: the switch-off cannot store in
                // between and waits for the save, as it would on the server's file database.
                lockedOut = true;
            }
        });
        await using var database = _app.NewContext(switchOff);

        var savings = new OfferSavings(database,
            _app.Services.GetRequiredService<OfferSnapshot>(), _app.Services.GetRequiredService<IOptions<OffersOptions>>());
        var (outcome, _) = await new CookedOrchestrator(database, TimeProvider.System, new AtHomeTakes(TimeProvider.System),
                savings, NullLogger<CookedOrchestrator>.Instance)
            .SaveAsync(_recipe, new CookedSave(day, [_miaId, _robinId]), _miaId, Token);

        Assert.True(lockedOut);
        // The save held the write lock, so the switch-off could not store in between: the save read the switch
        // as on and stored both rows.
        Assert.Equal(RecipeOutcome.Ok, outcome);
        Assert.Equal(2, await _app.WithDatabaseAsync(d => d.CookedMeals.CountAsync(c => c.RecipeId == _recipe, Token)));

        // The switch-off now runs for real through the API, after the save: it deletes what the save stored.
        var response = await _robin.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], RememberWhatIAte: false));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await _app.WithDatabaseAsync(verify => verify.CookedMeals.Where(row => row.UserId == _robinId).ToListAsync(Token)));
    }
}
