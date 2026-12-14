using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// Contributed variations through the API: who may add, save and remove, who sees which, and what the author's
/// save does to them. Four people: Ann (the author), Bo and Cy (members), and the admin.
/// </summary>
public sealed class ContributedVariationApiTests : IAsyncLifetime
{
    private const string AnnEmail = "ann@example.com";
    private const string BoEmail = "bo@example.com";
    private const string CyEmail = "cy@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _ann = null!;
    private HttpClient _bo = null!;
    private HttpClient _cy = null!;
    private HttpClient _admin = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Ann", AnnEmail);
        await _app.AddMemberAsync("Bo", BoEmail);
        await _app.AddMemberAsync("Cy", CyEmail);
        _ann = _app.ClientWithSession(await _app.SignInAsync(AnnEmail));
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _cy = _app.ClientWithSession(await _app.SignInAsync(CyEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static RecipeIngredientSave Typed(string name, decimal amount, Unit unit, string? section = null) =>
        new(amount, unit, null, name, "en", section, null, false);

    private static RecipeSave Satay(int version = 0, bool swapFirstTwo = false)
    {
        var chicken = Typed("chicken thigh", 600m, Unit.Gram);
        var ketjap = Typed("Ketjap manis", 3m, Unit.Tablespoon);
        return new RecipeSave(
            "Chicken satay with rice",
            null,
            RecipeTypes.Dinner,
            4,
            YieldUnit.People,
            40,
            StepLayout.PrepFirst,
            SourceKind.Own,
            null,
            null,
            null,
            version,
            [
                .. swapFirstTwo ? new[] { ketjap, chicken } : [chicken, ketjap],
                Typed("onion", 1m, Unit.Piece, "For the sauce"),
                Typed("salt", 1m, Unit.Pinch, "For the sauce"),
            ],
            [
                new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
                new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
            ],
            []);
    }

    // Tofu for the chicken thigh, the salt left out, a lime added, step 1 replaced and a step added.
    private static ContributedVariationSave Vegan(int version, string name = "Vegan") => new(
        version,
        name,
        [
            new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram)),
            new(VariationChangeKind.LeaveOut, 3, null),
            new(VariationChangeKind.Add, null, Typed("lime", 1m, Unit.Piece, "For the sauce")),
        ],
        [
            new("Mix the tofu with the ketjap manis.", 5, true, 0, null),
            new("Squeeze the lime over the dish.", null, false, null, 1),
        ],
        VariationCode.Vegan);

    private async Task<RecipeDetails> PublishedSatayAsync()
    {
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var recipe = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        var published = await _ann.PostAsync(RecipePaths.Publish(recipe.Id), content: null, Token);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        return (await published.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int recipeId, ContributedVariationSave save) =>
        client.PostAsync(RecipePaths.Variations(recipeId), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, int recipeId, int variationId, ContributedVariationSave save) =>
        client.PutAsync(RecipePaths.Variation(recipeId, variationId), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

    private static async Task<ContributedVariation> AddedAsync(HttpClient client, int recipeId, ContributedVariationSave save)
    {
        var response = await AddAsync(client, recipeId, save);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
    }

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return body.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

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
            await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, $"Vegan {number}"));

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
    public async Task Save_TheCreator_ReplacesTheVariation()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var edit = new ContributedVariationSave(
            recipe.Version,
            "Tofu satay",
            [new(VariationChangeKind.Replace, 0, Typed("tofu", 300m, Unit.Gram))],
            [new("Mix the tofu with the ketjap manis.", null, true, 0, null)],
            VariationCode.Other);

        var response = await SaveAsync(_bo, recipe.Id, added.Id, edit);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        Assert.Equal(added.Id, saved.Id);
        var change = Assert.Single(saved.Variation.Changes);
        Assert.Equal(300m, change.To!.Amount);
        Assert.Equal("Tofu satay", saved.Variation.Name);
        var count = await _app.WithDatabaseAsync(database => database.Set<RSipe.DAL.Entities.ContributionChange>().CountAsync(Token));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Save_AnotherMember_Returns403_AndTheAdminMay()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(_cy, recipe.Id, added.Id, Vegan(recipe.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(_ann, recipe.Id, added.Id, Vegan(recipe.Version))).StatusCode);
        var byAdmin = await SaveAsync(_admin, recipe.Id, added.Id, Vegan(recipe.Version, "Vegan by admin"));

        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
        var saved = (await byAdmin.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        Assert.Equal("Bo", saved.CreatorName);
    }

    [Fact]
    public async Task Save_OnAnOlderVersion_Returns409_AndAnUnknownVariation404()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(_bo, recipe.Id, added.Id, Vegan(recipe.Version - 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(_bo, recipe.Id, added.Id + 100, Vegan(recipe.Version))).StatusCode);
    }

    [Fact]
    public async Task Save_AVariationOfAnotherRecipe_Returns404()
    {
        var recipe = await PublishedSatayAsync();
        var other = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var response = await SaveAsync(_bo, other.Id, added.Id, Vegan(other.Version));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Remove_AVariationOfAnotherRecipe_Returns404()
    {
        var recipe = await PublishedSatayAsync();
        var other = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var response = await _bo.DeleteAsync(RecipePaths.Variation(other.Id, added.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);
    }

    [Fact]
    public async Task Remove_TheCreatorOrTheAdmin_Returns204_AnyoneElse403()
    {
        var recipe = await PublishedSatayAsync();
        var first = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var second = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Second"));

        Assert.Equal(HttpStatusCode.Forbidden, (await _cy.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _ann.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _bo.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(RecipePaths.Variation(recipe.Id, second.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _bo.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);

        Assert.Empty((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        var rows = await _app.WithDatabaseAsync(async database => (
            await database.Set<RSipe.DAL.Entities.ContributionChange>().CountAsync(Token),
            await database.Set<RSipe.DAL.Entities.ContributionStep>().CountAsync(Token)));
        Assert.Equal((0, 0), rows);
    }

    [Fact]
    public async Task Delete_TheRecipe_RemovesItsContributedVariations()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.NoContent, (await _ann.DeleteAsync(RecipePaths.Recipe(recipe.Id), Token)).StatusCode);

        var count = await _app.WithDatabaseAsync(database => database.Set<RSipe.DAL.Entities.Contribution>().CountAsync(Token));
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Mine_ListsTheCallersOwnByRecipeName()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Cy's"));

        var mine = await _bo.GetFromJsonAsync(RecipePaths.MyVariations, RSipeJsonContext.Default.MyVariationArray, Token);

        var item = Assert.Single(mine!);
        Assert.Equal(new MyVariation(added.Id, recipe.Id, "Chicken satay with rice", "Vegan", VariationCode.Vegan, false), item);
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

    [Fact]
    public async Task SaveRecipe_TheAuthorMovesALine_KeepsTheVariationAndFollowsTheLine()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var saved = await _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(Satay(recipe.Version, swapFirstTwo: true), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var seen = Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        Assert.False(seen.NeedsUpdate);
        Assert.Equal([1, 3, null], seen.Variation.Changes.Select(change => change.FromLine));
    }

    [Fact]
    public async Task SaveRecipe_TheAuthorAddsStepsUpToTheLimit_HidesAVariationThatWouldGoOverIt()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var original = Satay(recipe.Version);
        var manySteps = original with
        {
            Steps = [.. original.Steps, .. Enumerable.Range(1, RecipeRules.StepsMax - original.Steps.Count).Select(number => new RecipeStep($"Wait {number}.", null, false))],
        };

        var saved = await _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(manySteps, RSipeJsonContext.Default.RecipeSave), Token);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Empty((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        Assert.True(Assert.Single((await GetAsync(_bo, recipe.Id)).ContributedVariations).NeedsUpdate);
    }

    [Fact]
    public async Task SaveRecipe_AtTheSameTimeAsAnAdd_NeverLeavesAVariationOnTheWrongLines()
    {
        for (var round = 0; round < 6; round++)
        {
            var recipe = await PublishedSatayAsync();
            var author = _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(Satay(recipe.Version, swapFirstTwo: true), RSipeJsonContext.Default.RecipeSave), Token);
            var contributor = AddAsync(_bo, recipe.Id, Vegan(recipe.Version, $"Vegan {round}"));

            var responses = await Task.WhenAll(author, contributor);

            Assert.Equal(HttpStatusCode.OK, responses[0].StatusCode);
            if (responses[1].StatusCode == HttpStatusCode.Created)
            {
                // The add came first, so the author's save followed its lines to their new places.
                var seen = Assert.Single((await GetAsync(_bo, recipe.Id)).ContributedVariations);
                Assert.False(seen.NeedsUpdate);
                Assert.Equal([1, 3, null], seen.Variation.Changes.Select(change => change.FromLine));
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, responses[1].StatusCode);
            }

            await _app.WithDatabaseAsync(async database =>
            {
                database.Recipes.RemoveRange(database.Recipes);
                await database.SaveChangesAsync(Token);
                return 0;
            });
        }
    }

    [Fact]
    public async Task SaveRecipe_TheAuthorChangesALineTheVariationTouches_HidesItFromOthersUntilItsCreatorFixesIt()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var changed = Satay(recipe.Version) with
        {
            Ingredients = [Typed("chicken thigh", 500m, Unit.Gram), .. Satay().Ingredients.Skip(1)],
        };

        var saved = await _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(changed, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var newVersion = (await saved.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!.Version;

        Assert.Empty((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        Assert.Empty((await GetAsync(_ann, recipe.Id)).ContributedVariations);
        var seenByBo = Assert.Single((await GetAsync(_bo, recipe.Id)).ContributedVariations);
        var seenByAdmin = Assert.Single((await GetAsync(_admin, recipe.Id)).ContributedVariations);
        Assert.True(seenByBo.NeedsUpdate);
        Assert.Contains(seenByBo.Problems, problem => problem.Change == 0);
        Assert.Equal(600m, seenByBo.Problems.First(problem => problem.Change == 0).WasLine!.Amount);
        Assert.True(seenByAdmin.NeedsUpdate);
        Assert.Equal([added.Id], (await _bo.GetFromJsonAsync(RecipePaths.MyVariations, RSipeJsonContext.Default.MyVariationArray, Token))!.Where(item => item.NeedsUpdate).Select(item => item.Id));

        // Putting the line back does not unhide it: only its creator's save does.
        var restored = await _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(Satay(newVersion), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        newVersion = (await restored.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!.Version;
        Assert.Empty((await GetAsync(_cy, recipe.Id)).ContributedVariations);

        var fixedUp = await SaveAsync(_bo, recipe.Id, added.Id, Vegan(newVersion));

        Assert.Equal(HttpStatusCode.OK, fixedUp.StatusCode);
        var again = Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        Assert.False(again.NeedsUpdate);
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
}
