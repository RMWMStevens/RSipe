using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The admin replaces an ingredient: the At home rows move to the replacement, and two rows of one list that
/// then hold the same pack and tick become one, their counts added up (R21).
/// </summary>
public sealed class AtHomeIngredientRemoveTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;
    private HttpClient _mia = null!;
    private int _miaId;
    private int _typo;
    private int _lovage;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", "mia@example.com");
        _mia = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        // Both are in the catalogue Mia sees: an add refuses an ingredient that is hidden from the caller.
        _typo = await _app.AddIngredientAsync(null, "lovaje", pluralEn: "lovajes", verified: true);
        _lovage = await _app.AddIngredientAsync("lavas", "lovage", pluralEn: "lovages", verified: true);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<AtHomeItem> AddAsync(int ingredient, int? packAmount, Unit? packUnit, bool inFreezer)
    {
        var response = await _mia.PostAsJsonAsync(AtHomePaths.Items, new AtHomeAddRequest(ingredient, null, packAmount, packUnit, inFreezer), RSipeJsonContext.Default.AtHomeAddRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
    }

    [Fact]
    public async Task Remove_WithAReplacement_MovesTheRows_AndMergesTheEqualOnes()
    {
        // A row of the replacement already, and two rows of the typo: one that becomes equal to it, one that stays its own.
        await AddAsync(_lovage, 250, Unit.Gram, true);
        await AddAsync(_typo, 250, Unit.Gram, true);
        var own = await AddAsync(_typo, 500, Unit.Gram, true);

        var removed = await _admin.RemoveAsync(_typo, _lovage);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        var items = await _mia.GetFromJsonAsync(AtHomePaths.List, RSipeJsonContext.Default.AtHomeList, Token);
        Assert.Equal(2, items!.Items.Length);
        var merged = items.Items.Single(item => item.Pack is { Amount: 250 });
        Assert.Equal(_lovage, merged.Ingredient!.Id);
        Assert.Equal(2, merged.Count);
        var kept = items.Items.Single(item => item.Id == own.Id);
        Assert.Equal(_lovage, kept.Ingredient!.Id);
        Assert.Equal(new PackSize(500, Unit.Gram), kept.Pack);
    }

    [Fact]
    public async Task Remove_WithoutAReplacement_WhileRowsExist_IsRejected()
    {
        await AddAsync(_typo, 250, Unit.Gram, true);

        var response = await _admin.RemoveAsync(_typo);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(response))["replaceWith"]);
        Assert.Single((await _mia.GetFromJsonAsync(AtHomePaths.List, RSipeJsonContext.Default.AtHomeList, Token))!.Items);
    }
}
