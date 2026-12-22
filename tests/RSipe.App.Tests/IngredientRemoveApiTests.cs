using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// DELETE /api/v1/admin/ingredients/{id}: an ingredient nothing uses goes; one in use is replaced everywhere, and the authors are told.
public sealed class IngredientRemoveApiTests : IAsyncLifetime
{
    private const string BoEmail = "bo@example.com";
    private const string CyEmail = "cy@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _bo = null!;
    private HttpClient _cy = null!;
    private HttpClient _admin = null!;
    private int _boId;
    private int _cyId;
    private int _goneId;

    // "lovaje" is a typo of "lovage": the typed ingredient, and the checked one that takes its place.
    private int _typo;
    private int _lovage;
    private int _rice;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _boId = await _app.AddMemberAsync("Bo", BoEmail);
        _cyId = await _app.AddMemberAsync("Cy", CyEmail);
        _goneId = await _app.AddMemberAsync("Gone", "gone@example.com");
        await InDatabaseAsync(async database =>
        {
            (await database.Users.SingleAsync(user => user.Id == _goneId, Token)).LeftAt = DateTime.UtcNow;
            await database.SaveChangesAsync(Token);
            return 0;
        });
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _cy = _app.ClientWithSession(await _app.SignInAsync(CyEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        _typo = await _app.AddIngredientAsync(null, "lovaje", pluralEn: "lovajes");
        _lovage = await _app.AddIngredientAsync("lavas", "lovage", pluralEn: "lovages", verified: true);
        _rice = await _app.IngredientIdAsync("rijst");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<T> InDatabaseAsync<T>(Func<RSipeDbContext, Task<T>> work) => _app.WithDatabaseAsync(work);

    private static RecipeSave DraftWith(string name, RecipeIngredientSave line) =>
        RecipeApiKit.Draft(name) with { Ingredients = [line] };

    [Fact]
    public async Task Remove_AnIngredientNothingUses_DeletesTheRow_AndKeepsItsNames()
    {
        var response = await _admin.RemoveAsync(_typo);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await InDatabaseAsync(async database =>
        {
            Assert.False(await database.Ingredients.AnyAsync(row => row.Id == _typo, Token));
            var kept = await database.RemovedIngredients.SingleAsync(row => row.OldId == _typo, Token);
            Assert.Equal(("lovaje", null), (kept.NameEnNormalized, kept.ReplacedById));
            return 0;
        });
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.RemoveAsync(_typo)).StatusCode);
    }

    [Fact]
    public async Task Remove_AnIngredientInUse_NeedsAReplacement_AndChangesNothingWithout()
    {
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);

        var missing = await _admin.RemoveAsync(_typo);
        var unknown = await _admin.RemoveAsync(_typo, 999999);
        var itself = await _admin.RemoveAsync(_typo, _typo);

        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(missing))["replaceWith"]);
        Assert.Equal(["UnknownValue"], (await RecipeApiKit.ErrorsAsync(unknown))["replaceWith"]);
        Assert.Equal(["UnknownValue"], (await RecipeApiKit.ErrorsAsync(itself))["replaceWith"]);
        Assert.True(await InDatabaseAsync(database => database.Ingredients.AnyAsync(row => row.Id == _typo, Token)));
        Assert.Equal(0, await InDatabaseAsync(database => database.RemovedIngredients.CountAsync(Token)));
    }

    [Fact]
    public async Task Remove_InUse_MovesEveryLineAndChange_RewritesTheSteps_AndRaisesTheStampNotTheVersion()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje.", "Boil the rijst."], language: "en");
        await _app.AddVariationUsingAsync(recipe, _typo, "Add the lovajes.");
        var contribution = await _app.AddContributionAsync(recipe, _cyId, _rice, _typo, "Chop the lovaje.", "Squash the lovaje.");
        await InDatabaseAsync(async database =>
        {
            // A contributed change that leaves the old ingredient out names it in the "was" column only.
            database.Set<ContributionChange>().Add(new ContributionChange { ContributionId = contribution, Position = 1, Kind = VariationChangeKind.LeaveOut, FromLine = 1, WasIngredientId = _typo });
            await database.SaveChangesAsync(Token);
            return 0;
        });
        var other = await _app.AddRecipeUsingAsync(_boId, "Rice", _rice, ["Boil the lovaje."]);

        var response = await _admin.RemoveAsync(_typo, _lovage);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await InDatabaseAsync(async database =>
        {
            Assert.False(await database.Ingredients.AnyAsync(row => row.Id == _typo, Token));
            Assert.Equal([_lovage], await database.Set<RecipeIngredient>().Where(line => line.RecipeId == recipe).Select(line => line.IngredientId).ToListAsync(Token));
            Assert.Equal([_lovage], await database.Set<VariationChange>().Select(change => change.IngredientId!.Value).ToListAsync(Token));
            var changes = await database.Set<ContributionChange>().OrderBy(change => change.Position).ToListAsync(Token);
            Assert.Equal(
                new (int?, int?)[] { (_lovage, _rice), (null, _lovage) },
                changes.Select(change => (change.IngredientId, change.WasIngredientId)));

            var soup = await database.Recipes.AsNoTracking().Include(r => r.Steps).Include(r => r.Variations).ThenInclude(v => v.Steps)
                .Include(r => r.Contributions).ThenInclude(c => c.Steps).SingleAsync(r => r.Id == recipe, Token);
            Assert.Equal(["Chop the lovage.", "Boil the rijst."], soup.Steps.OrderBy(s => s.Position).Select(s => s.Text));
            Assert.Equal("Add the lovages.", soup.Variations.Single().Steps.Single().Text);
            var step = soup.Contributions.Single().Steps.Single();
            Assert.Equal(("Squash the lovage.", "Chop the lovage."), (step.Text, step.WasText));
            Assert.Equal((3, 6, null), (soup.Version, soup.ContentStamp, soup.TranslatedVersion));
            var untouched = await database.Recipes.AsNoTracking().Include(r => r.Steps).SingleAsync(r => r.Id == other, Token);
            Assert.Equal(("Boil the lovaje.", 5), (untouched.Steps.Single().Text, untouched.ContentStamp));
            return 0;
        });
    }

    [Fact]
    public async Task Remove_InUse_MovesFoodRulesGroupRulesAndTicks_AndKeepsTheRowTheReplacementHas()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await InDatabaseAsync(async database =>
        {
            database.FoodRules.AddRange(
                new FoodRule { UserId = _boId, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _typo },
                new FoodRule { UserId = _cyId, Kind = FoodRuleKind.DislikeIngredient, IngredientId = _typo },
                new FoodRule { UserId = _cyId, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _lovage });
            var one = new Group { Name = "One", CreatedAt = DateTime.UtcNow };
            var two = new Group { Name = "Two", CreatedAt = DateTime.UtcNow };
            database.Groups.AddRange(one, two);
            await database.SaveChangesAsync(Token);
            database.GroupFoodRules.AddRange(
                new GroupFoodRule { GroupId = one.Id, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _typo },
                new GroupFoodRule { GroupId = two.Id, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _typo },
                new GroupFoodRule { GroupId = two.Id, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _lovage });
            var meals = new[] { 1, 2 }.Select(day => new PlannedMeal
            {
                OwnerId = _boId,
                RecipeId = recipe,
                Day = new DateOnly(2026, 12, day),
                Days = 1,
                People = 2,
                Servings = 2,
                CreatedAt = DateTime.UtcNow,
            }).ToList();
            database.PlannedMeals.AddRange(meals);
            await database.SaveChangesAsync(Token);
            database.PlannedMealFrozen.AddRange(
                new PlannedMealFrozen { MealId = meals[0].Id, IngredientId = _typo },
                new PlannedMealFrozen { MealId = meals[1].Id, IngredientId = _typo },
                new PlannedMealFrozen { MealId = meals[1].Id, IngredientId = _lovage });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var response = await _admin.RemoveAsync(_typo, _lovage);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await InDatabaseAsync(async database =>
        {
            Assert.Equal(
                [(_boId, _lovage), (_cyId, _lovage)],
                (await database.FoodRules.OrderBy(rule => rule.UserId).ToListAsync(Token)).Select(rule => (rule.UserId, rule.IngredientId!.Value)));
            // Cy keeps the rule that was on the replacement already (an avoid, not the dislike that came with the old one).
            Assert.Equal(FoodRuleKind.AvoidIngredient, (await database.FoodRules.SingleAsync(rule => rule.UserId == _cyId, Token)).Kind);
            Assert.Equal(2, await database.GroupFoodRules.CountAsync(Token));
            Assert.All(await database.GroupFoodRules.ToListAsync(Token), rule => Assert.Equal(_lovage, rule.IngredientId));
            Assert.Equal(2, await database.PlannedMealFrozen.CountAsync(Token));
            Assert.All(await database.PlannedMealFrozen.ToListAsync(Token), tick => Assert.Equal(_lovage, tick.IngredientId));
            return 0;
        });
    }

    [Fact]
    public async Task Remove_InUse_MovesSwaps_DropsDuplicatesAndSelfSwaps_AndCountsPositionsAgain()
    {
        var pasta = await _app.IngredientIdAsync("spaghetti");
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await InDatabaseAsync(async database =>
        {
            await database.IngredientSwaps.ExecuteDeleteAsync(Token);
            database.IngredientSwaps.AddRange(
                new IngredientSwap { FromIngredientId = _typo, ToIngredientId = _rice, Factor = 1, Position = 0 },
                new IngredientSwap { FromIngredientId = _typo, ToIngredientId = pasta, Factor = 2, Position = 1 },
                new IngredientSwap { FromIngredientId = _rice, ToIngredientId = _typo, Factor = 3, Position = 0 },
                new IngredientSwap { FromIngredientId = _lovage, ToIngredientId = _typo, Factor = 4, Position = 0 },
                new IngredientSwap { FromIngredientId = _lovage, ToIngredientId = _rice, Factor = 5, Position = 1 });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var response = await _admin.RemoveAsync(_typo, _lovage);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var swaps = await InDatabaseAsync(database => database.IngredientSwaps.AsNoTracking().OrderBy(swap => swap.FromIngredientId).ThenBy(swap => swap.Position).ToListAsync(Token));
        Assert.Equal(
            new (int, int, decimal, int)[] { (_rice, _lovage, 3, 0), (_lovage, _rice, 5, 0), (_lovage, pasta, 2, 1) }.OrderBy(swap => swap.Item1).ThenBy(swap => swap.Item4),
            swaps.Select(swap => (swap.FromIngredientId, swap.ToIngredientId, swap.Factor, swap.Position)));
    }

    [Fact]
    public async Task Remove_InUse_WithAnUncheckedReplacement_DropsTheSwaps()
    {
        var unchecked_ = await _app.AddIngredientAsync(null, "lovach");
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await InDatabaseAsync(async database =>
        {
            database.IngredientSwaps.Add(new IngredientSwap { FromIngredientId = _typo, ToIngredientId = _rice, Factor = 1, Position = 0 });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var response = await _admin.RemoveAsync(_typo, unchecked_);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await InDatabaseAsync(database => database.IngredientSwaps.AnyAsync(swap => swap.FromIngredientId == unchecked_ || swap.ToIngredientId == unchecked_, Token)));
    }

    [Fact]
    public async Task Remove_InUse_TellsEachAuthorOnce_AndNoOneElse()
    {
        var soup = await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."], language: "en");
        var draft = await _app.AddRecipeUsingAsync(_boId, "Draft", _typo, ["Chop the lovaje."], published: false, language: "nl");
        var old = await _app.AddRecipeUsingAsync(_goneId, "Old", _typo, ["Chop the lovaje."]);
        var contribution = await _app.AddContributionAsync(soup, _cyId, _rice, _typo, "Chop the lovaje.", "Squash the lovaje.");

        await _admin.RemoveAsync(_typo, _lovage);

        var boSoup = await VariationApiKit.GetAsync(_bo, soup);
        Assert.Equal([new IngredientReplaced("lovaje", "lovage", null)], boSoup.ReplacedIngredients);
        Assert.Equal([new IngredientReplaced("lovaje", "lavas", null)], (await VariationApiKit.GetAsync(_bo, draft)).ReplacedIngredients);
        Assert.Equal([new IngredientReplaced("lovaje", "lovage", contribution)], (await VariationApiKit.GetAsync(_cy, soup)).ReplacedIngredients);
        Assert.Null((await VariationApiKit.GetAsync(_admin, soup)).ReplacedIngredients);
        Assert.Equal(3, await InDatabaseAsync(database => database.IngredientReplacements.CountAsync(Token)));
        Assert.False(await InDatabaseAsync(database => database.IngredientReplacements.AnyAsync(note => note.RecipeId == old || note.UserId == _goneId, Token)));
    }

    [Fact]
    public async Task CloseNote_RemovesOnlyTheCallersNotes_ForThatRecipe()
    {
        var soup = await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await _app.AddContributionAsync(soup, _cyId, _rice, _typo, "Chop the lovaje.", "Squash the lovaje.");
        await _admin.RemoveAsync(_typo, _lovage);

        var response = await _bo.DeleteAsync(new Uri(RecipePaths.Replaced(soup), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await VariationApiKit.GetAsync(_bo, soup)).ReplacedIngredients);
        Assert.NotNull((await VariationApiKit.GetAsync(_cy, soup)).ReplacedIngredients);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(new Uri(RecipePaths.Replaced(soup), UriKind.Relative), Token)).StatusCode);
        Assert.NotNull((await VariationApiKit.GetAsync(_cy, soup)).ReplacedIngredients);
    }

    [Fact]
    public async Task Save_StillNamingTheRemovedId_UsesTheReplacement_AlsoAfterAChain()
    {
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await _admin.RemoveAsync(_typo, _lovage);
        var line = new RecipeIngredientSave(1m, Unit.Piece, _typo, null, null, null, null, false);

        var first = await RecipeApiKit.CreateAsync(_bo, DraftWith("Stew", line));
        Assert.Equal(_lovage, first.Ingredients.Single().Ingredient.Id);

        var herb = await _app.IngredientIdAsync("peterselie");
        await _admin.RemoveAsync(_lovage, herb);
        var second = await RecipeApiKit.CreateAsync(_bo, DraftWith("Stew two", line));

        Assert.Equal(herb, second.Ingredients.Single().Ingredient.Id);
    }

    [Fact]
    public async Task Save_AgainTypingARemovedName_UsesTheReplacement_AndMakesNoNewIngredient()
    {
        await _admin.RemoveAsync(_typo);
        await InDatabaseAsync(async database =>
        {
            (await database.RemovedIngredients.SingleAsync(Token)).ReplacedById = _lovage;
            await database.SaveChangesAsync(Token);
            return 0;
        });
        var before = await InDatabaseAsync(database => database.Ingredients.CountAsync(Token));

        var saved = await RecipeApiKit.CreateAsync(_bo, DraftWith("Stew", new RecipeIngredientSave(1m, Unit.Piece, null, "  Lovaje ", "en", null, null, false)));

        Assert.Equal(_lovage, saved.Ingredients.Single().Ingredient.Id);
        Assert.Equal(before, await InDatabaseAsync(database => database.Ingredients.CountAsync(Token)));
    }

    [Fact]
    public async Task Remove_AnIngredientARemovedNamePointsTo_NeedsAReplacementToo()
    {
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await _admin.RemoveAsync(_typo, _lovage);
        var recipe = await _app.WithDatabaseAsync(database => database.Recipes.Select(r => r.Id).SingleAsync(Token));
        await InDatabaseAsync(async database =>
        {
            await database.Set<RecipeIngredient>().Where(line => line.RecipeId == recipe).ExecuteDeleteAsync(Token);
            return 0;
        });

        var response = await _admin.RemoveAsync(_lovage);

        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(response))["replaceWith"]);
    }

    [Fact]
    public async Task Add_ANameOfARemovedIngredient_TakesTheNameBackFromItsRecord()
    {
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await _admin.RemoveAsync(_typo, _lovage);

        var response = await _admin.AddAsync(IngredientAdminKit.Save(nameEn: "Lovaje"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var added = await IngredientAdminKit.ReadAsync(response);
        var saved = await RecipeApiKit.CreateAsync(_bo, DraftWith("Stew", new RecipeIngredientSave(1m, Unit.Piece, null, "lovaje", "en", null, null, false)));
        Assert.Equal(added.Id, saved.Ingredients.Single().Ingredient.Id);
        var record = await InDatabaseAsync(database => database.RemovedIngredients.SingleAsync(row => row.OldId == _typo, Token));
        Assert.Equal((null, _lovage), (record.NameEnNormalized, record.ReplacedById));
    }

    [Fact]
    public async Task Change_ToANameOfARemovedIngredient_TakesTheNameBackFromItsRecord()
    {
        await _app.AddRecipeUsingAsync(_boId, "Soup", _typo, ["Chop the lovaje."]);
        await _admin.RemoveAsync(_typo, _lovage);
        var goutweed = await _app.AddIngredientAsync("zevenblad", "goutweed", verified: true);

        var response = await _admin.ChangeAsync(goutweed, IngredientAdminKit.Save(nameNl: "zevenblad", nameEn: "Lovaje"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var record = await InDatabaseAsync(database => database.RemovedIngredients.SingleAsync(row => row.OldId == _typo, Token));
        Assert.Equal((null, _lovage), (record.NameEnNormalized, record.ReplacedById));
    }

    [Fact]
    public async Task Remove_InUse_ANameBothSlotsHave_GivesEachRecipeTheWordOfItsOwnLanguage()
    {
        var old = await _app.AddIngredientAsync("kardoen", "kardoen");
        var yarrow = await _app.AddIngredientAsync("duizendblad", "yarrow", verified: true);
        var english = await _app.AddRecipeUsingAsync(_boId, "Steam", old, ["Steam the kardoen."], language: "en");
        var dutch = await _app.AddRecipeUsingAsync(_boId, "Stoom", old, ["Stoom de kardoen."], language: "nl");

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.RemoveAsync(old, yarrow)).StatusCode);

        var steps = await InDatabaseAsync(database => database.Set<Step>().ToDictionaryAsync(step => step.RecipeId, step => step.Text, Token));
        Assert.Equal(("Steam the yarrow.", "Stoom de duizendblad."), (steps[english], steps[dutch]));
    }

    [Fact]
    public async Task Remove_InUse_ANameBothSlotsHave_ASwapInAContributionTakesTheContributionsLanguage()
    {
        var old = await _app.AddIngredientAsync("kardoen", "kardoen");
        var yarrow = await _app.AddIngredientAsync("duizendblad", "yarrow", verified: true);
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Steam", old, ["Steam the kardoen."], language: "en");
        var contribution = await _app.AddContributionAsync(recipe, _cyId, _rice, old, "Steam the kardoen.", "Stoom de kardoen.");
        await InDatabaseAsync(async database =>
        {
            (await database.Contributions.SingleAsync(c => c.Id == contribution, Token)).Language = "nl";
            await database.SaveChangesAsync(Token);
            return 0;
        });

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.RemoveAsync(old, yarrow)).StatusCode);

        var step = await InDatabaseAsync(database => database.Set<ContributionStep>().SingleAsync(Token));
        Assert.Equal(("Stoom de duizendblad.", "Steam the yarrow."), (step.Text, step.WasText));
    }

    [Fact]
    public async Task Save_OfAPublishedRecipe_WithTheRemovedNameInAVariationStep_UsesTheReplacementInTheStep()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _lovage, ["Chop the lovage."], language: "en");
        await _admin.RemoveAsync(_typo, _lovage);
        var extra = new RecipeVariationSave(
            "Extra",
            [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(100m, Unit.Gram, _typo, null, null, null, null, false))],
            [new RecipeVariationStep("Add the lovaje.", null, false, null, 0)],
            VariationCode.Other);
        var save = RecipeApiKit.Satay(version: 3) with
        {
            Ingredients = [new RecipeIngredientSave(400m, Unit.Gram, _lovage, null, null, null, null, false)],
            Steps = [new RecipeStep("Chop the lovage.", null, false)],
            Variations = [extra],
        };

        var response = await RecipeApiKit.PutAsync(_bo, recipe, save);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var step = await InDatabaseAsync(database => database.Set<VariationStep>().Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Add the lovage.", step);
    }

    [Fact]
    public async Task Save_OfAContributedVariation_WithTheRemovedNameInAStep_UsesTheReplacementInTheStep()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _rice, ["Boil the rijst."], language: "en");
        await _admin.RemoveAsync(_typo, _lovage);
        var save = new ContributedVariationSave(
            3,
            "Mine",
            [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(100m, Unit.Gram, _typo, null, null, null, null, false))],
            [new RecipeVariationStep("Add the lovaje.", null, false, null, 0)]);

        var response = await _cy.PostAsync(RecipePaths.Variations(recipe), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var step = await InDatabaseAsync(database => database.Set<ContributionStep>().Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Add the lovage.", step);
    }

    [Fact]
    public async Task Save_OfAPublishedRecipe_WithTheRemovedNameInAStep_UsesTheReplacementInTheStep()
    {
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", _lovage, ["Chop the lovage."], language: "en");
        await _admin.RemoveAsync(_typo, _lovage);
        var save = RecipeApiKit.Satay(version: 3) with
        {
            Ingredients = [new RecipeIngredientSave(400m, Unit.Gram, _typo, null, null, null, null, false)],
            Steps = [new RecipeStep("Chop the lovaje.", null, false)],
        };

        var response = await RecipeApiKit.PutAsync(_bo, recipe, save);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var step = await InDatabaseAsync(database => database.Set<Step>().Where(s => s.RecipeId == recipe).Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Chop the lovage.", step);
    }
}
