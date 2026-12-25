using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// No log line holds what someone has at home, or a ready-to-eat item's name (R22): the calls run, and the
/// factory's log is read for the words that must not be in it.
/// </summary>
public sealed class AtHomePrivacyTests
{
    private static readonly string[] Secrets = ["Frozen pizza", "pizza", "zalmfilet", "salmon"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Items_AddedReadSteppedChangedAndRejected_LogNothingOfThem()
    {
        await using var app = new AppFactory { LoginEnabled = true };
        await app.MigrateDatabaseAsync(Token);
        await app.AddMemberAsync("Mia", "mia@example.com");
        var mia = app.ClientWithSession(await app.SignInAsync("mia@example.com"));
        var salmon = await app.IngredientIdAsync("zalmfilet");

        var added = await mia.PostAsJsonAsync(AtHomePaths.Items, new AtHomeAddRequest(salmon, null, 250, Unit.Gram, true), RSipeJsonContext.Default.AtHomeAddRequest, Token);
        var item = (await added.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        await mia.PostAsJsonAsync(AtHomePaths.Items, new AtHomeAddRequest(null, "Frozen pizza", null, null, false), RSipeJsonContext.Default.AtHomeAddRequest, Token);
        await mia.GetFromJsonAsync(AtHomePaths.List, RSipeJsonContext.Default.AtHomeList, Token);
        await mia.GetFromJsonAsync(AtHomePaths.Recipes, RSipeJsonContext.Default.AtHomeRecipes, Token);
        await mia.GetFromJsonAsync(AtHomePaths.Planned, RSipeJsonContext.Default.AtHomePlannedArray, Token);
        await mia.PostAsJsonAsync(AtHomePaths.Step(item.Id), new AtHomeStepRequest(1), RSipeJsonContext.Default.AtHomeStepRequest, Token);
        await mia.PutAsJsonAsync(AtHomePaths.Item(item.Id), new AtHomeUpdateRequest(500, Unit.Gram, false), RSipeJsonContext.Default.AtHomeUpdateRequest, Token);
        var rejected = await mia.PostAsJsonAsync(AtHomePaths.Items, new AtHomeAddRequest(null, "Frozen pizza https://example.com", null, null, false), RSipeJsonContext.Default.AtHomeAddRequest, Token);
        await mia.DeleteAsync(AtHomePaths.Item(item.Id), Token);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var lines = app.Logs.Lines;
        foreach (var secret in Secrets)
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
        // A rejected call logs the field and the rule, never the name.
        Assert.Contains(lines, line => line.Contains("At home:", StringComparison.Ordinal) && line.Contains("name LinkInText", StringComparison.Ordinal));
    }
}
