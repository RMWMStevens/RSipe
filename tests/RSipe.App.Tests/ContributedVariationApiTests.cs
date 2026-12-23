using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>
/// Contributed variations through the API: who may add one, who sees which, and the rules an add breaks.
/// Saving and removing are in <see cref="ContributedVariationSaveApiTests"/>, and what the author's save does to them
/// in <see cref="ContributedVariationRecipeSaveTests"/>.
/// </summary>
public sealed class ContributedVariationApiTests : ContributedVariationApiBase
{
    [Fact]
    public async Task Add_AnotherMember_GivesTheVariationItsNumberAndCredit()
    {
        var recipe = await PublishedSatayAsync();

        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(-added.Id, added.Number);
        Assert.Equal(("Bo", true, true, false), (added.CreatorName, added.IsMine, added.CanManage, added.NeedsUpdate));
        Assert.Equal("Vegan", added.Variation.Name);
        Assert.Equal(VariationCode.Vegan, added.Variation.Code);
        Assert.Equal([0, 3, null], added.Variation.Changes.Select(change => change.FromLine));
        Assert.Equal("tofu", added.Variation.Changes[0].To!.Ingredient.NameEn, ignoreCase: true);
        Assert.Equal(new RecipeVariationStep("Squeeze the lime over the dish.", null, false, null, 1), added.Variation.Steps[1]);
    }

    [Fact]
    public async Task AddSaveAndRemove_RaiseTheContentStamp_AndLeaveTheVersionAlone()
    {
        var recipe = await PublishedSatayAsync();
        async Task<(int Version, int Stamp)> StateAsync()
        {
            var summary = (await _cy.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!.Single(r => r.Id == recipe.Id);
            var details = await GetAsync(_cy, recipe.Id);
            Assert.Equal((summary.Version, summary.ContentStamp), (details.Version, details.ContentStamp));
            return (summary.Version, summary.ContentStamp);
        }

        Assert.Equal((recipe.Version, 0), await StateAsync());
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        Assert.Equal((recipe.Version, 1), await StateAsync());
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(_bo, recipe.Id, added.Id, Vegan(recipe.Version, "Vegan, no lime"))).StatusCode);
        Assert.Equal((recipe.Version, 2), await StateAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _bo.DeleteAsync(RecipePaths.Variation(recipe.Id, added.Id), Token)).StatusCode);
        Assert.Equal((recipe.Version, 3), await StateAsync());
    }

    [Fact]
    public async Task Add_ANewLine_SendsTheCataloguesSectionAndStapleFlag()
    {
        var recipe = await PublishedSatayAsync();
        var save = new ContributedVariationSave(
            recipe.Version,
            "Salty tofu",
            [
                new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram)),
                new(VariationChangeKind.Add, null, Typed("salt", 2m, Unit.Pinch)),
            ],
            [],
            VariationCode.Other);

        var added = await AddedAsync(_bo, recipe.Id, save);

        // As in an author's variation: the seed list's section of each new line, and salt is a staple.
        var lines = added.Variation.Changes.Select(change => change.To!).ToArray();
        Assert.Equal([SupermarketSection.MeatFishVegetarian, SupermarketSection.SoupsSaucesHerbsOil], lines.Select(line => line.ShopSection));
        Assert.Equal([false, true], lines.Select(line => line.IsStaple));
    }

    [Fact]
    public async Task Add_KeepsTheRecipesVersion_AndNobodySeesItInTheAuthorsVariations()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var again = await GetAsync(_ann, recipe.Id);

        Assert.Equal(recipe.Version, again.Version);
        Assert.Empty(again.Variations);
        Assert.Single(again.ContributedVariations);
    }

    [Fact]
    public async Task Get_EachViewerSeesIsMineAndCanManageForThemselves()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var seenByCy = Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        var seenByAdmin = Assert.Single((await GetAsync(_admin, recipe.Id)).ContributedVariations);
        var seenByAuthor = Assert.Single((await GetAsync(_ann, recipe.Id)).ContributedVariations);

        Assert.Equal(("Bo", false, false), (seenByCy.CreatorName, seenByCy.IsMine, seenByCy.CanManage));
        Assert.Equal(("Bo", false, true), (seenByAdmin.CreatorName, seenByAdmin.IsMine, seenByAdmin.CanManage));
        Assert.Equal((false, false), (seenByAuthor.IsMine, seenByAuthor.CanManage));
        Assert.Equal((false, true, true), (seenByCy.CanRemove, seenByAdmin.CanRemove, seenByAuthor.CanRemove));
    }

    [Fact]
    public async Task Get_AVariationOfAMemberWhoLeft_StaysWithoutAName()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        await _app.WithDatabaseAsync(async database =>
        {
            // What leaving does to the member's row (AccountOrchestrator.RemoveAsync): the name and address go, the row stays.
            var bo = await database.Users.SingleAsync(user => user.Email == BoEmail, Token);
            bo.DisplayName = "";
            bo.Email = null;
            bo.LeftAt = DateTime.UtcNow;
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var seen = Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);

        Assert.Null(seen.CreatorName);
        Assert.Equal("Vegan", seen.Variation.Name);
    }

    [Fact]
    public async Task Get_TwoVariations_AreListedOldestFirst()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Second"));
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Third"));

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        Assert.Equal(["Second", "Third"], seen.Select(item => item.Variation.Name));
    }

    private Task<HttpResponseMessage> RateAsync(HttpClient client, int recipeId, int wouldMakeAgain, int? contributedVariationId = null, string? authorVariationName = null) =>
        client.PutAsync(RecipePaths.Rating(recipeId), JsonContent.Create(
            new RecipeRatingSave(wouldMakeAgain, ContributedVariationId: contributedVariationId, AuthorVariationName: authorVariationName),
            RSipeJsonContext.Default.RecipeRatingSave), Token);

    [Fact]
    public async Task Get_Variations_AreListedBestRatedFirst_AnUnratedOneCountsAsThree()
    {
        var recipe = await PublishedSatayAsync();
        // Created in this order: the rated 1, the unrated one, the rated 5.
        var low = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Low"));
        var unrated = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Unrated"));
        var high = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "High"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 1, low.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 5, high.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        Assert.Equal(["High", "Unrated", "Low"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_AnAverageTie_GoesToTheMostRatings()
    {
        var recipe = await PublishedSatayAsync();
        var single = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Single"));
        var twice = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Twice"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 4, single.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 5, twice.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_admin, recipe.Id, 3, twice.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        // Both average 4.0; the one with two ratings goes first.
        Assert.Equal(["Twice", "Single"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_ARatingOnTheOriginalOrAnAuthorsVariation_CountsForNoContributedVariation()
    {
        var save = Satay() with
        {
            Variations = [new RecipeVariationSave("Vegetarian", [new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram))], [], VariationCode.Vegetarian)],
        };
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(HttpStatusCode.OK, (await _ann.PostAsync(RecipePaths.Publish(draft.Id), content: null, Token)).StatusCode);
        var recipe = await GetAsync(_ann, draft.Id);
        var older = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Older"));
        var newer = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Newer"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_admin, recipe.Id, 1, authorVariationName: "Vegetarian")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 5, newer.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        // Only the rating given with the contributed variation counts: the rated 5 goes before the unrated one.
        Assert.Equal(["Newer", "Older"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Add_TheRecipesAuthor_Returns403()
    {
        var recipe = await PublishedSatayAsync();

        var response = await AddAsync(_ann, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Add_ToADraftOfSomeoneElse_Returns404()
    {
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;

        var response = await AddAsync(_bo, draft.Id, Vegan(draft.Version));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Add_NotSignedIn_Returns401()
    {
        var recipe = await PublishedSatayAsync();

        var response = await AddAsync(_app.NewClient(), recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Add_OnAnOlderVersion_Returns409()
    {
        var recipe = await PublishedSatayAsync();

        var response = await AddAsync(_bo, recipe.Id, Vegan(recipe.Version - 1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Add_BreakingARule_NamesTheFieldUnderVariationsZero()
    {
        var recipe = await PublishedSatayAsync();
        var save = Vegan(recipe.Version) with
        {
            Name = "",
            Changes = [new(VariationChangeKind.Replace, 9, Typed("tofu", 400m, Unit.Gram))],
        };

        var errors = await ErrorsAsync(await AddAsync(_bo, recipe.Id, save));

        Assert.Contains("variations[0].name", errors.Keys);
        Assert.Contains("variations[0].changes[0].fromLine", errors.Keys);
    }

    [Fact]
    public async Task Add_ANewIngredientTypedWrongly_NamesItsLine()
    {
        var recipe = await PublishedSatayAsync();
        var save = Vegan(recipe.Version) with { Changes = [new(VariationChangeKind.Add, null, Typed("", 1m, Unit.Piece))], Steps = [] };

        var errors = await ErrorsAsync(await AddAsync(_bo, recipe.Id, save));

        Assert.Contains("variations[0].changes[0].to.ingredient", errors.Keys);
    }

    [Fact]
    public async Task Add_AnAddedIngredientNoStepNames_Returns400AndSavesNothing()
    {
        var recipe = await PublishedSatayAsync();
        var save = Vegan(recipe.Version) with { Steps = [] };

        var errors = await ErrorsAsync(await AddAsync(_bo, recipe.Id, save));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["variations[0].steps.ingredients"]);
        Assert.Empty((await GetAsync(_bo, recipe.Id)).ContributedVariations);
    }

    [Fact]
    public async Task Add_AnEmptyVariation_NeedsAChange()
    {
        var recipe = await PublishedSatayAsync();

        var errors = await ErrorsAsync(await AddAsync(_bo, recipe.Id, new ContributedVariationSave(recipe.Version, "Plain", [], [])));

        Assert.Equal(["NeedsChange"], errors["variations[0]"]);
    }

    [Fact]
    public async Task Add_TheNameOfAnotherVariation_IsNotUnique()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var errors = await ErrorsAsync(await AddAsync(_cy, recipe.Id, Vegan(recipe.Version, "vegan")));

        Assert.Equal(["NotUnique"], errors["variations[0].name"]);
    }

    [Fact]
    public async Task Add_AnEleventh_IsTooMany()
    {
        var recipe = await PublishedSatayAsync();
        for (var number = 1; number <= RecipeRules.ContributedPerRecipeMax; number++)
        {
            await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, $"Vegan {number}"));
        }

        var errors = await ErrorsAsync(await AddAsync(_cy, recipe.Id, Vegan(recipe.Version, "One more")));

        Assert.Equal(["TooMany"], errors["variations"]);
    }

    [Fact]
    public async Task Add_AVeganVariationWithMeat_IsSavedAnyway_TheCodeCheckOnlyWarns()
    {
        var recipe = await PublishedSatayAsync();
        var save = new ContributedVariationSave(
            recipe.Version,
            "Vegan?",
            [new(VariationChangeKind.Add, null, Typed("chicken thigh", 100m, Unit.Gram))],
            [],
            VariationCode.Vegan);

        var added = await AddedAsync(_bo, recipe.Id, save);

        Assert.Equal(VariationCode.Vegan, added.Variation.Code);
    }

    [Fact]
    public async Task ListIngredients_ALineOnlyAContributedVariationUses_IsInTheCatalogueOfOthers()
    {
        var recipe = await PublishedSatayAsync();
        var save = Vegan(recipe.Version) with
        {
            Changes = [new(VariationChangeKind.Add, null, Typed("zwarte knoflook", 1m, Unit.Piece))],
            Steps = [new("Stir in the zwarte knoflook.", null, false, null, 1)],
        };
        await AddedAsync(_bo, recipe.Id, save);

        var catalogue = await _cy.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token);

        Assert.Contains(catalogue!, ingredient => ingredient.NameNl == "zwarte knoflook" || ingredient.NameEn == "zwarte knoflook");
    }

    [Fact]
    public async Task ListIngredients_ALineOnlyAContributedVariationOfADraftUses_IsForTheRecipesAuthorUntilItIsPublished()
    {
        var recipe = await PublishedSatayAsync();
        var save = Vegan(recipe.Version) with
        {
            Changes = [new(VariationChangeKind.Add, null, Typed("zwarte knoflook", 1m, Unit.Piece))],
            Steps = [new("Stir in the zwarte knoflook.", null, false, null, 1)],
        };
        await AddedAsync(_bo, recipe.Id, save);
        // No call takes a recipe back to a draft, so the test does it in the database.
        await _app.WithDatabaseAsync(database => database.Recipes.Where(r => r.Id == recipe.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.PublishedAt, (DateTime?)null), Token));

        async Task<bool> ListedForAsync(HttpClient client) =>
            (await client.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!
                .Any(ingredient => ingredient.NameEn == "zwarte knoflook");

        Assert.True(await ListedForAsync(_ann));
        Assert.False(await ListedForAsync(_bo));
        Assert.False(await ListedForAsync(_cy));

        Assert.Equal(HttpStatusCode.OK, (await _ann.PostAsync(RecipePaths.Publish(recipe.Id), content: null, Token)).StatusCode);

        Assert.True(await ListedForAsync(_cy));
    }
}
