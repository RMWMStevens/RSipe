using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

// The marks of GET /api/v1/recipes for recipes that open in a variation for the reader's food rules, and fits=1 with them.
// The same recipes for the diet and allergens filters, which judge the variations the same way.
// Mia reads, Bas writes the recipes, Cleo and Dirk add variations to them.
public sealed class VariationFitListTests : IAsyncLifetime
{
    // The labels the tests rely on. Only butter gets a swap (InitializeAsync); the onion has no labels.
    private static readonly (string Name, DietLevel? Diet, Allergens? Allergens)[] Labels =
    [
        ("kipfilet", DietLevel.Meat, Allergens.None),
        ("hagelslag", DietLevel.Vegetarian, Allergens.Milk | Allergens.Soybeans),
        ("roomboter", DietLevel.Vegetarian, Allergens.Milk),
        ("plantaardige boter", DietLevel.Vegan, Allergens.None),
        ("rijst", DietLevel.Vegan, Allergens.None),
        ("champignons", DietLevel.Vegan, Allergens.None),
        ("ei", DietLevel.Vegetarian, Allergens.Eggs),
        ("ui", null, null),
        // One label known and the other not.
        ("tomaat", DietLevel.Vegan, null),
        ("komkommer", null, Allergens.None),
    ];

    private readonly AppFactory _app = new();
    private readonly Dictionary<string, int> _ids = [];
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private HttpClient _dirk = null!;
    private int _members;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = _app.CreateClientFor("Mia");
        _bas = _app.CreateClientFor("Bas");
        _cleo = _app.CreateClientFor("Cleo");
        _dirk = _app.CreateClientFor("Dirk");
        // The first call of a Development user adds the user.
        foreach (var client in new[] { _mia, _bas, _cleo, _dirk })
        {
            await client.ListAsync();
        }

        foreach (var label in Labels)
        {
            await _app.LabelAsync(label.Name, label.Diet, label.Allergens);
            _ids[label.Name] = await _app.IngredientIdAsync(label.Name);
        }

        // One swap alone, so the chicken and the sprinkles have none.
        await _app.ClearSwapsAsync();
        await _app.WithDatabaseAsync(async database =>
        {
            database.IngredientSwaps.Add(new IngredientSwap { FromIngredientId = _ids["roomboter"], ToIngredientId = _ids["plantaardige boter"], Factor = 1 });
            return await database.SaveChangesAsync(Token);
        });
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private RecipeIngredientSave Line(string name) => new(1, Unit.Piece, _ids[name], null, null, null, null, false);

    private RecipeVariationChangeSave Replace(int line, string name) => new(VariationChangeKind.Replace, line, Line(name));

    private static RecipeVariationChangeSave LeaveOut(int line) => new(VariationChangeKind.LeaveOut, line, null);

    private RecipeVariationChangeSave Add(string name) => new(VariationChangeKind.Add, null, Line(name));

    // A recipe of Bas with these lines and the author's variations, written to the database: publishing through the API
    // asks for steps that name each ingredient, which these tests are not about.
    private async Task<RecipeDetails> RecipeAsync(string name, string[] ingredients, RecipeVariationSave[]? variations = null, bool publish = true)
    {
        var id = await _app.AddRecipeAsync(await _app.UserIdAsync("Bas"), name, ingredients);
        await _app.WithDatabaseAsync(async database =>
        {
            if (!publish)
            {
                await database.Recipes.Where(recipe => recipe.Id == id).ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.PublishedAt, (DateTime?)null), Token);
            }

            database.Set<Variation>().AddRange((variations ?? []).Select((variation, position) => new Variation
            {
                RecipeId = id,
                Position = position,
                Name = variation.Name,
                Code = variation.Code,
                Changes = [.. variation.Changes.Select((change, at) => new VariationChange
                {
                    Position = at,
                    Kind = change.Kind,
                    FromLine = change.FromLine,
                    IngredientId = change.To?.IngredientId,
                    Amount = change.To?.Amount,
                    Unit = change.To?.Unit ?? default,
                })],
            }));
            return await database.SaveChangesAsync(Token);
        });
        return await GetAsync(_bas, id);
    }

    private static RecipeVariationSave AuthorVariation(VariationCode code, params RecipeVariationChangeSave[] changes) => new("Author " + code, changes, [], code);

    private async Task<ContributedVariation> MemberVariationAsync(HttpClient client, RecipeDetails recipe, VariationCode code, params RecipeVariationChangeSave[] changes)
    {
        // A recipe's variation names are unique.
        var name = $"Member {++_members}";
        var response = await AddAsync(client, recipe.Id, new ContributedVariationSave(recipe.Version, name, changes, [], code));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
    }

    private async Task<string> CardAsync(string name, string query = "")
    {
        var recipe = (await _mia.ListAsync(query)).Single(summary => summary.Name == name);
        return (recipe.BreaksRules, recipe.FitsWithSwaps, recipe.FitsWithVariation) switch
        {
            (false, false, false) => "no mark",
            (true, false, true) => "variation",
            (true, true, false) => "swaps",
            (true, false, false) => "breaks",
            var other => other.ToString(),
        };
    }

    private async Task<string[]> FittingAsync(string query = "") =>
        [.. (await _mia.ListAsync("?fits=1" + query)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task List_TheOpenedVariationKeepsALineNoSwapFixes_SaysItBreaks_AlsoWhenSwapsFitTheRecipeAsWritten()
    {
        // As written both butter lines have a swap. The variation that opens brings in sprinkles, which have none.
        string[] ingredients = ["roomboter", "roomboter", "rijst"];
        await RecipeAsync("Sprinkled", ingredients, [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"), Replace(1, "hagelslag"))]);
        await RecipeAsync("Buttered", ingredients);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("breaks", await CardAsync("Sprinkled"));
        Assert.Equal("swaps", await CardAsync("Buttered"));
        Assert.Equal(["Buttered"], await FittingAsync());
    }

    [Fact]
    public async Task List_TheOpenedVariationLeavesNothing_SaysItFitsWithAVariation_AndFitsKeepsIt()
    {
        // No swap exists for the chicken, so without the variation the filter drops the recipe.
        await RecipeAsync("Chicken rice", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        // Swaps finish the job on top of a variation: the butter it leaves has one.
        await RecipeAsync("Buttered chicken", ["kipfilet", "roomboter"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        await RecipeAsync("Buttered rice", ["roomboter", "rijst"]);
        await RecipeAsync("Plain rice", ["rijst"]);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("variation", await CardAsync("Chicken rice"));
        Assert.Equal("variation", await CardAsync("Buttered chicken"));
        Assert.Equal("swaps", await CardAsync("Buttered rice"));
        Assert.Equal("no mark", await CardAsync("Plain rice"));
        Assert.Equal(["Buttered chicken", "Buttered rice", "Chicken rice", "Plain rice"], await FittingAsync());
        Assert.Equal(["Chicken rice"], await FittingAsync("&q=chicken%20rice"));
        Assert.Equal(["Buttered chicken", "Chicken rice"], await FittingAsync($"&with={_ids["kipfilet"]}"));
    }

    [Fact]
    public async Task List_AVariationWhoseCodeDoesNotMatch_DoesNotCount()
    {
        await RecipeAsync("Chicken rice", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Spicy, Replace(0, "champignons"))]);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("breaks", await CardAsync("Chicken rice"));
        Assert.Empty(await FittingAsync());
    }

    [Fact]
    public async Task List_AMembersVariation_Counts_AndTheAuthorsGoesFirst()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "rijst"]);
        await MemberVariationAsync(_cleo, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        // The author's opens first, and it keeps a line.
        var half = await RecipeAsync("Both", ["kipfilet", "hagelslag"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        await MemberVariationAsync(_cleo, half, VariationCode.Vegan, Replace(0, "champignons"), LeaveOut(1));
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("variation", await CardAsync("Chicken rice"));
        Assert.Equal("breaks", await CardAsync("Both"));
        Assert.Equal(["Chicken rice"], await FittingAsync());
    }

    [Fact]
    public async Task List_TheReadersOwnVariationGoesBeforeABetterRatedOne()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "hagelslag"]);
        await MemberVariationAsync(_mia, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        var full = await MemberVariationAsync(_cleo, recipe, VariationCode.Vegan, Replace(0, "champignons"), LeaveOut(1));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_dirk, recipe.Id, 5, full.Id)).StatusCode);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("breaks", await CardAsync("Chicken rice"));
    }

    [Fact]
    public async Task List_BetweenTheReadersOwnVariations_TheBestRatedOneIsJudged()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "hagelslag"]);
        await MemberVariationAsync(_mia, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        var full = await MemberVariationAsync(_mia, recipe, VariationCode.Vegan, Replace(0, "champignons"), LeaveOut(1));
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);
        Assert.Equal("breaks", await CardAsync("Chicken rice"));

        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bas, recipe.Id, 5, full.Id)).StatusCode);

        Assert.Equal("variation", await CardAsync("Chicken rice"));
    }

    [Fact]
    public async Task List_BetweenOthersVariations_TheBestRatedOneIsJudged()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "hagelslag"]);
        var half = await MemberVariationAsync(_cleo, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        var full = await MemberVariationAsync(_dirk, recipe, VariationCode.Vegan, Replace(0, "champignons"), LeaveOut(1));
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);
        // Both unrated: the oldest opens.
        Assert.Equal("breaks", await CardAsync("Chicken rice"));

        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bas, recipe.Id, 5, full.Id)).StatusCode);
        Assert.Equal("variation", await CardAsync("Chicken rice"));

        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_mia, recipe.Id, 1, full.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_dirk, recipe.Id, 5, half.Id)).StatusCode);
        Assert.Equal("breaks", await CardAsync("Chicken rice"));
    }

    [Fact]
    public async Task List_AVariationThatNeedsAnUpdate_NeverCounts_NotForItsMakerEither()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "rijst"]);
        var own = await MemberVariationAsync(_mia, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        await _app.WithDatabaseAsync(database => database.Contributions.Where(row => row.Id == own.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.NeedsUpdateSince, DateTime.UtcNow), Token));
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("breaks", await CardAsync("Chicken rice"));
        Assert.Empty(await FittingAsync());
    }

    [Fact]
    public async Task List_AVariationThatBringsInAnIngredientWithoutLabels_DoesNotHideTheRecipe()
    {
        await RecipeAsync("Chicken rice", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "ui"))]);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal("variation", await CardAsync("Chicken rice"));
        Assert.Equal(["Chicken rice"], await FittingAsync());
    }

    [Fact]
    public async Task List_SomeoneElsesDraftWithAFittingVariation_IsNotThere()
    {
        await RecipeAsync("Secret chicken", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))], publish: false);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Empty(await _mia.ListAsync());
        Assert.Empty(await FittingAsync());
    }

    [Fact]
    public async Task List_TheJsonLeavesOutFitsWithVariationWhenItIsFalse()
    {
        await RecipeAsync("Chicken rice", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        await RecipeAsync("Plain rice", ["rijst"]);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        var json = await _mia.GetStringAsync(RecipePaths.Recipes, Token);

        Assert.Equal(1, json.Split("\"fitsWithVariation\"").Length - 1);
        Assert.Contains("\"fitsWithVariation\":true", json, StringComparison.Ordinal);
    }

    // What the list gives for the diet and allergens filters: each recipe with what it takes to keep to them.
    private async Task<string[]> FilteredAsync(string query) =>
        [.. (await _mia.ListAsync("?" + query)).Select(recipe => $"{recipe.Name}: {recipe.FilterFit}").Order(StringComparer.Ordinal)];

    [Fact]
    public async Task List_AnIngredientWithOneKnownLabel_IsLeftOutOnlyUnderTheFilterThatNeedsTheOther()
    {
        await RecipeAsync("Tomato rice", ["tomaat", "rijst"]);
        await RecipeAsync("Cucumber rice", ["komkommer", "rijst"]);

        Assert.Equal(["Tomato rice: None"], await FilteredAsync("diet=1"));
        Assert.Equal(["Cucumber rice: None"], await FilteredAsync("allergens=64"));
        Assert.Empty(await FilteredAsync("diet=1&allergens=64"));
    }

    [Fact]
    public async Task List_ADietOrAllergenFilter_LeavesOutAnIngredientWithoutLabels()
    {
        // The onion has no labels: as written, and brought in by the variation that opens.
        await RecipeAsync("Onion rice", ["ui", "rijst"]);
        await RecipeAsync("Onion for chicken", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "ui"))]);
        await RecipeAsync("Onion for butter", ["roomboter", "rijst"], [AuthorVariation(VariationCode.DairyFree, Replace(0, "ui"))]);
        // The variation that opens leaves the onion out, so what would match has labels only.
        await RecipeAsync("Onion gone", ["kipfilet", "ui"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"), LeaveOut(1))]);
        await RecipeAsync("Plain rice", ["rijst"]);

        // For a vegan the dairy free variation does not open: the butter of the recipe as written gets its swap.
        Assert.Equal(["Onion for butter: Swaps", "Onion gone: Variation", "Plain rice: None"], await FilteredAsync("diet=1"));
        // For milk it does open, and brings in the onion. The chicken has no milk, and "Onion gone" keeps its onion.
        Assert.Equal(["Onion for chicken: None", "Plain rice: None"], await FilteredAsync($"allergens={(int)Allergens.Milk}"));
        // "Fits my food rules" keeps such a recipe.
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);
        Assert.Contains("Onion rice", await FittingAsync());
    }

    [Fact]
    public async Task List_Diet_KeepsARecipeAsWritten_WithSwaps_AndWithAVariation()
    {
        await RecipeAsync("Plain rice", ["rijst"]);
        await RecipeAsync("Buttered rice", ["roomboter", "rijst"]);
        await RecipeAsync("Chicken rice", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        var members = await RecipeAsync("Chicken mushrooms", ["kipfilet", "champignons"]);
        await MemberVariationAsync(_cleo, members, VariationCode.Vegan, Replace(0, "champignons"));
        // The variation keeps the sprinkles, and they have no swap.
        await RecipeAsync("Half", ["kipfilet", "hagelslag"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))]);
        await RecipeAsync("Secret chicken", ["kipfilet", "rijst"], [AuthorVariation(VariationCode.Vegan, Replace(0, "champignons"))], publish: false);
        await RecipeAsync("Egg rice", ["ei", "rijst"]);

        Assert.Equal(["Buttered rice: Swaps", "Chicken mushrooms: Variation", "Chicken rice: Variation", "Plain rice: None"], await FilteredAsync("diet=1"));
        // A stricter recipe keeps to a wider diet as written: butter and egg are vegetarian.
        Assert.Equal(
            ["Buttered rice: None", "Chicken mushrooms: Variation", "Chicken rice: Variation", "Egg rice: None", "Half: Variation", "Plain rice: None"],
            await FilteredAsync("diet=2"));
        // No variation opens for a pescatarian, so chicken stays out.
        Assert.Equal(["Buttered rice: None", "Egg rice: None", "Plain rice: None"], await FilteredAsync("diet=3"));
        Assert.Equal(["Chicken rice: Variation"], await FilteredAsync("diet=1&q=chicken%20rice"));
    }

    [Fact]
    public async Task List_WithoutAllergens_WantsEveryPickedOneAbsent()
    {
        await RecipeAsync("Plain rice", ["rijst"]);
        await RecipeAsync("Buttered rice", ["roomboter", "rijst"]);
        await RecipeAsync("Sprinkled rice", ["hagelslag", "rijst"]);
        await RecipeAsync("Sprinkle choice", ["hagelslag", "rijst"], [AuthorVariation(VariationCode.DairyFree, LeaveOut(0))]);
        // No variation code promises anything about eggs.
        await RecipeAsync("Egg rice", ["ei", "rijst"], [AuthorVariation(VariationCode.Vegan, LeaveOut(0))]);

        Assert.Equal(["Buttered rice: Swaps", "Egg rice: None", "Plain rice: None", "Sprinkle choice: Variation"], await FilteredAsync($"allergens={(int)Allergens.Milk}"));
        Assert.Equal(["Buttered rice: None", "Plain rice: None"], await FilteredAsync($"allergens={(int)(Allergens.Eggs | Allergens.Soybeans)}"));
        Assert.Equal(["Buttered rice: Swaps", "Plain rice: None", "Sprinkle choice: Variation"], await FilteredAsync($"allergens={(int)(Allergens.Milk | Allergens.Eggs)}"));
    }

    [Fact]
    public async Task List_DietFilter_AVariationThatNeedsAnUpdate_NeverCounts()
    {
        var recipe = await RecipeAsync("Chicken rice", ["kipfilet", "rijst"]);
        var own = await MemberVariationAsync(_mia, recipe, VariationCode.Vegan, Replace(0, "champignons"));
        await _app.WithDatabaseAsync(database => database.Contributions.Where(row => row.Id == own.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.NeedsUpdateSince, DateTime.UtcNow), Token));

        Assert.Empty(await FilteredAsync("diet=1"));
    }

    [Fact]
    public async Task List_DietFilterAndFoodRules_KeepTheirOwnMarks()
    {
        await RecipeAsync("Buttered chicken", ["kipfilet", "roomboter"]);
        await RecipeAsync("Buttered rice", ["roomboter", "rijst"]);
        await _mia.SetRulesAsync(avoid: [_ids["kipfilet"]]);

        var list = (await _mia.ListAsync($"?allergens={(int)Allergens.Milk}")).OrderBy(recipe => recipe.Name, StringComparer.Ordinal)
            .Select(recipe => (recipe.Name, recipe.WarnsOfRules, recipe.FitMark));

        // The chicken breaks Mia's rule and fits the filter with a swap: the card says both.
        Assert.Equal(
            [("Buttered chicken", true, RecipeFilterFit.Swaps), ("Buttered rice", false, RecipeFilterFit.Swaps)],
            list);
        Assert.Equal(["Buttered rice"], await FittingAsync($"&allergens={(int)Allergens.Milk}"));
    }

    // The list's marks against what the app's own code makes of GET /api/v1/recipes/{id} for the same reader.
#pragma warning disable CA5394 // A seeded test picks its data: no security rests on it.
    [Fact]
    public async Task List_EveryMark_IsWhatTheRecipePageShows()
    {
        // A fixed seed: the same recipes each run.
        var random = new Random(20261225);
        string[] pool = [.. Labels.Select(label => label.Name)];
        string[] Some(int min, int max) => [.. Enumerable.Range(0, random.Next(min, max + 1)).Select(_ => pool[random.Next(pool.Length)])];
        VariationCode[] codes = [VariationCode.Vegan, VariationCode.Vegetarian, VariationCode.DairyFree, VariationCode.Spicy];
        RecipeVariationChangeSave[] Changes(int lines) =>
        [
            .. Enumerable.Range(0, lines).Where(_ => random.Next(2) == 0)
                .Select(line => random.Next(4) == 0 ? LeaveOut(line) : Replace(line, pool[random.Next(pool.Length)])),
            .. Some(0, 1).Select(Add),
        ];

        var recipes = new List<int>();
        for (var index = 0; index < 40; index++)
        {
            var ingredients = Some(1, 4);
            var authors = Enumerable.Range(0, random.Next(3))
                .Select(number => new RecipeVariationSave($"V{number}", Changes(ingredients.Length), [], codes[random.Next(codes.Length)]))
                .Where(variation => variation.Changes.Count > 0)
                .ToArray();
            var recipe = await RecipeAsync($"Recipe {index}", ingredients, authors);
            recipes.Add(recipe.Id);
            // Mia twice: the reader can have two variations of one recipe.
            foreach (var client in new[] { _mia, _mia, _cleo, _dirk }.Where(_ => random.Next(3) == 0))
            {
                if (Changes(ingredients.Length) is not { Length: > 0 } changes)
                    continue;

                var added = await MemberVariationAsync(client, recipe, codes[random.Next(codes.Length)], changes);
                Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bas, recipe.Id, random.Next(1, 6), added.Id)).StatusCode);
            }
        }

        var swaps = (await _mia.GetFromJsonAsync(SwapPaths.Swaps, RSipeJsonContext.Default.CatalogueSwapArray, Token))!;
        var seen = new HashSet<(bool, bool, bool)>();
        foreach (var (diet, allergens, avoid) in new (DietLevel?, Allergens, string[])[]
        {
            (DietLevel.Vegan, Allergens.None, []),
            (DietLevel.Vegetarian, Allergens.None, []),
            (null, Allergens.Milk, []),
            (null, Allergens.Eggs, []),
            (DietLevel.Vegan, Allergens.Milk, ["plantaardige boter"]),
            (null, Allergens.None, ["kipfilet"]),
        })
        {
            await _mia.SetRulesAsync(diet, allergens, [.. avoid.Select(name => _ids[name])]);
            var rules = await _mia.GetRulesAsync();
            var list = (await _mia.ListAsync()).ToDictionary(summary => summary.Id);
            var kept = (await _mia.ListAsync("?fits=1")).Select(summary => summary.Id).ToHashSet();
            foreach (var id in recipes)
            {
                var details = await GetAsync(_mia, id);
                var number = FitVariation.Pick(rules, details);
                bool Left(AppliedRecipe applied) => applied.Lines.Any(line => FoodRuleCheck.Of(rules, line.Line.Ingredient).Status == FoodRuleStatus.Avoid);
                var breaks = Left(RecipeVariations.Apply(details, RecipeVariations.Original, "en"));
                var fits = !Left(RecipeSwaps.Apply(details, number, rules, swaps, "en"));
                var expected = (Breaks: breaks, Swaps: breaks && fits && number == 0, Variation: breaks && fits && number != 0);

                var card = list[id];
                Assert.True(expected == (card.BreaksRules, card.FitsWithSwaps, card.FitsWithVariation),
                    $"{card.Name} for {diet} {allergens} {string.Join(',', avoid)}: expected {expected}, got {(card.BreaksRules, card.FitsWithSwaps, card.FitsWithVariation)}, number {number}");
                Assert.Equal(!breaks || fits, kept.Contains(id));
                seen.Add(expected);
            }
        }

        // Every kind of card was part of the comparison.
        Assert.Equal(4, seen.Count);
    }
#pragma warning restore CA5394
}
