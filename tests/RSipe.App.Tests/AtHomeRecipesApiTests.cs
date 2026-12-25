using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

/// <summary>The recipes that use the At home list (R13), the days its items are planned on (R18) and a new meal's freezer ticks (R16).</summary>
public sealed class AtHomeRecipesApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _cleo = null!;
    private int _group;
    private int _salmon;
    private int _spinach;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", "mia@example.com");
        await _app.AddMemberAsync("Cleo", "cleo@example.com");
        _mia = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _cleo = _app.ClientWithSession(await _app.SignInAsync("cleo@example.com"));
        _group = await CreateGroupAsync(_mia, "Home");
        _salmon = await _app.IngredientIdAsync("zalmfilet");
        _spinach = await _app.IngredientIdAsync("spinazie");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<AtHomeItem> AddAsync(AtHomeAddRequest request, HttpClient? member = null)
    {
        var response = await (member ?? _mia).PostAsJsonAsync(AtHomePaths.Items, request, RSipeJsonContext.Default.AtHomeAddRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
    }

    private Task<AtHomeItem> AddSalmonAsync() => AddAsync(new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true));

    private Task<AtHomeItem> AddSpinachAsync() => AddAsync(new AtHomeAddRequest(_spinach, null, 400, Unit.Gram, false));

    private static async Task<RecipeDetails> RecipeAsync(HttpClient author, string name, bool published, params string[] ingredients)
    {
        var save = new RecipeSave(name, null, RecipeTypes.Dinner, 2, YieldUnit.People, 20, StepLayout.OneList, SourceKind.Own, null, null, null, 0,
            [.. ingredients.Select(ingredient => new RecipeIngredientSave(200, Unit.Gram, null, ingredient, "nl", null, null, false))],
            // The step names every line: a publish refuses an ingredient no step covers.
            [new RecipeStep($"Cook the {string.Join(" with ", ingredients)}.", 10, false)]);
        var recipe = await RecipeApiKit.CreateAsync(author, save);
        if (published)
        {
            Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PublishAsync(author, recipe.Id)).StatusCode);
        }

        return recipe;
    }

    private async Task<AtHomeRecipes> RecipesAsync(string query = "") =>
        (await _mia.GetFromJsonAsync(AtHomePaths.Recipes + query, RSipeJsonContext.Default.AtHomeRecipes, Token))!;

    private async Task<AtHomePlanned[]> PlannedAsync(HttpClient? member = null) =>
        (await (member ?? _mia).GetFromJsonAsync(AtHomePaths.Planned, RSipeJsonContext.Default.AtHomePlannedArray, Token))!;

    [Fact]
    public async Task Recipes_StartScreenFirst_MostItemsThenNewest_WithoutDrafts()
    {
        await AddSalmonAsync();
        await AddSpinachAsync();
        var rice = await RecipeAsync(_mia, "Salmon rice", published: false, "zalmfilet");
        await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");
        await RecipeAsync(_mia, "Salmon pasta", published: true, "zalmfilet", "spinazie");
        await RecipeAsync(_mia, "Salmon draft", published: false, "zalmfilet", "spinazie");
        await RecipeAsync(_mia, "Onion soup", published: true, "ui");
        await RecipeAsync(_cleo, "Cleo's salmon", published: true, "zalmfilet");
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PublishAsync(_mia, rice.Id)).StatusCode);

        var found = await RecipesAsync();

        Assert.Equal(["Salmon pasta", "Salmon rice", "Salmon soup"], found.Mine.Select(recipe => recipe.Recipe.Name));
        Assert.Equal(new[] { _salmon, _spinach }.Order(), found.Mine[0].Uses.Select(ingredient => ingredient.Id).Order());
        Assert.Equal("Cleo's salmon", Assert.Single(found.Others).Recipe.Name);
    }

    [Fact]
    public async Task Recipes_AreAtMostTenEach()
    {
        await AddSalmonAsync();
        for (var number = 1; number <= AtHomeRules.RecipesMax + 1; number++)
        {
            await RecipeAsync(_mia, $"Salmon {number}", published: true, "zalmfilet");
        }

        Assert.Equal(AtHomeRules.RecipesMax, (await RecipesAsync()).Mine.Length);
    }

    [Fact]
    public async Task Recipes_KeepTheFoodRuleMark_AndRefuseAnotherGroup()
    {
        await AddSalmonAsync();
        await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");
        await _mia.SetRulesAsync(null, Allergens.Fish);

        Assert.True(Assert.Single((await RecipesAsync()).Mine).Recipe.BreaksRules);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.GetAsync(AtHomePaths.Recipes + "?eating=x", Token)).StatusCode);
        var other = await CreateGroupAsync(_cleo, "Other");
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync($"{AtHomePaths.Recipes}?eating=g{other}", Token)).StatusCode);
    }

    [Fact]
    public async Task Recipes_SayThatARecipeFitsWithAVariation_AsTheRecipeListDoes()
    {
        await AddSalmonAsync();
        var soup = await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");
        await _app.WithDatabaseAsync(async database =>
        {
            database.Set<Variation>().Add(new Variation
            {
                RecipeId = soup.Id,
                Name = "Without fish",
                Code = VariationCode.Vegan,
                Changes = [new VariationChange { Kind = VariationChangeKind.LeaveOut, FromLine = 0 }],
            });
            return await database.SaveChangesAsync(Token);
        });
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        var recipe = Assert.Single((await RecipesAsync()).Mine).Recipe;

        Assert.True(recipe.FitsWithVariation);
    }

    [Fact]
    public async Task Recipes_WithNothingAtHome_AreNone()
    {
        await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");

        var found = await RecipesAsync();

        Assert.Empty(found.Mine);
        Assert.Empty(found.Others);
    }

    [Fact]
    public async Task Planned_HoldsTheDaysOfTheGroupsPlan_FromTodayToThirteenDaysOn()
    {
        var salmon = await AddSalmonAsync();
        await AddSpinachAsync();
        var pizza = await AddAsync(new AtHomeAddRequest(null, "Frozen pizza", null, null, false, Count: 2));
        var soup = await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");
        foreach (var day in new[] { Today.AddDays(13), Today.AddDays(2), Today.AddDays(14) })
        {
            await WeekKit.AddAsync(_mia, Request(_group, soup.Id, day));
        }

        // A meal of the member's own plan is not on the list's plan.
        await WeekKit.AddAsync(_mia, Request(null, soup.Id, Today.AddDays(5)));
        var entry = await _mia.PostAsJsonAsync(DayEntryPaths.Entries, new DayEntryRequest(_group, Today.AddDays(1), null, pizza.Id, 1), RSipeJsonContext.Default.DayEntryRequest, Token);
        Assert.Equal(HttpStatusCode.Created, entry.StatusCode);
        // An eaten item and a note with the same text are not planned.
        var today = await _mia.PostAsJsonAsync(DayEntryPaths.Entries, new DayEntryRequest(_group, Today, null, pizza.Id, 1), RSipeJsonContext.Default.DayEntryRequest, Token);
        var eaten = (await today.Content.ReadFromJsonAsync(RSipeJsonContext.Default.DayEntry, Token))!;
        (await _mia.PostAsync(DayEntryPaths.Eaten(eaten.Id), null, Token)).EnsureSuccessStatusCode();
        (await _mia.PostAsJsonAsync(DayEntryPaths.Entries, new DayEntryRequest(_group, Today.AddDays(3), "Frozen pizza", null, null), RSipeJsonContext.Default.DayEntryRequest, Token))
            .EnsureSuccessStatusCode();

        var planned = (await PlannedAsync()).ToDictionary(item => item.ItemId, item => item.Days);

        Assert.Equal([salmon.Id, pizza.Id], planned.Keys.Order());
        Assert.Equal([Today.AddDays(2), Today.AddDays(13)], planned[salmon.Id]);
        Assert.Equal([Today.AddDays(1)], planned[pizza.Id]);
    }

    [Fact]
    public async Task WithoutAGroup_TheOwnList_GivesTheRecipes_AndTheDaysOfOnlyMe()
    {
        var salmon = await AddAsync(new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true), _cleo);
        var soup = await RecipeAsync(_cleo, "Salmon soup", published: true, "zalmfilet");
        await WeekKit.AddAsync(_cleo, Request(null, soup.Id, Today));

        var found = (await _cleo.GetFromJsonAsync(AtHomePaths.Recipes, RSipeJsonContext.Default.AtHomeRecipes, Token))!;
        var planned = Assert.Single(await PlannedAsync(_cleo));

        Assert.Equal("Salmon soup", Assert.Single(found.Mine).Recipe.Name);
        Assert.Equal(salmon.Id, planned.ItemId);
        Assert.Equal([Today], planned.Days);
    }

    // R16: a ticked freezer ingredient of a new meal is stored as a tick set by hand is, and no later change of the list changes it.
    [Fact]
    public async Task Meal_WithAFrozenIngredient_IsNamedForThawing_AndKeepsItsTick()
    {
        var salmon = await AddSalmonAsync();
        var soup = await RecipeAsync(_mia, "Salmon soup", published: true, "zalmfilet");
        var meal = await WeekKit.AddAsync(_mia, Request(_group, soup.Id, Today.AddDays(1), frozen: _salmon));

        var recipes = new Dictionary<int, WeekRecipe> { [soup.Id] = new(soup.Id, soup.Name, true, YieldUnit.People, new Dictionary<int, string> { [_salmon] = "salmon fillet" }) };
        Assert.Equal("salmon fillet", Assert.Single(WeekThaw.ForDay([meal], recipes, Today.AddDays(1))).IngredientName);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AtHomePaths.Item(salmon.Id), Token)).StatusCode);
        Assert.Equal([_salmon], Assert.Single(await WeekKit.ListAsync(_mia, _group)).FrozenIngredientIds);
    }
}
