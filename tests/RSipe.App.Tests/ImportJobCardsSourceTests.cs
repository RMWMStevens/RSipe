using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The markup of the import cards and the Import page, read as text: the project has no component test host, so a rule
/// that the markup must keep is checked here (docs/features/photo-import.md).
/// </summary>
public sealed class ImportJobCardsSourceTests
{
    private static string Source(params string[] path) =>
        File.ReadAllText(Path.Combine([Repository.Root(), "src", "RSipe.Client", .. path]));

    [Fact]
    public void ImportPage_PhotoInput_TakesSeveralPhotos()
    {
        Assert.Contains("type=\"file\" accept=\"image/*\" multiple", Source("Pages", "ImportPage.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Cards_ReadingCard_IsNotALinkAndHasAStatusRegion()
    {
        var cards = Source("Components", "ImportJobCards.razor");
        var reading = cards[cards.IndexOf("else", cards.IndexOf("ImportJobStatus.Done", StringComparison.Ordinal), StringComparison.Ordinal)..];

        // One status region per card, before the link-or-card branch, so it stays in the page when the state changes.
        const string StatusSpan = "<span class=\"visually-hidden\" role=\"status\">@NameOf(job): @StateText(job)</span>";
        Assert.Contains(StatusSpan, cards, StringComparison.Ordinal);
        Assert.True(cards.IndexOf(StatusSpan, StringComparison.Ordinal) < cards.IndexOf("@if (job.Status == ImportJobStatus.Done)", StringComparison.Ordinal));

        Assert.Contains("<div class=\"recipe-card\">", reading, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"status\"", reading, StringComparison.Ordinal);
        Assert.DoesNotContain("<a class=\"recipe-card\"", reading, StringComparison.Ordinal);

        // The visible state text is aria-hidden: the hidden status region carries it, so a screen reader reads it once.
        Assert.DoesNotContain("<span class=\"recipe-card-meta\">@StateText(job)</span>", cards, StringComparison.Ordinal);
        Assert.Equal(2, cards.Split("<span class=\"recipe-card-meta\" aria-hidden=\"true\">@StateText(job)</span>").Length - 1);
    }

    [Fact]
    public void Cards_DoneCard_LinksToTheDraftAndShowsTheDraftBadge()
    {
        var cards = Source("Components", "ImportJobCards.razor");

        Assert.Contains("href=\"@($\"recipes/import/{job.Id}\")\"", cards, StringComparison.Ordinal);
        Assert.Contains("badge-draft", cards, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_ShowsTheCards_InAllAndMineOnly()
    {
        var home = Source("Pages", "RecipeList.razor");

        Assert.Contains("@if (Picked != RecipeOwner.Others)", home, StringComparison.Ordinal);
        Assert.Contains("<ImportJobCards />", home, StringComparison.Ordinal);
    }

    [Fact]
    public void Cards_RemoveAndTryAgain_ArePlainButtonsOfTheAppsOwnStyle()
    {
        var cards = Source("Components", "ImportJobCards.razor");

        Assert.Contains("class=\"button button-outline\" href=\"@(job.PhotoCount == 0 ? \"recipes/import?tab=text\" : \"recipes/import\")\"", cards, StringComparison.Ordinal);
        Assert.Contains("<button type=\"button\" class=\"button button-outline\"", cards, StringComparison.Ordinal);
    }

    [Fact]
    public void Cards_ATextJob_ReadsItsOwnWords_AndTryAgainOpensTheTextTab()
    {
        var cards = Source("Components", "ImportJobCards.razor");

        Assert.Contains("job.PhotoCount == 0 ? Words[\"JobReadingText\"]", cards, StringComparison.Ordinal);
        Assert.Contains("recipes/import?tab=text", cards, StringComparison.Ordinal);
        Assert.Contains("job.Reason == AiImportReason.NoRecipe ? Words[\"ErrNoRecipeInText\"]", cards, StringComparison.Ordinal);
    }
}
