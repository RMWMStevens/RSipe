using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Import page's markup and texts (docs/features/import.md): the short title, one label and one (i) per
/// tab, the language switch above the tabs, one Import button, and the photo tile with its pages. The client has no
/// component tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class ImportPageMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    private static string Page => Text("Pages", "ImportPage.razor");

    private static int Count(string text, string value) => text.Split(value, StringSplitOptions.None).Length - 1;

    [Fact]
    public void Title_IsImport_InBothLanguages_AndTheScanBackNameFollows()
    {
        Assert.Equal("Import", ResourceTexts.Read("ImportStrings.resx")["ImportTitle"]);
        Assert.Equal("Importeren", ResourceTexts.Read("ImportStrings.nl.resx")["ImportTitle"]);
        Assert.Contains("<h1>@Words[\"ImportTitle\"]</h1>", Page, StringComparison.Ordinal);
        Assert.Contains("Target=\"@Common[\"ImportTitle\"]\"", Text("Scanning", "ScanPage.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void TabLabels_AreShort_AndNoHintLineIsLeft()
    {
        var english = ResourceTexts.Read("ImportStrings.resx");
        var dutch = ResourceTexts.Read("ImportStrings.nl.resx");

        Assert.Equal("Link to the recipe", english["LinkLabel"]);
        Assert.Equal("Recipe text", english["TextLabel"]);
        Assert.Equal("Photos of one recipe", english["PhotoLabel"]);
        Assert.Equal("Link naar het recept", dutch["LinkLabel"]);
        Assert.Equal("Recepttekst", dutch["TextLabel"]);
        Assert.Equal("Foto's van één recept", dutch["PhotoLabel"]);
        Assert.DoesNotContain("field-hint", Page, StringComparison.Ordinal);
        foreach (var file in new[] { "ImportStrings.resx", "ImportStrings.nl.resx" })
        {
            var resx = Text("Resources", file);
            foreach (var key in new[] { "LinkHint", "TextHint", "PhotoHint", "PhotoOneRecipe", "LanguageHint" })
            {
                Assert.DoesNotContain($"name=\"{key}\"", resx, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void EachTab_HasAnInfoButtonAtTheEndOfItsLabelRow_WithTheDetailUnderItAndClosedAtStart()
    {
        var page = Page;

        Assert.Equal(3, Count(page, "class=\"info-button\""));
        foreach (var (key, way) in new[] { ("link", "Link"), ("text", "Text"), ("photo", "Photo") })
        {
            Assert.Contains($"aria-controls=\"info-{key}\" aria-label=\"@Words[\"InfoHowItWorks\"]\"", page, StringComparison.Ordinal);
            Assert.Contains($"id=\"info-{key}\" class=\"info-body\" hidden=\"@(_info != Way.{way})\"", page, StringComparison.Ordinal);
            // The detail sits under its label row and above the field.
            var row = page.IndexOf($"aria-controls=\"info-{key}\"", StringComparison.Ordinal);
            var body = page.IndexOf($"id=\"info-{key}\"", StringComparison.Ordinal);
            Assert.True(row > 0 && body > row);
        }

        Assert.Equal("How it works", ResourceTexts.Read("ImportStrings.resx")["InfoHowItWorks"]);
        Assert.Equal("Hoe werkt het?", ResourceTexts.Read("ImportStrings.nl.resx")["InfoHowItWorks"]);
    }

    [Fact]
    public void InfoTexts_MatchTheDesign_AndTheMistralLineIsOnlyBehindTheInfo()
    {
        foreach (var (file, linkWorks, ai, stored, home) in new[]
                 {
                     ("ImportStrings.resx", "recipe data on the page", "Mistral", "not stored", "Home"),
                     ("ImportStrings.nl.resx", "receptgegevens op de pagina", "AI-dienst", "niet bewaard", "startscherm"),
                 })
        {
            var texts = ResourceTexts.Read(file);
            Assert.Contains(linkWorks, texts["LinkInfoWorks"], StringComparison.Ordinal);
            Assert.Contains(ai, texts["TextInfoAi"], StringComparison.Ordinal);
            Assert.Contains(ai, texts["PhotoInfoAi"], StringComparison.Ordinal);
            Assert.Contains(stored, texts["PhotoInfoAi"], StringComparison.Ordinal);
            Assert.Contains(home, texts["PhotoInfoAi"], StringComparison.Ordinal);
            foreach (var key in new[] { "LinkInfoAuto", "TextInfoAuto", "PhotoInfoAuto" })
            {
                Assert.Contains("Auto", texts[key], StringComparison.Ordinal);
                Assert.Contains("editor", texts[key], StringComparison.Ordinal);
            }

            // The AI service is named only in the (i) texts, never in a text in plain sight.
            var plainSight = texts.Where(pair => pair.Value.Contains(ai, StringComparison.Ordinal)).Select(pair => pair.Key).Order().ToArray();
            Assert.Equal(["PhotoInfoAi", "TextInfoAi"], plainSight);
        }
    }

    [Fact]
    public void OneLanguageSwitchAboveTheTabs_AndOneImportButtonAfterThePanels()
    {
        var page = Page;

        Assert.Equal(1, Count(page, "<LanguageChoice"));
        Assert.Contains("Auto=\"true\"", page, StringComparison.Ordinal);
        Assert.Equal(1, Count(page, "type=\"submit\""));
        var title = page.IndexOf("<h1>", StringComparison.Ordinal);
        var choice = page.IndexOf("<LanguageChoice", StringComparison.Ordinal);
        var tabs = page.IndexOf("<Tabs", StringComparison.Ordinal);
        var panel = page.IndexOf("id=\"panel-link\"", StringComparison.Ordinal);
        var button = page.IndexOf("type=\"submit\"", StringComparison.Ordinal);
        Assert.True(title < choice && choice < tabs && tabs < panel && panel < button, "Page order: title row, language, tabs, open panel, Import.");
    }

    [Fact]
    public void LanguageChoice_HasOneLook_WithAutoInTheMiddleAndRealRadios()
    {
        var choice = Text("Components", "LanguageChoice.razor");

        Assert.Contains("class=\"lang-switch\"", choice, StringComparison.Ordinal);
        Assert.Equal(3, Count(choice, "class=\"lang-option\""));
        Assert.Equal(3, Count(choice, "type=\"radio\""));
        Assert.DoesNotContain("Hint", choice, StringComparison.Ordinal);
        Assert.DoesNotContain("Switch", choice, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"radio\"", choice, StringComparison.Ordinal);
        var dutch = choice.IndexOf("RecipeLanguages.Dutch", StringComparison.Ordinal);
        var auto = choice.IndexOf("@if (Auto)", StringComparison.Ordinal);
        var english = choice.IndexOf("RecipeLanguages.English", StringComparison.Ordinal);
        Assert.True(dutch > 0 && auto > dutch && english > auto, "The parts are Dutch, Auto, English.");
    }

    [Fact]
    public void Pills_Take075RemSidePadding()
    {
        var css = Text("wwwroot", "css", "editor-fields-and-notices.css");

        Assert.Matches(@"\.lang-option \{[^}]*padding: 0 0\.75rem;", css);
    }

    [Fact]
    public void PhotoPanel_HasTheTileWhileEmpty_AndThePagesGridInPageOrder()
    {
        var page = Page;

        Assert.Contains("<PhotoTile Title=\"@Words[\"PhotoAdd\"]\" Sub=\"@Words[\"PhotoAddSub\"]\">", page, StringComparison.Ordinal);
        Assert.Contains("class=\"visually-hidden\" type=\"file\" accept=\"image/*\" multiple", page, StringComparison.Ordinal);
        Assert.Contains("<ol class=\"photo-pages\">", page, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-page\"", page, StringComparison.Ordinal);
        Assert.Contains("alt=\"@Words[\"PhotoPageAlt\", i + 1]\"", page, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-page-number\"", page, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-page-remove\" aria-label=\"@Words[\"PhotoPageRemove\", i + 1]\"", page, StringComparison.Ordinal);
        Assert.Contains("@if (_photos.Count < ImportPhotos.MaxCount)", page, StringComparison.Ordinal);
        Assert.Contains("<PhotoTile Plus=\"true\" Sub=\"@Words[\"PhotoAddPage\"]\">", page, StringComparison.Ordinal);

        var english = ResourceTexts.Read("ImportStrings.resx");
        var dutch = ResourceTexts.Read("ImportStrings.nl.resx");
        Assert.Equal(("Add photos", "Up to 3 pages", "Add page", "Remove page {0}", "Page {0}"),
            (english["PhotoAdd"], english["PhotoAddSub"], english["PhotoAddPage"], english["PhotoPageRemove"], english["PhotoPageAlt"]));
        Assert.Equal(("Foto's toevoegen", "Tot 3 pagina's", "Pagina toevoegen", "Pagina {0} verwijderen", "Pagina {0}"),
            (dutch["PhotoAdd"], dutch["PhotoAddSub"], dutch["PhotoAddPage"], dutch["PhotoPageRemove"], dutch["PhotoPageAlt"]));
    }

    [Fact]
    public void PhotoPick_FillingTheListToTheMaximum_FocusesTheFirstRemoveButton()
    {
        // At the maximum no add tile renders, so the focused input leaves the DOM; the pick must focus the first
        // Remove button instead, or Tab starts at the top of the page (record 7 of 20261213-buttons-and-focus.md).
        var page = Page;
        var start = page.IndexOf("private async Task AddPhotosAsync", StringComparison.Ordinal);
        var end = page.IndexOf("private void RemovePhoto", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        Assert.Contains("_focusRemove = 0;", page[start..end], StringComparison.Ordinal);
    }

    [Fact]
    public void PhotoInputs_CarryTheErrorAttributes_LikeTheLinkAndTextInputs()
    {
        // A photo-tab error marks the file inputs invalid too, not only the link and text inputs; the error text
        // itself is announced through the FieldError live region either way.
        Assert.Equal(4, Count(Page, "aria-describedby=\"@Described\" aria-invalid=\"@Invalid\""));
    }

    [Fact]
    public void PhotoField_ShowsTheSameTileWhileEmpty_AndKeepsThePreviewWithChangeAndRemove()
    {
        var field = Text("Components", "PhotoField.razor");

        Assert.Contains("<PhotoTile Title=\"@Text[\"AddPhoto\"]\">", field, StringComparison.Ordinal);
        var tile = field.IndexOf("<PhotoTile", StringComparison.Ordinal);
        var input = field.IndexOf("type=\"file\"", tile, StringComparison.Ordinal);
        var line = field[input..field.IndexOf('\n', input)];
        Assert.Contains("accept=\"image/*\"", line, StringComparison.Ordinal);
        Assert.DoesNotContain("multiple", line, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-preview\"", field, StringComparison.Ordinal);
        Assert.Contains("@Text[\"ChangePhoto\"]", field, StringComparison.Ordinal);
        Assert.Contains("@Text[\"RemovePhoto\"]", field, StringComparison.Ordinal);
    }

    [Fact]
    public void PhotoFieldInputs_MarkTheirErrorAndStayFocusableWhileOff()
    {
        var field = Text("Components", "PhotoField.razor");

        Assert.Equal(2, Count(field, "disabled=\"@(!_ready)\" aria-disabled=\"@(Disabled ? \"true\" : null)\""));
        Assert.Equal(2, Count(field, "aria-invalid=\"@(_error is null ? null : \"true\")\""));
        var css = Text("wwwroot", "css", "share-dialog-and-recipe-list.css");
        foreach (var look in new[] { "photo-pick", "photo-tile" })
        {
            Assert.Matches($@"\.{look}:has\(input:disabled\),\s*\.{look}:has\(input\[aria-disabled=""true""\]\) \{{", css);
        }
    }

    [Fact]
    public void PhotoField_AfterTheFirstPickAndARemove_FocusesTheInputThatReplacesTheOldControl()
    {
        // The tile and the preview replace each other, so the control that had the focus leaves the page.
        var field = Text("Components", "PhotoField.razor");

        Assert.Contains("_focusInput = !hadPreview;", field, StringComparison.Ordinal);
        var remove = field.IndexOf("private void RemoveClicked", StringComparison.Ordinal);
        Assert.Contains("_focusInput = true;", field[remove..], StringComparison.Ordinal);
        // Only when nothing has the focus: a pick takes a moment, and the user may be typing elsewhere by then.
        Assert.Contains("\"rsipe.focusIfLost\", $\"#{InputId}\"", field, StringComparison.Ordinal);
    }
}
