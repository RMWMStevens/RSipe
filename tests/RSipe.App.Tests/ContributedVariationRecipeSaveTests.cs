using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>Contributed variations when the recipe's author saves the recipe: a variation follows its lines, and one that does not fit is hidden until its creator saves it again.</summary>
public sealed class ContributedVariationRecipeSaveTests : ContributedVariationApiBase
{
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
        // The recipe's author sees it too, with what is wrong: they may remove it, not edit it.
        var seenByAnn = Assert.Single((await GetAsync(_ann, recipe.Id)).ContributedVariations);
        Assert.Equal((true, false, true), (seenByAnn.NeedsUpdate, seenByAnn.CanManage, seenByAnn.CanRemove));
        Assert.Contains(seenByAnn.Problems, problem => problem.Change == 0);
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
}
