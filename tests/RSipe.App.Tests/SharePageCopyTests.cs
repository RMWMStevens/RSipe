using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>The "Based on" line of a shared copy: the original's name and a link into the app, and no other member's name.</summary>
public sealed class SharePageCopyTests : SharePageBase
{
    private const string Copier = "Other cook";

    private async Task<string> CopyPageAsync(bool showAuthor, string? language = null, bool deleteOriginal = false)
    {
        var copier = _app.CreateClientFor(Copier);
        var copy = await ShareKit.CreatePublishedAsync(copier, ShareKit.Satay("My satay") with { BasedOn = _recipe.Id });
        var link = await copier.MakeLinkAsync(copy.Id, showAuthor);
        if (deleteOriginal)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await RecipeApiKit.DeleteAsync(_author, _recipe.Id)).StatusCode);
        }
        return await _app.Visitor(language).GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Page_LinksToTheOriginalInTheApp_AndNeverNamesItsAuthor(bool showAuthor)
    {
        var page = await CopyPageAsync(showAuthor);

        // The same tab: no target attribute.
        Assert.Contains($"<a class=\"source-badge based-on\" href=\"/app/recipes/{_recipe.Id}\"><svg", page, StringComparison.Ordinal);
        Assert.Contains("<span>Based on Chicken satay with rice</span></a></p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(ShareKit.Cook, page, StringComparison.Ordinal);
        Assert.Equal(showAuthor, page.Contains(Copier, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Page_InDutch_SaysItInDutch()
    {
        var page = await CopyPageAsync(showAuthor: true, "nl");

        Assert.Contains("<span>Gebaseerd op Chicken satay with rice</span></a></p>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfACopyOfARecipeInAnotherLanguage_MarksAndEncodesItsName()
    {
        var original = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Fish & chips") with { Language = "en" });
        var copier = _app.CreateClientFor(Copier);
        var copy = await ShareKit.CreatePublishedAsync(copier, ShareKit.Satay("My fish") with { BasedOn = original.Id });
        var link = await copier.MakeLinkAsync(copy.Id, showAuthor: true);

        var page = await _app.Visitor("nl").GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("<span>Gebaseerd op <span lang=\"en\">Fish &amp; chips</span></span>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfACopyWhoseOriginalIsDeleted_ShowsTheNameWithoutALink()
    {
        var page = await CopyPageAsync(showAuthor: true, deleteOriginal: true);

        Assert.Contains("<span class=\"source-badge based-on\"><svg", page, StringComparison.Ordinal);
        Assert.Contains("<span>Based on Chicken satay with rice</span></span></p>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("/app/recipes/", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfARecipeThatIsNoCopy_HasNoLine() =>
        Assert.DoesNotContain("based-on", await PageAsync(), StringComparison.Ordinal);
}
