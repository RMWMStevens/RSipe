using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The food rules of a group: the extra rules on the group, the default group of a member, and how the checks use them.
// Members A (Mia), B (Bas), C (Cleo), D (Dirk). Group "Home" is A and B, "Family" is A and D; C is in none.
// A avoids gluten, B is vegetarian, and Home's extra rules avoid peanuts and mince. C has two recipes: one with mince, one with bread.
public sealed class GroupFoodRulesTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _basId;
    private int _cleoId;
    private int _mince;
    private int _home;
    private int _family;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        var dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));

        await _app.LabelAsync("gehakt", DietLevel.Meat, Allergens.None);
        await _app.LabelAsync("brood", DietLevel.Vegan, Allergens.Gluten);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        await _app.AddRecipeAsync(_cleoId, "Cleo pork", "gehakt", "rijst");
        await _app.AddRecipeAsync(_cleoId, "Cleo bread", "brood", "rijst");
        await _app.AddRecipeAsync(_basId, "Bas rice", "rijst");
        _mince = await _app.IngredientIdAsync("gehakt");

        await _mia.SetRulesAsync(allergens: Allergens.Gluten);
        await _bas.SetRulesAsync(DietLevel.Vegetarian);
        _home = (await CreateAsync(_mia, "Home")).Id;
        await GroupKit.JoinAsync(_mia, _bas, _home, _basId, Token);
        _family = (await CreateAsync(_mia, "Family")).Id;
        await GroupKit.JoinAsync(_mia, _app.ClientWithSession(await _app.SignInAsync(Dirk)), _family, dirkId, Token);
        await SaveExtraAsync(_mia, _home, new GroupFoodRulesSave(null, Allergens.Peanuts, [_mince]));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static async Task<GroupSummary> CreateAsync(HttpClient client, string name) =>
        (await (await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;

    private static Task<HttpResponseMessage> PutExtraAsync(HttpClient client, int group, GroupFoodRulesSave save) =>
        client.PutAsJsonAsync(GroupPaths.FoodRules(group), save, RSipeJsonContext.Default.GroupFoodRulesSave, Token);

    private static async Task SaveExtraAsync(HttpClient client, int group, GroupFoodRulesSave save) =>
        Assert.Equal(HttpStatusCode.OK, (await PutExtraAsync(client, group, save)).StatusCode);

    private static async Task<FoodRules> ExtraOfAsync(HttpClient client, int group) =>
        (await client.GetFromJsonAsync(GroupPaths.FoodRules(group), RSipeJsonContext.Default.FoodRules, Token))!;

    private static async Task<DefaultGroup> DefaultOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(GroupPaths.Default, RSipeJsonContext.Default.DefaultGroup, Token))!;

    private static Task<HttpResponseMessage> SetDefaultAsync(HttpClient client, int? group) =>
        client.PutAsJsonAsync(GroupPaths.Default, new DefaultGroup(group), RSipeJsonContext.Default.DefaultGroup, Token);

    private static async Task<CheckedFoodRules> CheckedOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(FoodRulePaths.CheckedFoodRules, RSipeJsonContext.Default.CheckedFoodRules, Token))!;

    private static async Task<string[]> NamesAsync(HttpClient client, string query) =>
        [.. (await client.ListAsync(query)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    private static async Task<string[]> MarkedAsync(HttpClient client) =>
        [.. (await client.ListAsync()).Where(recipe => recipe.BreaksRules).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task ExtraRules_AnyMemberReadsThem_WithNoDislikes()
    {
        var asBas = await ExtraOfAsync(_bas, _home);

        Assert.Equal(Allergens.Peanuts, asBas.AvoidAllergens);
        Assert.Equal(["gehakt"], asBas.AvoidIngredients.Select(ingredient => ingredient.NameNl));
        Assert.Null(asBas.Diet);
        Assert.Empty(asBas.DislikeIngredients);
    }

    [Fact]
    public async Task ExtraRules_SavedByAMemberWhoCannotSeeAnIngredient_KeepTheRuleOnIt()
    {
        var hidden = await AddHiddenIngredientsAsync(1);
        await SaveExtraAsync(_bas, _home, new GroupFoodRulesSave(null, Allergens.Peanuts, [_mince, .. hidden]));
        Assert.Equal(["gehakt"], (await ExtraOfAsync(_mia, _home)).AvoidIngredients.Select(ingredient => ingredient.NameNl));

        await SaveExtraAsync(_mia, _home, new GroupFoodRulesSave(DietLevel.Vegetarian, Allergens.Eggs, []));

        var asBas = await ExtraOfAsync(_bas, _home);
        Assert.Equal(["hidden 1"], asBas.AvoidIngredients.Select(ingredient => ingredient.NameNl));
        Assert.Equal(Allergens.Eggs, asBas.AvoidAllergens);
        Assert.Equal(DietLevel.Vegetarian, asBas.Diet);
    }

    [Fact]
    public async Task ExtraRules_SavedWithRulesTheMemberCannotSee_CountThemInTheLimit()
    {
        var hidden = await AddHiddenIngredientsAsync(2);
        await SaveExtraAsync(_bas, _home, new GroupFoodRulesSave(null, Allergens.None, hidden));
        var visible = await _app.WithDatabaseAsync(database => database.Ingredients.Where(ingredient => ingredient.LabelsVerified).OrderBy(ingredient => ingredient.Id)
            .Select(ingredient => ingredient.Id).Take(FoodRulesRules.IngredientsMax - 1).ToListAsync(Token));
        Assert.Equal(FoodRulesRules.IngredientsMax - 1, visible.Count);

        var tooMany = await PutExtraAsync(_mia, _home, new GroupFoodRulesSave(null, Allergens.None, [.. visible]));
        var fits = await PutExtraAsync(_mia, _home, new GroupFoodRulesSave(null, Allergens.None, [.. visible.Take(FoodRulesRules.IngredientsMax - 2)]));

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fits.StatusCode);
        Assert.Equal(["hidden 1", "hidden 2"], (await ExtraOfAsync(_bas, _home)).AvoidIngredients.Select(ingredient => ingredient.NameNl).Where(name => name!.StartsWith("hidden", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    // Ingredients that only Bas sees: each is in a draft of Bas and in no published recipe, and its labels are not verified.
    private Task<int[]> AddHiddenIngredientsAsync(int count) =>
        _app.WithDatabaseAsync(async database =>
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var recipe = new Recipe
            {
                AuthorId = _basId,
                Name = "Bas draft",
                NameNormalized = "bas draft",
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1,
            };
            var ingredients = Enumerable.Range(1, count).Select(number => new Ingredient { NameNl = $"hidden {number}", NameNlNormalized = $"hidden {number}", LabelsVerified = false }).ToList();
            recipe.Ingredients.AddRange(ingredients.Select((ingredient, position) => new RecipeIngredient { Ingredient = ingredient, Position = position }));
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return ingredients.Select(ingredient => ingredient.Id).ToArray();
        });

    [Fact]
    public async Task ExtraRules_ANonMember_GetsNotFound_AndChangesNothing()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(GroupPaths.FoodRules(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutExtraAsync(_cleo, _home, new GroupFoodRulesSave(DietLevel.Vegan, Allergens.None, []))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(GroupPaths.FoodRules(9999), Token)).StatusCode);

        var rules = await ExtraOfAsync(_mia, _home);
        Assert.Null(rules.Diet);
        Assert.Equal(Allergens.Peanuts, rules.AvoidAllergens);
    }

    [Fact]
    public async Task ExtraRules_Save_ReplacesTheStoredRules_AndTakesADiet()
    {
        await SaveExtraAsync(_bas, _home, new GroupFoodRulesSave(DietLevel.Vegan, Allergens.Milk | Allergens.Eggs, []));

        var rules = await ExtraOfAsync(_mia, _home);
        Assert.Equal(DietLevel.Vegan, rules.Diet);
        Assert.Equal(Allergens.Milk | Allergens.Eggs, rules.AvoidAllergens);
        Assert.Empty(rules.AvoidIngredients);
        // The other group keeps its own rules.
        Assert.Equal(Allergens.None, (await ExtraOfAsync(_mia, _family)).AvoidAllergens);
    }

    [Theory]
    [InlineData(DietLevel.Fish, Allergens.None, false)]
    [InlineData(null, (Allergens)(1 << 20), false)]
    [InlineData(null, Allergens.None, true)]
    public async Task ExtraRules_ABrokenSave_Gets400_AndKeepsTheStoredRules(DietLevel? diet, Allergens allergens, bool unknownIngredient)
    {
        var response = await PutExtraAsync(_mia, _home, new GroupFoodRulesSave(diet, allergens, unknownIngredient ? [987654] : []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(Allergens.Peanuts, (await ExtraOfAsync(_mia, _home)).AvoidAllergens);
    }

    [Fact]
    public async Task Default_TheFirstGroupACreatorMakesOrAccepts_IsTheirDefault_AndLaterOnesChangeNothing()
    {
        // Mia made Home first, then Family.
        Assert.Equal(_home, (await DefaultOfAsync(_mia)).GroupId);
        // Bas accepted Home and had no default: Home is his default, as for a first group he creates.
        Assert.Equal(_home, (await DefaultOfAsync(_bas)).GroupId);
        // A group Bas creates, and a later accept, do not change the default he has.
        await CreateAsync(_bas, "Bas group");
        Assert.Equal(_home, (await DefaultOfAsync(_bas)).GroupId);
        await GroupKit.JoinAsync(_mia, _bas, _family, _basId, Token);
        Assert.Equal(_home, (await DefaultOfAsync(_bas)).GroupId);
        // The first group Cleo creates is her default.
        var cleoGroup = await CreateAsync(_cleo, "Cleo group");
        Assert.Equal(cleoGroup.Id, (await DefaultOfAsync(_cleo)).GroupId);
    }

    [Fact]
    public async Task Default_APick_IsSaved_AndOnlyMyRulesClearsIt()
    {
        Assert.Equal(HttpStatusCode.OK, (await SetDefaultAsync(_mia, _family)).StatusCode);
        Assert.Equal(_family, (await DefaultOfAsync(_mia)).GroupId);

        Assert.Equal(HttpStatusCode.OK, (await SetDefaultAsync(_mia, null)).StatusCode);
        Assert.Null((await DefaultOfAsync(_mia)).GroupId);
    }

    [Fact]
    public async Task Default_AGroupTheMemberIsNotIn_IsNotFound_AndKeepsTheDefault()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await SetDefaultAsync(_cleo, _home)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetDefaultAsync(_mia, 9999)).StatusCode);

        Assert.Null((await DefaultOfAsync(_cleo)).GroupId);
        Assert.Equal(_home, (await DefaultOfAsync(_mia)).GroupId);
    }

    [Fact]
    public async Task Default_LeavingOrDeletingTheDefaultGroup_SetsOnlyMyRules()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Mine(_home), Token)).StatusCode);
        Assert.Null((await DefaultOfAsync(_mia)).GroupId);

        await SetDefaultAsync(_mia, _family);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Group(_family), Token)).StatusCode);
        Assert.Null((await DefaultOfAsync(_mia)).GroupId);
    }

    [Fact]
    public async Task Default_ARemovedMember_AndADeletedGroup_ClearTheDefaultOfThoseAffected()
    {
        // Bas takes Home as his default and Mia removes him; then Mia deletes Home, her own default.
        await SetDefaultAsync(_bas, _home);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Member(_home, _basId), Token)).StatusCode);
        Assert.Null((await DefaultOfAsync(_bas)).GroupId);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Group(_home), Token)).StatusCode);
        Assert.Null((await DefaultOfAsync(_mia)).GroupId);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Users.CountAsync(user => user.DefaultGroupId == _home, Token)));
    }

    [Fact]
    public async Task Default_AMemberWhoLeavesTheApp_HasNoDefault_AndTheirRulesLeaveTheGroupPart()
    {
        await SetDefaultAsync(_bas, _home);
        Assert.Equal(DietLevel.Vegetarian, (await CheckedOfAsync(_mia)).Group!.Diet);

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Null((await CheckedOfAsync(_mia)).Group!.Diet);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Users.CountAsync(user => user.Id == _basId && user.DefaultGroupId != null, Token)));
    }

    [Fact]
    public async Task Checked_WithADefaultGroup_HoldsMyRulesAndTheGroupPart_WithTheAcceptedPeopleNamed()
    {
        var checkedRules = await CheckedOfAsync(_mia);

        Assert.Equal(Allergens.Gluten, checkedRules.Mine.AvoidAllergens);
        var part = checkedRules.Group!;
        Assert.Equal(_home, part.GroupId);
        Assert.Equal("Home", part.GroupName);
        // B's vegetarian diet and the extra rules; A's own gluten stays in Mine.
        Assert.Equal(DietLevel.Vegetarian, part.Diet);
        Assert.Equal(Allergens.Peanuts, part.AvoidAllergens);
        Assert.Equal(["gehakt"], part.AvoidIngredients.Select(ingredient => ingredient.NameNl));

        // The same rules per person and for the group: B's diet is B's, the allergen and the mince are the group's.
        Assert.Equal(["Bas"], part.People.Select(person => person.Name));
        Assert.Equal(DietLevel.Vegetarian, part.People[0].Diet);
        Assert.Equal(Allergens.Peanuts, part.Extra.AvoidAllergens);
        Assert.Equal(["gehakt"], part.Extra.AvoidIngredients.Select(ingredient => ingredient.NameNl));
        Assert.Empty(part.Invited);
        Assert.Empty(part.NotSharing);

        // Someone who is not in the group is not in the answer.
        var json = await (await _mia.GetAsync(FoodRulePaths.CheckedFoodRules, Token)).Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("Cleo", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Checked_TheStrictestDietWins_AndWithoutADefaultGroupThereIsNoGroupPart()
    {
        await SaveExtraAsync(_mia, _home, new GroupFoodRulesSave(DietLevel.Vegan, Allergens.None, []));
        Assert.Equal(DietLevel.Vegan, (await CheckedOfAsync(_mia)).Group!.Diet);

        await SetDefaultAsync(_mia, null);
        var alone = await CheckedOfAsync(_mia);
        Assert.Null(alone.Group);
        Assert.Equal(Allergens.Gluten, alone.Mine.AvoidAllergens);
        Assert.Equal(alone.Mine, alone.Merged);
    }

    [Fact]
    public async Task Checked_ASameIngredientInTwoPlaces_IsOneRule()
    {
        // Bas avoids mince too, and so does the extra rule of Home.
        await _bas.SetRulesAsync(DietLevel.Vegetarian, avoid: [_mince]);

        Assert.Single((await CheckedOfAsync(_mia)).Group!.AvoidIngredients);
    }

    [Fact]
    public async Task List_WithADefaultGroup_MarksAndFiltersByTheMergedRules()
    {
        // Mince breaks B's diet and Home's rule; bread breaks A's own gluten rule.
        Assert.Equal(["Cleo bread", "Cleo pork"], await MarkedAsync(_mia));
        Assert.Equal(["Bas rice"], await NamesAsync(_mia, "?fits=1"));

        await SetDefaultAsync(_mia, null);

        Assert.Equal(["Cleo bread"], await MarkedAsync(_mia));
        Assert.Equal(["Bas rice", "Cleo pork"], await NamesAsync(_mia, "?fits=1"));
    }

    [Fact]
    public async Task List_AMemberWithNoOwnRules_IsMarkedByTheRulesOfTheirDefaultGroup()
    {
        Assert.Empty(await MarkedAsync(_cleo));

        await GroupKit.JoinAsync(_mia, _cleo, _home, _cleoId, Token);
        await SetDefaultAsync(_cleo, _home);

        // Home's extra rules and B's diet mark the mince; A's gluten marks the bread.
        Assert.Equal(["Cleo bread", "Cleo pork"], await MarkedAsync(_cleo));
    }
}
