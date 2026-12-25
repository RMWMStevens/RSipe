using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Who's eating, through the API. A (Mia), B (Bas), C (Cleo), D (Dirk). Group "Home" is A and B, with C invited; group
// "Friends" is A and C; D is in neither. B avoids milk and dislikes mushrooms; C is vegetarian and does not share;
// Home's extra rules avoid gluten.
public sealed class EatingApiTests : IAsyncLifetime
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
    private int _dirkId;
    private int _home;
    private int _friends;
    private int _mushrooms;
    private int _chicken;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));

        await _app.ClearSwapsAsync();
        await _app.LabelAsync("champignons", DietLevel.Vegan, Allergens.None);
        await _app.LabelAsync("melk", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("kipfilet", DietLevel.Meat, Allergens.None);
        await _app.LabelAsync("bloem", DietLevel.Vegan, Allergens.Gluten);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        _mushrooms = await _app.IngredientIdAsync("champignons");
        _chicken = await _app.IngredientIdAsync("kipfilet");
        await _app.AddRecipeAsync(_basId, "Mushroom rice", "champignons", "rijst");
        await _app.AddRecipeAsync(_basId, "Milk rice", "melk", "rijst");
        await _app.AddRecipeAsync(_basId, "Chicken rice", "kipfilet", "rijst");
        await _app.AddRecipeAsync(_basId, "Flour rice", "bloem", "rijst");
        await _app.AddRecipeAsync(_basId, "Plain rice", "rijst");

        await _bas.SetRulesAsync(allergens: Allergens.Milk, dislike: [_mushrooms]);
        await _cleo.SetRulesAsync(DietLevel.Vegetarian, dislike: [_chicken]);
        await ShareAsync(_cleo, false, DietLevel.Vegetarian, _chicken);

        _home = await CreateAsync("Home");
        await GroupKit.JoinAsync(_mia, _bas, _home, _basId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _home, _cleoId, Token)).StatusCode);
        _friends = await CreateAsync("Friends");
        await GroupKit.JoinAsync(_mia, _cleo, _friends, _cleoId, Token);
        Assert.Equal(HttpStatusCode.OK, (await _mia.PutAsJsonAsync(GroupPaths.FoodRules(_home), new GroupFoodRulesSave(null, Allergens.Gluten, []), RSipeJsonContext.Default.GroupFoodRulesSave, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task List_TheOpenedVariation_IsPickedForTheRulesOfThePeopleEating()
    {
        var milk = await _app.IngredientIdAsync("melk");
        await _app.WithDatabaseAsync(async database =>
        {
            var recipe = database.Recipes.Single(row => row.Name == "Milk rice").Id;
            var line = database.Set<RecipeIngredient>().Single(row => row.RecipeId == recipe && row.IngredientId == milk).Position;
            database.Set<Variation>().Add(new Variation
            {
                RecipeId = recipe,
                Name = "Dairy free",
                Code = VariationCode.DairyFree,
                Changes = [new VariationChange { Kind = VariationChangeKind.LeaveOut, FromLine = line }],
            });
            return await database.SaveChangesAsync(Token);
        });

        var withBas = (await _mia.ListAsync("?eating=u" + _basId)).Single(recipe => recipe.Name == "Milk rice");
        var alone = (await _mia.ListAsync("?eating=me")).Single(recipe => recipe.Name == "Milk rice");

        Assert.Equal((true, true), (withBas.BreaksRules, withBas.FitsWithVariation));
        Assert.Equal((false, false), (alone.BreaksRules, alone.FitsWithVariation));
        Assert.Contains("Milk rice", await FittingAsync("u" + _basId));
    }

    private async Task<int> CreateAsync(string name) =>
        (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;

    private static async Task ShareAsync(HttpClient client, bool share, DietLevel? diet, int dislike) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PutRulesAsync(new FoodRulesSave(diet, Allergens.None, [], [dislike], share))).StatusCode);

    private async Task<CheckedFoodRules> CheckedAsync(string eating) =>
        (await _mia.GetFromJsonAsync(FoodRulePaths.CheckedFoodRules + "?eating=" + eating, RSipeJsonContext.Default.CheckedFoodRules, Token))!;

    private async Task<string[]> FittingAsync(string eating) =>
        [.. (await _mia.ListAsync("?fits=1&eating=" + eating)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task Checked_AGroupPick_GivesItsExtraRulesAndTheSharers()
    {
        var group = (await CheckedAsync("g" + _home)).Group!;

        Assert.Equal(Allergens.Milk | Allergens.Gluten, group.AvoidAllergens);
        var bas = Assert.Single(group.People);
        Assert.Equal([_mushrooms], bas.DislikeIngredients.Select(ingredient => ingredient.Id));
        Assert.Equal(["Cleo"], group.Invited);
    }

    [Fact]
    public async Task Checked_APeoplePick_GivesOnlyThoseWhoShare_AndNoExtraRules()
    {
        var group = (await CheckedAsync($"u{_basId},{_cleoId}")).Group!;

        Assert.Equal(0, group.GroupId);
        Assert.Equal(Allergens.Milk, group.AvoidAllergens);
        Assert.Null(group.Diet);
        Assert.Equal(["Bas"], group.People.Select(person => person.Name));
        Assert.Equal(["Cleo"], group.NotSharing);
        // Cleo does not share: no rule and no dislike of Cleo's is anywhere in the answer.
        Assert.DoesNotContain(group.People.SelectMany(person => person.DislikeIngredients), ingredient => ingredient.Id == _chicken);
    }

    [Fact]
    public async Task Checked_OnlyMe_HasNoGroupPart() => Assert.Null((await CheckedAsync("me")).Group);

    [Fact]
    public async Task CheckedAndList_APickThatIsNotMine_AreNotFoundAsAnUnknownId()
    {
        var dirk = _app.ClientWithSession(await _app.SignInAsync(Dirk));

        foreach (var eating in new[] { "g999", "g" + _home, "u999", "u" + _basId })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await dirk.GetAsync(FoodRulePaths.CheckedFoodRules + "?eating=" + eating, Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await dirk.GetAsync(RecipePaths.Recipes + "?eating=" + eating, Token)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync($"{FoodRulePaths.CheckedFoodRules}?eating=u{_basId},{_dirkId}", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.GetAsync(RecipePaths.Recipes + "?eating=x", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.GetAsync(FoodRulePaths.CheckedFoodRules + "?eating=x", Token)).StatusCode);
    }

    [Fact]
    public async Task List_TheFitsFilterAndTheMark_FollowThePick()
    {
        // No pick: the default group, Home.
        Assert.Equal(await FittingAsync("g" + _home), (await _mia.ListAsync("?fits=1")).Select(recipe => recipe.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["Chicken rice", "Mushroom rice", "Plain rice"], await FittingAsync("g" + _home));
        Assert.Equal(["Chicken rice", "Flour rice", "Mushroom rice", "Plain rice"], await FittingAsync("u" + _basId));
        Assert.Equal(["Chicken rice", "Flour rice", "Milk rice", "Mushroom rice", "Plain rice"], await FittingAsync("me"));
        Assert.True((await _mia.ListAsync("?eating=u" + _basId)).Single(recipe => recipe.Name == "Milk rice").BreaksRules);
        Assert.False((await _mia.ListAsync("?eating=me")).Single(recipe => recipe.Name == "Milk rice").BreaksRules);
    }

    [Fact]
    public async Task List_CountsTheDislikesOfThePickedWhoShare_AndMine()
    {
        async Task<int> CountAsync(string eating, string name) => (await _mia.ListAsync("?eating=" + eating)).Single(recipe => recipe.Name == name).Dislikes;

        Assert.Equal(1, await CountAsync("u" + _basId, "Mushroom rice"));
        Assert.Equal(0, await CountAsync("me", "Mushroom rice"));
        // Cleo does not share.
        Assert.Equal(0, await CountAsync("g" + _friends, "Chicken rice"));

        await _mia.SetRulesAsync(dislike: [_mushrooms]);

        Assert.Equal(2, await CountAsync("u" + _basId, "Mushroom rice"));
        Assert.Equal(1, await CountAsync("me", "Mushroom rice"));
    }

    [Fact]
    public async Task GroupPeopleRules_ShowTheDislikesOfSharersOnly()
    {
        var home = (await _mia.GetFromJsonAsync(GroupPaths.PeopleFoodRules(_home), RSipeJsonContext.Default.GroupFoodRulePart, Token))!;
        var friends = (await _mia.GetFromJsonAsync(GroupPaths.PeopleFoodRules(_friends), RSipeJsonContext.Default.GroupFoodRulePart, Token))!;

        Assert.Equal([_mushrooms], Assert.Single(home.People).DislikeIngredients.Select(ingredient => ingredient.Id));
        Assert.Empty(friends.People);
    }
}
