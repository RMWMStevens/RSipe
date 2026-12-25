using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Leaving keeps the user row, so the database's cascade from it never fires: every table goes by hand.
public sealed class LeaveTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;
    private HttpClient _mia = null!;
    private int _miaId;
    private int _basId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task LeaveAsync(bool byAdmin)
    {
        var response = byAdmin
            ? await _admin.DeleteAsync(AccountPaths.Member(_miaId), Token)
            : await _mia.DeleteAsync(AccountPaths.Me, Token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Leave_DeletesTheNotesAboutReplacedIngredients_KeepsTheOthers(bool byAdmin)
    {
        var typo = await _app.AddIngredientAsync(null, "lovaje", pluralEn: "lovajes");
        var lovage = await _app.AddIngredientAsync("lavas", "lovage", pluralEn: "lovages", verified: true);
        var rice = await _app.IngredientIdAsync("rijst");
        await _app.AddRecipeUsingAsync(_miaId, "Stew", typo, ["Chop the lovaje."]);
        var soup = await _app.AddRecipeUsingAsync(_basId, "Soup", typo, ["Chop the lovaje."]);
        await _app.AddContributionAsync(soup, _miaId, rice, typo, "Chop the lovaje.", "Squash the lovaje.");
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.RemoveAsync(typo, lovage)).StatusCode);
        var before = await NoteOwnersAsync();
        Assert.Equal([_miaId, _miaId, _basId], before);

        await LeaveAsync(byAdmin);

        Assert.Equal([_basId], await NoteOwnersAsync());
    }

    private Task<int[]> NoteOwnersAsync() =>
        _app.WithDatabaseAsync(database => database.IngredientReplacements.Select(note => note.UserId).Order().ToArrayAsync(Token));

    [Fact]
    public async Task Leave_OfTheOriginalsAuthor_KeepsTheBasedOnLineWithoutTheName()
    {
        var original = await ShareKit.CreatePublishedAsync(_mia);
        var bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        var copy = await RecipeApiKit.CreateAsync(bas, ShareKit.Satay("My satay") with { BasedOn = original.Id });
        Assert.Equal("Mia", copy.BasedOn!.AuthorName);

        await LeaveAsync(byAdmin: false);

        var after = await bas.GetFromJsonAsync(RecipePaths.Recipe(copy.Id), RSipeJsonContext.Default.RecipeDetails, Token);
        Assert.Equal((original.Id, original.Name, (string?)null), (after!.BasedOn!.RecipeId!.Value, after.BasedOn.Name, after.BasedOn.AuthorName));
    }

    // A new table with a cascading key to the user fails here until this test seeds it and RemoveAsync deletes its rows.
    [Fact]
    public async Task Leave_EmptiesEveryTableThatWouldCascadeFromTheUser()
    {
        var milk = await _app.IngredientIdAsync("melk");
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk, [milk], []);
        var recipe = await _app.AddRecipeUsingAsync(_basId, "Soup", milk, ["Stir."]);
        await _app.WithDatabaseAsync(async database =>
        {
            var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
            var group = new Group { Name = "Home" };
            database.Add(group);
            await database.SaveChangesAsync(Token);
            database.AddRange(
                new RecipeView { RecipeId = recipe, UserId = _miaId, Day = new DateOnly(2026, 12, 3), LastOpenedAt = now },
                new RecipePin { RecipeId = recipe, UserId = _miaId, PinnedAt = now },
                new RecipeAdd { RecipeId = recipe, UserId = _miaId, AddedAt = now },
                new RecipeNote { RecipeId = recipe, UserId = _miaId, Text = "Less salt.", UpdatedAt = now },
                new RecipeRating { RecipeId = recipe, UserId = _miaId, WouldMakeAgain = 4, UpdatedAt = now },
                new CookedMeal { RecipeId = recipe, UserId = _miaId, Day = new DateOnly(2026, 12, 3) },
                new ImportJob { UserId = _miaId, PhotoCount = 1, CreatedAt = now },
                new GroupMember { GroupId = group.Id, UserId = _miaId, AddedAt = now, AcceptedAt = now },
                // A second member, so the group and its entry outlive Mia.
                new GroupMember { GroupId = group.Id, UserId = _basId, AddedAt = now, AcceptedAt = now },
                new PlannedMeal { OwnerId = _miaId, RecipeId = recipe, Day = new DateOnly(2026, 12, 3), Days = 1, People = 1, Servings = 1, CreatedAt = now },
                new AtHomeRow { OwnerId = _miaId, IngredientId = milk, Count = 2, PackAmount = 250, PackUnit = Unit.Gram, InFreezer = true, CreatedAt = now },
                new IngredientReplacement { RecipeId = recipe, UserId = _miaId, Was = "lovaje", Now = "lovage", CreatedAt = now },
                new DayEntryRow { OwnerId = _miaId, Day = new DateOnly(2026, 12, 3), Text = "Takeaway", CreatedAt = now },
                // A group's entry from her own list stays, without the list.
                new DayEntryRow { GroupId = group.Id, Day = new DateOnly(2026, 12, 3), Text = "Frozen pizza", Count = 1, ListOwnerId = _miaId, CreatedAt = now });
            await database.SaveChangesAsync(Token);
            return 0;
        });
        var seeded = await RowsOfMiaAsync();
        Assert.All(seeded, table => Assert.True(table.Rows > 0, $"{table.Name}: seed a row of the member here."));

        await LeaveAsync(byAdmin: false);

        Assert.All(await RowsOfMiaAsync(), table => Assert.True(table.Rows == 0, $"{table.Name}: RemoveAsync keeps the member's rows."));
        var kept = await _app.WithDatabaseAsync(database => database.DayEntries.Select(row => new { row.Text, row.ListOwnerId }).SingleAsync(Token));
        Assert.Equal(("Frozen pizza", (int?)null), (kept.Text, kept.ListOwnerId));
    }

    // Per table with a cascading key to User, as the EF model has it: how many rows point at Mia.
    private Task<List<(string Name, int Rows)>> RowsOfMiaAsync() =>
        _app.WithDatabaseAsync(async database =>
        {
            var keys = database.Model.GetEntityTypes()
                .SelectMany(type => type.GetForeignKeys())
                .Where(key => key.PrincipalEntityType.ClrType == typeof(User) && key.DeleteBehavior == DeleteBehavior.Cascade)
                .ToArray();
            Assert.NotEmpty(keys);
            var tables = new List<(string, int)>();
            foreach (var key in keys)
            {
                var table = key.DeclaringEntityType.GetTableName()!;
                var sql = $"SELECT COUNT(*) AS \"Value\" FROM \"{table}\" WHERE \"{key.Properties.Single().GetColumnName()}\" = {{0}}";
                tables.Add((table, await database.Database.SqlQueryRaw<int>(sql, _miaId).SingleAsync(Token)));
            }

            return tables;
        });
}
