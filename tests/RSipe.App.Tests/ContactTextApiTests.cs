using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

// Contact details and invisible characters on every route that saves typed text. Every name, address and number is made up.
public sealed class ContactTextApiTests : ContributedVariationApiBase
{
    private const string Link = "bit.ly/abc";

    private static readonly string ZeroWidth = ((char)0x200B).ToString();
    private static readonly string Override = ((char)0x202E).ToString();

    private static RecipeSave WithStep(string step, int version = 0) => Satay(version) with { Steps = [new RecipeStep(step, 5, false)] };

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, RecipeSave save) =>
        client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);

    [Fact]
    public async Task CreateAndSaveOfARecipe_WithALink_Return400_AndTheLogHoldsNoText()
    {
        var created = await ErrorsAsync(await PostAsync(_ann, WithStep($"See {Link} for the sauce.")));
        var recipe = await PublishedSatayAsync();
        var save = WithStep("Call 0612345678.", recipe.Version);
        var saved = await ErrorsAsync(await _ann.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["LinkInText"], created["steps[0].text"]);
        Assert.Equal(["PhoneInText"], saved["steps[0].text"]);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("steps[0].text PhoneInText", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains(Link, StringComparison.Ordinal) || line.Contains("0612345678", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Create_WithInvisibleCharacters_StoresTheTextWithoutThem()
    {
        var response = await PostAsync(_ann, WithStep($"Mix{ZeroWidth} well.{Override}") with { Name = $"Sat{ZeroWidth}ay" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        var stored = await GetAsync(_ann, created.Id);
        Assert.Equal("Satay", stored.Name);
        Assert.Equal("Mix well.", Assert.Single(stored.Steps).Text);
    }

    [Fact]
    public async Task AddAndSaveOfAContributedVariation_WithContactDetails_Return400()
    {
        var recipe = await PublishedSatayAsync();

        var added = await ErrorsAsync(await AddAsync(_bo, recipe.Id, Vegan(recipe.Version, name: "oma@example.com")));
        var variation = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var saved = await ErrorsAsync(await SaveAsync(_bo, recipe.Id, variation.Id, Vegan(recipe.Version, name: Link)));

        Assert.Equal(["EmailInText"], added["variations[0].name"]);
        Assert.Equal(["LinkInText"], saved["variations[0].name"]);
    }

    [Fact]
    public async Task CreateAndRenameOfAGroup_WithContactDetails_Return400WithTheRule()
    {
        var created = await ErrorsAsync(await _ann.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("oma@example.com"), RSipeJsonContext.Default.GroupRequest, Token));
        var response = await _ann.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest($"Ho{ZeroWidth}me"), RSipeJsonContext.Default.GroupRequest, Token);
        var group = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;
        var renamed = await ErrorsAsync(await _ann.PutAsJsonAsync(GroupPaths.Group(group.Id), new GroupRequest(Link), RSipeJsonContext.Default.GroupRequest, Token));

        Assert.Equal(["EmailInText"], created["name"]);
        Assert.Equal("Home", group.Name);
        Assert.Equal(["LinkInText"], renamed["name"]);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("name LinkInText", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains(Link, StringComparison.Ordinal) || line.Contains("oma@example.com", StringComparison.Ordinal));
    }
}
