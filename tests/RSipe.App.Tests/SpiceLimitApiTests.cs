using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The spice limit of the food rules, through the API: saving it for a member and a group, who it counts for, and the
// marks and the filter of the recipe list (docs/features/highest-spice-level.md). Mia reads, Bas writes the recipes
// and eats along, Cleo is the third person of the group.
public sealed class SpiceLimitApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private readonly Dictionary<string, int> _ids = [];
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = _app.CreateClientFor("Mia");
        _bas = _app.CreateClientFor("Bas");
        _cleo = _app.CreateClientFor("Cleo");
        // The first call of a Development user adds the user.
        foreach (var client in new[] { _mia, _bas, _cleo })
        {
            await client.ListAsync();
        }

        (string Name, DietLevel Diet)[] labels =
        [
            ("kipfilet", DietLevel.Meat),
            ("hagelslag", DietLevel.Vegetarian),
            ("roomboter", DietLevel.Vegetarian),
            ("plantaardige boter", DietLevel.Vegan),
            ("rijst", DietLevel.Vegan),
            ("champignons", DietLevel.Vegan),
            ("sambal oelek", DietLevel.Vegan),
        ];
        foreach (var (name, diet) in labels)
        {
            await _app.LabelAsync(name, diet, Allergens.None);
            _ids[name] = await _app.IngredientIdAsync(name);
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

    // A recipe of Bas with this spice level; with a mushroom variation, the chicken of its first line is replaced.
    private async Task<int> RecipeAsync(string name, RecipeSpice spice, string[] ingredients, VariationCode? variation = null)
    {
        var id = await _app.AddRecipeAsync(await _app.UserIdAsync("Bas"), name, ingredients);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Recipes.Where(recipe => recipe.Id == id).ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.Spice, spice), Token);
            if (variation is { } code)
            {
                database.Set<Variation>().Add(new Variation
                {
                    RecipeId = id,
                    Name = "Other",
                    Code = code,
                    Changes = [new VariationChange { Kind = VariationChangeKind.Replace, FromLine = 0, IngredientId = _ids["champignons"], Amount = 1, Unit = Unit.Piece }],
                });
            }

            return await database.SaveChangesAsync(Token);
        });
        return id;
    }

    private static FoodRulesSave Save(RecipeSpice? spiceMax, DietLevel? diet = null, bool? share = null) =>
        new(diet, Allergens.None, [], [], share, SpiceMax: spiceMax);

    private async Task SetLimitAsync(HttpClient client, RecipeSpice spiceMax, DietLevel? diet = null, bool? share = null) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PutRulesAsync(Save(spiceMax, diet, share))).StatusCode);

    private Task<RecipeSpice?> StoredAsync(string name) =>
        _app.WithDatabaseAsync(async database => (await database.Users.SingleAsync(user => user.DisplayName == name, Token)).SpiceMax);

    // Mia's group "Home" with Bas and Cleo; Bas accepts, Cleo only when asked.
    private async Task<int> GroupAsync(bool cleoAccepts = true)
    {
        var group = (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;
        await GroupKit.JoinAsync(_mia, _bas, group.Id, await _app.UserIdAsync("Bas"), Token);
        if (cleoAccepts)
        {
            await GroupKit.JoinAsync(_mia, _cleo, group.Id, await _app.UserIdAsync("Cleo"), Token);
        }
        else
        {
            await GroupKit.InviteAsync(_mia, group.Id, await _app.UserIdAsync("Cleo"), Token);
        }

        return group.Id;
    }

    private Task<HttpResponseMessage> PutGroupAsync(int group, GroupFoodRulesSave save) =>
        _mia.PutAsJsonAsync(GroupPaths.FoodRules(group), save, RSipeJsonContext.Default.GroupFoodRulesSave, Token);

    private async Task<FoodRules> GroupRulesAsync(int group) =>
        (await _mia.GetFromJsonAsync(GroupPaths.FoodRules(group), RSipeJsonContext.Default.FoodRules, Token))!;

    private async Task<CheckedFoodRules> CheckedAsync(string eating) =>
        (await _mia.GetFromJsonAsync(FoodRulePaths.CheckedFoodRules + "?eating=" + eating, RSipeJsonContext.Default.CheckedFoodRules, Token))!;

    private async Task<string> CardAsync(string name, string query = "")
    {
        var recipe = (await _mia.ListAsync(query)).Single(summary => summary.Name == name);
        return (recipe.BreaksRules, recipe.FitsWithSwaps, recipe.FitsWithVariation, recipe.OnlyTooSpicy) switch
        {
            (false, false, false, false) => "no mark",
            (true, false, false, true) => "too spicy",
            (true, false, false, false) => "breaks",
            (true, true, false, false) => "swaps",
            (true, false, true, false) => "variation",
            var other => other.ToString(),
        };
    }

    private async Task<string[]> FittingAsync(string query = "") =>
        [.. (await _mia.ListAsync("?fits=1" + query)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData(RecipeSpice.Hot)]
    [InlineData((RecipeSpice)7)]
    [InlineData((RecipeSpice)(-1))]
    public async Task Put_HotOrAnUnknownLevel_Is400_AndSavesNothing(RecipeSpice level)
    {
        await SetLimitAsync(_mia, RecipeSpice.Mild);

        var response = await _mia.PutRulesAsync(Save(level, DietLevel.Vegan));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var rules = await _mia.GetRulesAsync();
        Assert.Equal((RecipeSpice.Mild, (DietLevel?)null), (rules.SpiceMax, rules.Diet));
    }

    [Theory]
    [InlineData(RecipeSpice.Hot)]
    [InlineData((RecipeSpice)7)]
    public async Task PutGroup_HotOrAnUnknownLevel_Is400_AndSavesNothing(RecipeSpice level)
    {
        var group = await GroupAsync();
        Assert.Equal(HttpStatusCode.OK, (await PutGroupAsync(group, new GroupFoodRulesSave(null, Allergens.None, [], RecipeSpice.Mild))).StatusCode);

        var response = await PutGroupAsync(group, new GroupFoodRulesSave(DietLevel.Vegan, Allergens.Milk, [], level));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var rules = await GroupRulesAsync(group);
        Assert.Equal((RecipeSpice.Mild, (DietLevel?)null, Allergens.None), (rules.SpiceMax, rules.Diet, rules.AvoidAllergens));
    }

    [Fact]
    public async Task Put_AWordThatIsNoLevel_Is400()
    {
        const string Body = """{"diet":null,"avoidAllergens":"None","avoidIngredients":[],"dislikeIngredients":[],"spiceMax":"Scorching"}""";

        var response = await _mia.PutAsync(FoodRulePaths.FoodRules, new StringContent(Body, Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await StoredAsync("Mia"));
    }

    [Theory]
    [InlineData(RecipeSpice.NotSpicy)]
    [InlineData(RecipeSpice.Mild)]
    [InlineData(RecipeSpice.Medium)]
    public async Task Put_ALevel_IsReadBack_AMissingFieldKeepsIt_AndNoLimitClearsIt(RecipeSpice level)
    {
        await SetLimitAsync(_mia, level);
        Assert.Equal(level, (await _mia.GetRulesAsync()).SpiceMax);

        // An app from before the field sends none.
        Assert.Equal(HttpStatusCode.OK, (await _mia.PutRulesAsync(Save(null, DietLevel.Vegan))).StatusCode);
        Assert.Equal(level, (await _mia.GetRulesAsync()).SpiceMax);

        await SetLimitAsync(_mia, RecipeSpice.None);
        Assert.Equal(RecipeSpice.None, (await _mia.GetRulesAsync()).SpiceMax);
        Assert.Null(await StoredAsync("Mia"));
    }

    [Fact]
    public async Task PutGroup_ALevel_IsReadBack_AMissingFieldKeepsIt_AndNoLimitClearsIt()
    {
        var group = await GroupAsync();

        Assert.Equal(HttpStatusCode.OK, (await PutGroupAsync(group, new GroupFoodRulesSave(null, Allergens.None, [], RecipeSpice.Medium))).StatusCode);
        Assert.Equal(RecipeSpice.Medium, (await GroupRulesAsync(group)).SpiceMax);

        Assert.Equal(HttpStatusCode.OK, (await PutGroupAsync(group, new GroupFoodRulesSave(DietLevel.Vegan, Allergens.None, []))).StatusCode);
        Assert.Equal(RecipeSpice.Medium, (await GroupRulesAsync(group)).SpiceMax);

        Assert.Equal(HttpStatusCode.OK, (await PutGroupAsync(group, new GroupFoodRulesSave(null, Allergens.None, [], RecipeSpice.None))).StatusCode);
        Assert.Equal(RecipeSpice.None, (await GroupRulesAsync(group)).SpiceMax);
        Assert.Null(await _app.WithDatabaseAsync(async database => (await database.Groups.SingleAsync(row => row.Id == group, Token)).SpiceMax));
    }

    [Fact]
    public async Task Checked_TakesTheLowestLimit_OfTheReader_ThePeopleWhoShare_AndTheGroupsExtraRule()
    {
        var group = await GroupAsync(cleoAccepts: false);
        await SetLimitAsync(_bas, RecipeSpice.Mild);
        // Cleo has not accepted: her limit counts for nothing.
        await SetLimitAsync(_cleo, RecipeSpice.NotSpicy);
        await PutGroupAsync(group, new GroupFoodRulesSave(null, Allergens.None, [], RecipeSpice.Medium));

        var checkedRules = await CheckedAsync("g" + group);

        Assert.Equal(RecipeSpice.None, checkedRules.Mine.SpiceMax);
        Assert.Equal(RecipeSpice.Mild, checkedRules.Merged.SpiceMax);
        Assert.Equal(RecipeSpice.Mild, checkedRules.Group!.SpiceMax);
        Assert.Equal(RecipeSpice.Medium, checkedRules.Group.Extra!.SpiceMax);
        Assert.Equal(RecipeSpice.Mild, Assert.Single(checkedRules.Group.People).SpiceMax);
        // Picked one by one, Bas brings his limit and no group rule.
        Assert.Equal(RecipeSpice.Mild, (await CheckedAsync("u" + await _app.UserIdAsync("Bas"))).Merged.SpiceMax);
        // Alone, the reader has no limit.
        Assert.Equal(RecipeSpice.None, (await CheckedAsync("me")).Merged.SpiceMax);

        // Bas stops sharing: only the group's extra rule is left.
        await SetLimitAsync(_bas, RecipeSpice.Mild, share: false);
        Assert.Equal(RecipeSpice.Medium, (await CheckedAsync("g" + group)).Merged.SpiceMax);
    }

    [Fact]
    public async Task List_CountsTheLowestLimitOfEveryoneEating_InTheMarksAndInFits()
    {
        await RecipeAsync("Mild rice", RecipeSpice.Mild, ["rijst"]);
        await RecipeAsync("Medium rice", RecipeSpice.Medium, ["rijst"]);
        var group = await GroupAsync();
        await SetLimitAsync(_mia, RecipeSpice.Medium);
        await SetLimitAsync(_bas, RecipeSpice.Mild);

        var eating = "?eating=g" + group;

        Assert.Equal("too spicy", await CardAsync("Medium rice", eating));
        Assert.Equal("no mark", await CardAsync("Mild rice", eating));
        Assert.Equal(["Mild rice"], await FittingAsync("&eating=g" + group));
        Assert.Equal("no mark", await CardAsync("Medium rice", "?eating=me"));
    }

    [Fact]
    public async Task List_ARecipeAboveTheLimit_SaysTooSpicy_UnlessALineStillBreaks()
    {
        // As written: nothing breaks.
        await RecipeAsync("Mild rice", RecipeSpice.Mild, ["rijst"]);
        await RecipeAsync("Hot rice", RecipeSpice.Hot, ["rijst", "sambal oelek"]);
        // No level: no warning, however hot its ingredients are.
        await RecipeAsync("Unrated curry", RecipeSpice.None, ["rijst", "sambal oelek"]);
        // A swap fixes the butter.
        await RecipeAsync("Mild butter", RecipeSpice.Mild, ["roomboter", "rijst"]);
        await RecipeAsync("Medium butter", RecipeSpice.Medium, ["roomboter", "rijst"]);
        // A variation fixes the chicken.
        await RecipeAsync("Mild chicken", RecipeSpice.Mild, ["kipfilet", "rijst"], VariationCode.Vegan);
        await RecipeAsync("Hot chicken", RecipeSpice.Hot, ["kipfilet", "rijst"], VariationCode.Vegan);
        // Nothing fixes the sprinkles.
        await RecipeAsync("Mild sprinkles", RecipeSpice.Mild, ["hagelslag"]);
        await RecipeAsync("Hot sprinkles", RecipeSpice.Hot, ["hagelslag"]);
        await SetLimitAsync(_mia, RecipeSpice.Mild, DietLevel.Vegan);

        Assert.Equal("no mark", await CardAsync("Mild rice"));
        Assert.Equal("too spicy", await CardAsync("Hot rice"));
        Assert.Equal("no mark", await CardAsync("Unrated curry"));
        Assert.Equal("swaps", await CardAsync("Mild butter"));
        Assert.Equal("too spicy", await CardAsync("Medium butter"));
        Assert.Equal("variation", await CardAsync("Mild chicken"));
        Assert.Equal("too spicy", await CardAsync("Hot chicken"));
        Assert.Equal("breaks", await CardAsync("Mild sprinkles"));
        Assert.Equal("breaks", await CardAsync("Hot sprinkles"));
        Assert.Equal(["Mild butter", "Mild chicken", "Mild rice", "Unrated curry"], await FittingAsync());
    }

    [Fact]
    public async Task List_WithOnlyALimit_MarksAndFiltersWhatIsAboveIt()
    {
        await RecipeAsync("Not spicy rice", RecipeSpice.NotSpicy, ["rijst"]);
        await RecipeAsync("Mild rice", RecipeSpice.Mild, ["rijst"]);
        await RecipeAsync("Unrated curry", RecipeSpice.None, ["rijst", "sambal oelek"]);
        await SetLimitAsync(_mia, RecipeSpice.NotSpicy);

        Assert.Equal("too spicy", await CardAsync("Mild rice"));
        Assert.Equal("no mark", await CardAsync("Not spicy rice"));
        Assert.Equal(["Not spicy rice", "Unrated curry"], await FittingAsync());
    }

    [Fact]
    public async Task List_ARecipeAboveTheLimit_KeepsTheDietFiltersMark_AndFitsStillLeavesItOut()
    {
        // The butter's swap makes both vegan, so the Diet filter lists both.
        await RecipeAsync("Mild butter", RecipeSpice.Mild, ["roomboter", "rijst"]);
        await RecipeAsync("Medium butter", RecipeSpice.Medium, ["roomboter", "rijst"]);
        await SetLimitAsync(_mia, RecipeSpice.Mild);
        var vegan = "diet=" + (int)DietLevel.Vegan;

        var recipe = (await _mia.ListAsync("?" + vegan)).Single(summary => summary.Name == "Medium butter");

        // The card says "Too spicy" and, for the filter alone, "Fits with swaps".
        Assert.Equal((true, true, RecipeFilterFit.Swaps), (recipe.OnlyTooSpicy, recipe.WarnsOfRules, recipe.FitMark));
        Assert.Equal(["Mild butter"], await FittingAsync("&" + vegan));
    }

    [Fact]
    public async Task List_WithoutALimit_MarksNothingForItsSpice()
    {
        await RecipeAsync("Hot rice", RecipeSpice.Hot, ["rijst", "sambal oelek"]);

        Assert.Equal("no mark", await CardAsync("Hot rice"));
        Assert.Equal(["Hot rice"], await FittingAsync());
    }
}
