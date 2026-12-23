using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// No log line holds a person with a recipe: the cooked rows say who ate what, and stay out of every log, span and
// metric (docs/features/cooked-meals.md).
public sealed class CookedPrivacyTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cooked_SavedReadListedAndRefused_LogsNoPersonWithARecipe()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        var mia = app.CreateClientFor("Mia");
        var bas = app.CreateClientFor("Bas");
        // The first call of a Development user adds the user.
        await mia.ListAsync();
        await bas.ListAsync();
        var recipe = await app.AddPlainRecipeAsync(await app.UserIdAsync("Bas"), "Bas soup");
        var group = (await (await mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await mia.PostAsJsonAsync(GroupPaths.MembersOf(group), new AddMemberRequest(await app.UserIdAsync("Bas")), RSipeJsonContext.Default.AddMemberRequest, Token);
        await bas.GetAsync(GroupPaths.Invitations, Token);
        await GroupKit.AcceptAsync(bas, group, Token);

        // The sheet's people, a save, the same save again, a refused save (a stranger), an undo, the week plan and the list.
        // This factory has no test clock, so the day is the real today, inside the window the save allows.
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        await mia.GetAsync(RecipePaths.Cooked(recipe) + "?eating=g" + group, Token);
        var saved = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [await app.UserIdAsync("Mia")]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var added = (await saved.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!.Added;
        await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [await app.UserIdAsync("Mia")]), RSipeJsonContext.Default.CookedSave, Token);
        var refused = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [await app.UserIdAsync("Bas") + 100]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        await mia.DeleteAsync(RecipePaths.Cooked(recipe) + "?rows=" + string.Join(',', added), Token);
        await mia.GetAsync(WeekPaths.Range(group, day, day.AddDays(6)), Token);
        await mia.ListAsync("?eating=g" + group);

        // No line holds a person's name or id together with the recipe's name or id.
        var lines = app.Logs.Lines;
        foreach (var line in lines)
        {
            var person = line.Contains("Mia", StringComparison.Ordinal) || line.Contains("Bas", StringComparison.Ordinal);
            var recipeToo = line.Contains("soup", StringComparison.OrdinalIgnoreCase) || line.Contains($"Recipe {recipe}", StringComparison.Ordinal);
            Assert.False(person && recipeToo, $"A log line holds a person with a recipe: {line}");
        }
        // The refusal is logged with the recipe id and nothing of who was refused.
        Assert.Contains(lines, line => line.Contains("cooked save refused", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("cooked save refused", StringComparison.Ordinal) && line.Contains("Bas", StringComparison.Ordinal));
    }
}
