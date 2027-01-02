using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// DELETE /api/v1/admin/ingredients/{id}?replaceWith=a&replaceWith=b: one ingredient becomes several, everywhere.
public sealed class IngredientSplitRemoveApiTests : IAsyncLifetime
{
    private const string BoEmail = "bo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;
    private int _boId;
    private int _cyId;

    // "salt and pepper" as one ingredient, and the two checked ones that take its place.
    private int _both;
    private int _salt;
    private int _pepper;
    private int _oil;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _boId = await _app.AddMemberAsync("Bo", BoEmail);
        _cyId = await _app.AddMemberAsync("Cy", "cy@example.com");
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        _both = await _app.AddIngredientAsync(null, "test salt and pepper");
        _salt = await _app.AddIngredientAsync("testzout", "test salt", verified: true);
        _pepper = await _app.AddIngredientAsync("testpeper", "test pepper", verified: true);
        _oil = await _app.AddIngredientAsync("testolie", "test oil", verified: true);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<T> InDatabaseAsync<T>(Func<RSipeDbContext, Task<T>> work) => _app.WithDatabaseAsync(work);

    private async Task RemoveAsync()
    {
        var response = await _admin.RemoveAsync(_both, _salt, _pepper);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private Task<Recipe> LoadAsync(int id) => InDatabaseAsync(database => database.Recipes.AsNoTracking()
        .Include(r => r.Ingredients).Include(r => r.Steps)
        .Include(r => r.Variations).ThenInclude(v => v.Changes)
        .Include(r => r.Variations).ThenInclude(v => v.Steps)
        .Include(r => r.Contributions).ThenInclude(c => c.Changes)
        .Include(r => r.Contributions).ThenInclude(c => c.Steps)
        .AsSplitQuery()
        .SingleAsync(r => r.Id == id, Token));

    // A recipe of the split ingredient (line 0, 400 g) and oil (line 1).
    private async Task<int> AddSoupAsync(Unit unit = Unit.Gram, decimal? amount = 400, string step = "Add the test salt and pepper to the test oil.")
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _both, [step], language: "en");
        await InDatabaseAsync(async database =>
        {
            var line = await database.Set<RecipeIngredient>().SingleAsync(l => l.RecipeId == recipe, Token);
            (line.Amount, line.Unit, line.Note) = (amount, unit, "fine");
            database.Set<RecipeIngredient>().Add(new RecipeIngredient { RecipeId = recipe, Position = 1, IngredientId = _oil, Amount = 2, Unit = Unit.Tablespoon });
            await database.SaveChangesAsync(Token);
            return 0;
        });
        return recipe;
    }

    private static IEnumerable<(int, decimal?, Unit, string?)> Lines(Recipe recipe) =>
        recipe.Ingredients.OrderBy(line => line.Position).Select(line => (line.IngredientId, line.Amount, line.Unit, line.Note));

    [Fact]
    public async Task Remove_ALineWithAnAmount_BecomesOneLineEachWithTheAmountInTheNote()
    {
        var recipe = await AddSoupAsync();

        await RemoveAsync();

        var soup = await LoadAsync(recipe);
        Assert.Equal(
            [(_salt, null, Unit.None, "400 g, fine"), (_pepper, null, Unit.None, "400 g, fine"), (_oil, 2m, Unit.Tablespoon, null)],
            Lines(soup));
        Assert.Equal([0, 1, 2], soup.Ingredients.Select(line => line.Position).Order());
        Assert.Equal("Add the test salt and test pepper to the test oil.", soup.Steps.Single().Text);
        Assert.Equal((4, 6, null), (soup.Version, soup.ContentStamp, soup.TranslatedVersion));
        var (old, note) = await InDatabaseAsync(async database => (
            await database.RemovedIngredients.SingleAsync(row => row.OldId == _both, Token),
            await database.IngredientReplacements.SingleAsync(Token)));
        Assert.Null(old.ReplacedById);
        Assert.Equal(("test salt and pepper", "test salt and test pepper"), (note.Was, note.Now));
    }

    [Theory]
    [InlineData(Unit.Pinch)]
    [InlineData(Unit.None)]
    public async Task Remove_APinchOrNoAmount_GoesToEachLine(Unit unit)
    {
        var recipe = await AddSoupAsync(unit, null);

        await RemoveAsync();

        Assert.Equal(
            [(_salt, null, unit, "fine"), (_pepper, null, unit, "fine")],
            Lines(await LoadAsync(recipe)).Take(2));
    }

    [Fact]
    public async Task Remove_WithVariations_KeepsTheirChangesAtTheirLines()
    {
        var recipe = await AddSoupAsync();
        await InDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = recipe, Name = "Butter", Code = VariationCode.Other, Position = 0 };
            // After the split line: it moves down one.
            variation.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.Replace, FromLine = 1, IngredientId = _salt, Amount = 20, Unit = Unit.Gram });
            var without = new Variation { RecipeId = recipe, Name = "Without", Code = VariationCode.Other, Position = 1 };
            without.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.LeaveOut, FromLine = 0 });
            var other = new Variation { RecipeId = recipe, Name = "Oil", Code = VariationCode.Other, Position = 2 };
            other.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.Replace, FromLine = 0, IngredientId = _oil, Amount = 1, Unit = Unit.Tablespoon });
            database.Set<Variation>().AddRange(variation, without, other);
            var contribution = new Contribution { RecipeId = recipe, CreatorId = _cyId, Name = "Mine", Code = VariationCode.Other };
            contribution.Changes.Add(new ContributionChange
            {
                Position = 0,
                Kind = VariationChangeKind.LeaveOut,
                FromLine = 1,
                WasIngredientId = _oil,
                WasAmount = 2,
                WasUnit = Unit.Tablespoon,
            });
            contribution.Changes.Add(new ContributionChange
            {
                Position = 1,
                Kind = VariationChangeKind.Replace,
                FromLine = 0,
                WasIngredientId = _both,
                WasAmount = 400,
                WasUnit = Unit.Gram,
                IngredientId = _both,
                Amount = 100,
                Unit = Unit.Gram,
            });
            database.Contributions.Add(contribution);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await RemoveAsync();

        var soup = await LoadAsync(recipe);
        (VariationChangeKind, int?, int?)[] ChangesOf(string name) =>
            [.. soup.Variations.Single(v => v.Name == name).Changes.OrderBy(c => c.Position).Select(c => (c.Kind, c.FromLine, c.IngredientId))];
        Assert.Equal([(VariationChangeKind.Replace, 2, _salt)], ChangesOf("Butter"));
        Assert.Equal([(VariationChangeKind.LeaveOut, 0, null), (VariationChangeKind.LeaveOut, 1, (int?)null)], ChangesOf("Without"));
        Assert.Equal([(VariationChangeKind.Replace, 0, _oil), (VariationChangeKind.LeaveOut, 1, null)], ChangesOf("Oil"));
        var changes = soup.Contributions.Single().Changes.OrderBy(c => c.Position).ToList();
        Assert.Equal(
            new (int?, int?, int?, decimal?)[] { (2, _oil, null, 2), (0, _salt, _salt, null), (1, _pepper, _pepper, null) },
            changes.Select(c => (c.FromLine, c.WasIngredientId, c.IngredientId, c.WasAmount)));
        Assert.Equal(["100 g", "100 g"], changes.Skip(1).Select(c => c.Note));
    }

    [Fact]
    public async Task Remove_AVariationThatBringsItInElsewhere_AddsTheOtherParts()
    {
        var recipe = await AddSoupAsync();
        await InDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = recipe, Name = "Extra", Code = VariationCode.Other, Position = 0 };
            variation.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.Add, IngredientId = _both, Unit = Unit.Pinch });
            variation.Changes.Add(new VariationChange { Position = 1, Kind = VariationChangeKind.LeaveOut, FromLine = 1 });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await RemoveAsync();

        var changes = (await LoadAsync(recipe)).Variations.Single().Changes.OrderBy(c => c.Position).ToList();
        Assert.Equal(
            new (VariationChangeKind, int?, int?)[] { (VariationChangeKind.Add, null, _salt), (VariationChangeKind.Add, null, _pepper), (VariationChangeKind.LeaveOut, 2, null) },
            changes.Select(c => (c.Kind, c.FromLine, c.IngredientId)));
        Assert.Equal([0, 1, 2], changes.Select(c => c.Position));
    }

    [Fact]
    public async Task Remove_WithFoodRulesTicksAndAtHomeRows_MovesThemToEachPart()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Meal", _oil, ["Warm the test oil."]);
        var (group, meal) = await InDatabaseAsync(async database =>
        {
            var house = new Group { Name = "Test house" };
            database.Add(house);
            await database.SaveChangesAsync(Token);
            var planned = new PlannedMeal { OwnerId = _boId, RecipeId = recipe, Day = new DateOnly(2026, 12, 10) };
            database.Add(planned);
            await database.SaveChangesAsync(Token);
            database.FoodRules.Add(new FoodRule { UserId = _boId, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _both });
            // Cy has a rule for one part already: only the other is added.
            database.FoodRules.Add(new FoodRule { UserId = _cyId, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _both });
            database.FoodRules.Add(new FoodRule { UserId = _cyId, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _salt });
            database.GroupFoodRules.Add(new GroupFoodRule { GroupId = house.Id, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _both });
            database.PlannedMealFrozen.Add(new PlannedMealFrozen { MealId = planned.Id, IngredientId = _both });
            database.PlannedMealGuestIngredients.Add(new PlannedMealGuestIngredient { MealId = planned.Id, IngredientId = _both });
            database.AtHomeItems.Add(new AtHomeRow { OwnerId = _boId, IngredientId = _both, Count = 2 });
            database.AtHomeItems.Add(new AtHomeRow { OwnerId = _boId, IngredientId = _pepper, Count = 1 });
            await database.SaveChangesAsync(Token);
            return (house.Id, planned.Id);
        });

        await RemoveAsync();

        await InDatabaseAsync(async database =>
        {
            int[] parts = [_salt, _pepper];
            foreach (var member in new[] { _boId, _cyId })
            {
                Assert.Equal(parts, await database.FoodRules.Where(r => r.UserId == member).Select(r => r.IngredientId!.Value).Order().ToListAsync(Token));
            }
            Assert.Equal(parts, await database.GroupFoodRules.Where(r => r.GroupId == group).Select(r => r.IngredientId!.Value).Order().ToListAsync(Token));
            Assert.Equal(parts, await database.PlannedMealFrozen.Where(r => r.MealId == meal).Select(r => r.IngredientId).Order().ToListAsync(Token));
            Assert.Equal(parts, await database.PlannedMealGuestIngredients.Where(r => r.MealId == meal).Select(r => r.IngredientId).Order().ToListAsync(Token));
            var rows = await database.AtHomeItems.OrderBy(r => r.IngredientId).Select(r => new { r.IngredientId, r.Count }).ToListAsync(Token);
            Assert.Equal([(_salt, 2), (_pepper, 3)], rows.Select(r => (r.IngredientId!.Value, r.Count)));
            return 0;
        });
    }

    [Fact]
    public async Task Remove_ThatWouldLeaveAnIngredientUnnamed_IsRefusedAndChangesNothing()
    {
        // The variation brings it in without a step of its own: the second part would be named nowhere.
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Oil", _oil, ["Warm the test oil."], language: "en");
        await InDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = recipe, Name = "Salty", Code = VariationCode.Other, Position = 0 };
            variation.Changes.Add(new VariationChange { Kind = VariationChangeKind.Replace, FromLine = 0, IngredientId = _both, Unit = Unit.Pinch });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var response = await _admin.RemoveAsync(_both, _salt, _pepper);

        Assert.Equal(["NeedsIngredientsInSteps"], (await RecipeApiKit.ErrorsAsync(response))["replaceWith"]);
        var kept = await LoadAsync(recipe);
        Assert.Equal((_both, 3), (kept.Variations.Single().Changes.Single().IngredientId, kept.Version));
        Assert.True(await InDatabaseAsync(database => database.Ingredients.AnyAsync(row => row.Id == _both, Token)));
        Assert.Equal(0, await InDatabaseAsync(database => database.RemovedIngredients.CountAsync(Token)));
    }

    [Fact]
    public async Task Remove_AContributedVariationThatLosesItsCoverage_MarksItAsNeedingAnUpdate()
    {
        // It brings the ingredient in where the recipe's step names the oil: the second part would be named nowhere.
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Oil", _oil, ["Warm the test oil."], language: "en");
        await InDatabaseAsync(async database =>
        {
            var contribution = new Contribution { RecipeId = recipe, CreatorId = _cyId, Name = "Salty", Code = VariationCode.Other };
            contribution.Changes.Add(new ContributionChange
            {
                Kind = VariationChangeKind.Replace,
                FromLine = 0,
                WasIngredientId = _oil,
                IngredientId = _both,
                Unit = Unit.Pinch,
            });
            database.Contributions.Add(contribution);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await RemoveAsync();

        Assert.NotNull((await LoadAsync(recipe)).Contributions.Single().NeedsUpdateSince);
    }

    [Fact]
    public async Task Remove_AReplacementInAnotherSection_PutsTheOtherPartsInThatSection()
    {
        var recipe = await AddSoupAsync();
        await InDatabaseAsync(async database =>
        {
            var oil = await database.Set<RecipeIngredient>().SingleAsync(l => l.RecipeId == recipe && l.Position == 1, Token);
            oil.Section = "Dressing";
            var variation = new Variation { RecipeId = recipe, Name = "Salty", Code = VariationCode.Other, Position = 0 };
            variation.Changes.Add(new VariationChange { Kind = VariationChangeKind.Replace, FromLine = 1, IngredientId = _both, Unit = Unit.Pinch, Section = "Old name" });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await RemoveAsync();

        var added = (await LoadAsync(recipe)).Variations.Single().Changes.Single(c => c.Kind == VariationChangeKind.Add);
        Assert.Equal((_pepper, "Dressing"), (added.IngredientId, added.Section));
    }

    [Fact]
    public async Task Remove_WithSwapsOfTheSplitIngredient_DropsThem()
    {
        await InDatabaseAsync(async database =>
        {
            database.IngredientSwaps.AddRange(
                new IngredientSwap { FromIngredientId = _both, ToIngredientId = _oil, Factor = 1, Position = 0 },
                new IngredientSwap { FromIngredientId = _oil, ToIngredientId = _both, Factor = 1, Position = 0 });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await RemoveAsync();

        int[] gone = [_both, _salt, _pepper];
        Assert.Equal(0, await InDatabaseAsync(database => database.IngredientSwaps.CountAsync(s => gone.Contains(s.FromIngredientId) || gone.Contains(s.ToIngredientId), Token)));
    }

    [Fact]
    public async Task Remove_WithAnUnknownPartOrItself_IsRefused()
    {
        var unknown = await _admin.RemoveAsync(_both, _salt, 999999);
        var itself = await _admin.RemoveAsync(_both, _salt, _both);

        Assert.Equal(["UnknownValue"], (await RecipeApiKit.ErrorsAsync(unknown))["replaceWith"]);
        Assert.Equal(["UnknownValue"], (await RecipeApiKit.ErrorsAsync(itself))["replaceWith"]);
    }
}
