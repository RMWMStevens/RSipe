using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>Reading a version and putting it back (docs/features/recipe-history.md).</summary>
public sealed class RecipeHistoryRestoreTests : RecipeHistoryApiBase
{
    // Every field a save holds, set to something a restore has to bring back.
    private static readonly RecipeSave Full = VariationApiKit.Satay(0, VariationApiKit.Vegan()) with
    {
        Description = "Sweet and spicy.",
        Types = RecipeTypes.Dinner | RecipeTypes.Lunch,
        SourceKind = SourceKind.Website,
        SourceName = "Satay Corner",
        SourceLink = "https://example.com/satay",
        Language = "en",
        Seasons = RecipeSeasons.Summer,
        Style = RecipeStyle.Easy,
        Spice = RecipeSpice.Mild,
    };

    private static readonly RecipeSave Other = new(
        "Soup", "Thin.", RecipeTypes.Breakfast, 2, YieldUnit.Pieces, 5, StepLayout.OneList, SourceKind.Product, "Soup mix", "Knorr", null, 0,
        [new RecipeIngredientSave(1m, Unit.Piece, null, "leek", "en", null, null, true)],
        [new RecipeStep("Boil the leek.", null, false)],
        [], "nl", null, null, RecipeSeasons.Winter, null, RecipeStyle.Fancy, RecipeSpice.Hot);

    [Fact]
    public async Task Restore_BringsBackEveryField_AndCanBeUndoneTheSameWay()
    {
        // Read back, as the database gives an amount another scale than the answer of the create.
        var full = await GetAsync(_mia, (await CreateAsync(_mia, Full)).Id);
        NextRound();
        await SaveAsync(full.Id, Other);
        var other = await GetAsync(_mia, full.Id);
        var version = Assert.Single(await HistoryAsync(full.Id));

        // The version reads as the recipe did, and says what differs.
        var read = await RevisionAsync(full.Id, version.Id);
        Assert.Equal((full.Name, other.Version), (read.Recipe.Name, read.Version));
        Assert.Equal(full.Variations.Single().Name, read.Recipe.Variations.Single().Name);
        Assert.Equal(full.Ingredients.Count, read.Diff.Ingredients);
        Assert.True(read.Diff.Fields.HasFlag(RecipeDiffFields.Name | RecipeDiffFields.Seasons | RecipeDiffFields.Source | RecipeDiffFields.Style | RecipeDiffFields.Spice));

        var restored = await RestoreAsync(full.Id, version.Id);

        Assert.Equal(Content(full), Content(restored));
        Assert.Equal(other.Version + 1, restored.Version);

        // Less than three hours after the save before it, and the recipe as it was before the restore is kept all the same.
        var after = await HistoryAsync(full.Id);
        Assert.Equal(2, after.Length);
        Assert.Equal(Content(other), Content(await RestoreAsync(full.Id, after[0].Id)));
    }

    [Fact]
    public async Task Restore_OfAPublishedRecipe_LeavesItPublished()
    {
        var recipe = await CreateAsync(_mia, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, recipe.Id)).StatusCode);
        NextRound();
        await SaveAsync(recipe.Id, Satay() with { Name = "Satay" });

        var restored = await RestoreAsync(recipe.Id, (await HistoryAsync(recipe.Id))[0].Id);

        Assert.False(restored.IsDraft);
        Assert.Equal(recipe.Name, (await GetAsync(_bas, recipe.Id)).Name);
    }

    [Fact]
    public async Task Restore_OfAStaleVersion_Answers409_AndChangesNothing()
    {
        var recipe = await CreateAsync(_mia, Satay());
        NextRound();
        await SaveAsync(recipe.Id, Satay() with { Name = "Satay" });
        var saved = await GetAsync(_mia, recipe.Id);
        var version = Assert.Single(await HistoryAsync(recipe.Id));

        var response = await PostRestoreAsync(_mia, recipe.Id, version.Id, saved.Version - 1);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Content(saved), Content(await GetAsync(_mia, recipe.Id)));
        Assert.Single(await RowsAsync());
    }

    [Fact]
    public async Task Restore_OfAVersionThatBreaksARuleOfToday_IsRefusedWithTheRule_AndTheVersionStaysReadable()
    {
        var recipe = await CreateAsync(_mia, Satay() with { Steps = [] });
        NextRound();
        await SaveAsync(recipe.Id, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, recipe.Id)).StatusCode);
        var version = Assert.Single(await HistoryAsync(recipe.Id));
        var published = await GetAsync(_mia, recipe.Id);

        var errors = await ErrorsAsync(await PostRestoreAsync(_mia, recipe.Id, version.Id, published.Version));

        Assert.Contains("steps", errors.Keys);
        Assert.Empty((await RevisionAsync(recipe.Id, version.Id)).Recipe.Steps);
        Assert.Equal(Content(published), Content(await GetAsync(_mia, recipe.Id)));
        Assert.Single(await RowsAsync());
    }

    // The ingredient of the version is on no recipe any more, so the save can't take it by its id.
    [Fact]
    public async Task Restore_WithAnIngredientThatNoRecipeUsesAnyMore_BringsTheLineBackByItsName()
    {
        var odd = Satay() with { Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "zorbleaf", "en", null, null, false)], Steps = [] };
        var recipe = await CreateAsync(_mia, odd);
        NextRound();
        await SaveAsync(recipe.Id, Satay() with { Steps = [] });

        var restored = await RestoreAsync(recipe.Id, (await HistoryAsync(recipe.Id))[0].Id);

        Assert.Equal("zorbleaf", Assert.Single(restored.Ingredients).Ingredient.NameEn);
    }

    // A version of a recipe that had no language yet takes the name in the language the recipe has now.
    [Fact]
    public async Task Restore_OfAVersionWithoutALanguage_NamesARemovedIngredientInTheRecipesLanguage()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var odd = await _app.AddIngredientAsync("zorbblad", "zorbleaf");
        var line = new RecipeIngredientSave(1m, Unit.Piece, null, "zorbleaf", "en", null, null, false);
        var recipe = await CreateAsync(_mia, Draft("Salad") with { Ingredients = [line] });
        NextRound();
        await SaveAsync(recipe.Id, Draft("Salade") with { Language = "nl" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemoveAsync(odd)).StatusCode);

        var restored = await RestoreAsync(recipe.Id, (await HistoryAsync(recipe.Id))[0].Id);

        Assert.Equal("zorbblad", Assert.Single(restored.Ingredients).Ingredient.NameNl);
    }

    [Fact]
    public async Task Restore_WithAnIngredientTheAdminReplaced_TakesTheReplacement()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var typo = await _app.AddIngredientAsync(null, "lovaje", pluralEn: "lovajes");
        var lovage = await _app.AddIngredientAsync("lavas", "lovage", verified: true);
        var line = new RecipeIngredientSave(1m, Unit.Piece, null, "lovaje", "en", null, null, false);
        var first = Satay() with { Ingredients = [line], Steps = [new RecipeStep("Add the lovajes.", null, false)] };
        var recipe = await CreateAsync(_mia, first);
        NextRound();
        await SaveAsync(recipe.Id, first with { Name = "Soup" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemoveAsync(typo, lovage)).StatusCode);
        var version = Assert.Single(await HistoryAsync(recipe.Id));

        // The version still reads with the name it had, and the replacement alone is no difference.
        var read = await RevisionAsync(recipe.Id, version.Id);
        Assert.Equal("lovaje", Assert.Single(read.Recipe.Ingredients).Ingredient.NameEn);
        Assert.Equal(0, version.Diff.Ingredients);
        Assert.Equal(0, read.Diff.Ingredients);
        Assert.Equal(0, version.Diff.Steps);
        var restored = await RestoreAsync(recipe.Id, version.Id);

        Assert.Equal(lovage, Assert.Single(restored.Ingredients).Ingredient.Id);
        Assert.Equal("Add the lovage.", Assert.Single(restored.Steps).Text);
    }

    // "red zorbion" is only in the variation: it keeps its name, although "zorbion" is in it.
    [Fact]
    public async Task Restore_WithAReplacedWordInsideAVariationIngredient_LeavesThatIngredientsName()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var typo = await _app.AddIngredientAsync(null, "zorbion");
        var right = await _app.AddIngredientAsync(null, "zorbalot", verified: true);
        var variation = new RecipeVariationSave(
            "Red",
            [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "red zorbion", "en", null, null, false))],
            [new RecipeVariationStep("Fry the red zorbion and the zorbion.", null, false, null, 0)]);
        var line = new RecipeIngredientSave(1m, Unit.Piece, null, "zorbion", "en", null, null, false);
        var first = Satay() with { Ingredients = [line], Steps = [new RecipeStep("Chop the zorbion.", null, false)], Variations = [variation] };
        var recipe = await CreateAsync(_mia, first);
        NextRound();
        await SaveAsync(recipe.Id, Satay() with { Steps = [], Variations = [] });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemoveAsync(typo, right)).StatusCode);

        var restored = await RestoreAsync(recipe.Id, Assert.Single(await HistoryAsync(recipe.Id)).Id);

        Assert.Equal("Chop the zorbalot.", Assert.Single(restored.Steps).Text);
        Assert.Equal("Fry the red zorbion and the zorbalot.", Assert.Single(Assert.Single(restored.Variations).Steps).Text);
    }

    [Fact]
    public async Task Restore_ByAnotherMember_OrOfAnothersDraft_IsRefused()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var draft = await CreateAsync(_mia, Satay());
        var published = await CreateAsync(_mia, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, published.Id)).StatusCode);
        NextRound();
        await SaveAsync(draft.Id, Satay() with { Name = "Satay" });
        await SaveAsync(published.Id, Satay() with { Name = "Satay" });
        var ofDraft = Assert.Single(await HistoryAsync(draft.Id)).Id;
        var ofPublished = Assert.Single(await HistoryAsync(published.Id)).Id;

        foreach (var (client, recipe, version, expected) in new[]
        {
            (_bas, draft.Id, ofDraft, HttpStatusCode.NotFound),
            (_bas, published.Id, ofPublished, HttpStatusCode.Forbidden),
            // The admin reaches the versions of a published recipe (AdminRecipeEditApiTests), not those of a draft.
            (admin, draft.Id, ofDraft, HttpStatusCode.NotFound),
            // A version of another recipe is not reached through this one.
            (_mia, draft.Id, ofPublished, HttpStatusCode.NotFound),
        })
        {
            if (client != _mia)
            {
                Assert.Equal(expected, (await client.GetAsync(new Uri(RecipePaths.History(recipe), UriKind.Relative), Token)).StatusCode);
            }
            Assert.Equal(expected, (await client.GetAsync(new Uri(RecipePaths.Revision(recipe, version), UriKind.Relative), Token)).StatusCode);
            Assert.Equal(expected, (await PostRestoreAsync(client, recipe, version, 3)).StatusCode);
        }
    }

    [Fact]
    public async Task Restore_KeepsThePhotosOfNow_AndDropsTheBoxPhotoWithAnotherSource()
    {
        var recipe = await CreateAsync(_mia, Satay() with { SourceKind = SourceKind.Own, SourceName = null, SourceLink = null });
        NextRound();
        await SaveAsync(recipe.Id, PhotoKit.Product());
        var dish = await _mia.AddPhotoAsync(recipe.Id);
        await _mia.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        var restored = await RestoreAsync(recipe.Id, (await HistoryAsync(recipe.Id))[0].Id);

        Assert.Equal((dish.Name, null), (restored.DishPhoto?.Name, restored.BoxPhoto?.Name));
    }
}
