using System.Xml.Linq;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the client's markup and texts for accessibility: status regions, words that must match
/// across texts, and accessible names that hold the visible word. The client has no component tests,
/// so the markup is read as text.
/// </summary>
public sealed class UiTextTests
{
    // The regions that stay inside an @if: each renders in the same pass as the controls or text it belongs to, so it
    // is in the page before its text changes, and an always-present wrapper adds nothing.
    private static readonly HashSet<(string File, string Header)> RendersWithThePage =
    [
        ("ImportSummary.razor", "@if (Draft.Import is { } report && !Draft.ImportBannerClosed)"),
    ];

    // The WarningNotice usages with a live-role Alert inside an @if that are declared, each pointing at its usage.
    // WarningNotice gives its paragraph the role the Alert parameter asks for, so the usage line is what the guard
    // sees. The swaps and scan errors are alerts after a user action, like the plain alert notices a condition
    // brings in; the settings notices carry no role when the page finds the problem and gain the alert only after
    // a press.
    private static readonly HashSet<(string File, string Header)> DeclaredLiveRoleNoticesInsideAnIf =
    [
        ("SwapsPage.razor", "@if (_message is not null && _messageAt == swap.Id && _editing != swap.Id)"),
        ("SwapsPage.razor", "@if (_message is not null && _messageAt == edited.Id)"),
        ("BarcodeScanner.razor", "@if (_message is not null)"),
        ("InviteSettings.razor", "@if (_problem is not null)"),
        ("ReminderSettings.razor", "@if (_problem is not null)"),
    ];

    // A screen reader does not announce a status region that enters the page together with its text
    // (WCAG 4.1.3): the region must be in the page first, with the @if inside it. A WarningNotice usage with an
    // Alert attribute can put a live role on its paragraph, so its usage line is guarded the same way.
    [Fact]
    public void StatusRegion_NeverStartsInsideAnIf()
    {
        var root = Repository.Root();
        var problems = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src", "RSipe.Client"), "*.razor", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var statusRegion = lines[i].Contains("role=\"status\"", StringComparison.Ordinal);
                var liveNotice = lines[i].Contains("<WarningNotice", StringComparison.Ordinal) && lines[i].Contains("Alert=\"", StringComparison.Ordinal);
                if (!statusRegion && !liveNotice)
                    continue;

                var header = IfHeaderAbove(lines, i);
                if (header is null)
                    continue;

                var name = Path.GetFileName(file);
                var excepted = statusRegion
                    ? RendersWithThePage.Contains((name, header))
                    : DeclaredLiveRoleNoticesInsideAnIf.Contains((name, header));
                if (!excepted)
                {
                    var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                    problems.Add($"{relative}:{i + 1} sits inside `{header}`: put the region outside the @if and the @if inside it");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void ContributedVariation_CatalogueAndMakeItRegions_KeepTheirPlaceAndStayInThePage()
    {
        var page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "ContributedVariationPage.razor"));
        var loading = page.IndexOf("@if (_draft is null)", StringComparison.Ordinal);
        var loadingEnd = page.IndexOf("\n}\n", loading, StringComparison.Ordinal);
        var editor = page.IndexOf("@if (_draft is not null)", StringComparison.Ordinal);
        var catalogueText = page.IndexOf("@if (_catalogueFailed)", StringComparison.Ordinal);
        var catalogueRegion = page.LastIndexOf("<div role=\"status\">", catalogueText, StringComparison.Ordinal);
        var makeIt = page.IndexOf("<MakeItNotice", StringComparison.Ordinal);
        var update = page.IndexOf("<WarningNotice", StringComparison.Ordinal);
        var variations = page.IndexOf("<VariationsEditor", StringComparison.Ordinal);

        Assert.True(loadingEnd >= 0 && loadingEnd < catalogueRegion && catalogueRegion < editor, "The catalogue region stays outside both draft conditionals.");
        Assert.True(loadingEnd >= 0 && loadingEnd < makeIt && makeIt < editor, "The Make it region stays outside both draft conditionals.");
        Assert.True(update < catalogueRegion && catalogueRegion < variations, "The catalogue notice keeps its original place.");
        Assert.True(update < makeIt && makeIt < variations, "The Make it notice keeps its original place.");
    }

    // The contributed notice's sentence stands in the page's always-present status paragraph as well, so the visible
    // copy is aria-hidden (ImportJobCards hides its visible copy for the same reason): in browse mode a screen reader
    // reads the sentence once. Nothing may point aria-describedby at the notice's paragraph, or its text stays unread.
    [Fact]
    public void ContributedNotice_VisibleCopy_IsHiddenFromTheScreenReader()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var page = File.ReadAllText(Path.Combine(client, "Pages", "ContributedVariationPage.razor"));
        var notice = File.ReadAllText(Path.Combine(client, "Components", "WarningNotice.razor"));

        var usage = Assert.Single(page.Split('\n'), line => line.Contains("<WarningNotice", StringComparison.Ordinal));
        Assert.Contains("AnnouncedElsewhere=\"true\"", usage, StringComparison.Ordinal);
        Assert.Contains("aria-hidden=\"@(AnnouncedElsewhere", notice, StringComparison.Ordinal);

        var pointedAt = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("aria-describedby=\"contributed-update\"", StringComparison.Ordinal));
        Assert.Empty(pointedAt);
    }

    // The Dutch word for a diet is one word everywhere: the food rules setting, the label row and the variation code.
    [Theory]
    [InlineData("", "Vegan", "LabelDietVegan", "CodeVegan")]
    [InlineData("", "Vegetarian", "LabelDietVegetarian", "CodeVegetarian")]
    [InlineData(".nl", "Vegan", "LabelDietVegan", "CodeVegan")]
    [InlineData(".nl", "Vegetarian", "LabelDietVegetarian", "CodeVegetarian")]
    public void DietWords_SettingLabelAndCode_AreTheSameWord(string language, string diet, string labelKey, string codeKey)
    {
        var food = ResourceTexts.Read($"FoodStrings{language}.resx");
        var strings = ResourceTexts.Read($"Strings{language}.resx");

        Assert.Equal(food[$"Diet{diet}"], food[labelKey]);
        Assert.Equal(food[$"Diet{diet}"], strings[codeKey]);
    }

    // After a reload, js/app.js takes a leftover menu entry off by the state string PopupHistory.State puts in it: the two must match.
    [Fact]
    public void PopupHistoryState_IsTheStringAppJsLooksFor()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var history = File.ReadAllText(Path.Combine(client, "Components", "PopupHistory.cs"));
        var state = System.Text.RegularExpressions.Regex.Match(history, "const string State = \"([^\"]+)\"").Groups[1].Value;

        Assert.NotEmpty(state);
        Assert.Contains($"userState === '{state}'", File.ReadAllText(Path.Combine(client, "wwwroot", "js", "app.js")), StringComparison.Ordinal);
    }

    // The food rules diet says "Vegan" in Dutch, so no Dutch text says "veganistisch".
    [Fact]
    public void DutchTexts_DoNotUseTheOtherWordForVegan()
    {
        foreach (var file in new[] { "Strings.nl.resx", "FoodStrings.nl.resx" })
        {
            var offenders = ResourceTexts.Read(file).Where(text => text.Value.Contains("veganist", StringComparison.OrdinalIgnoreCase)).Select(text => text.Key).ToList();
            Assert.True(offenders.Count == 0, $"{file}: {string.Join(", ", offenders)}");
        }
    }

    // No text on screen is over 80 characters in either language, except behind an (i) (its key ends in More) or one of
    // the kept keys: already behind an (i), or only for a screen reader. A new long text fails here, so a later feature
    // cannot bring long texts back (docs/features/info-button.md).
    [Fact]
    public void Texts_OnScreen_AreAtMostEightyCharacters_ExceptBehindAnInfoButton()
    {
        string[] kept = ["NutritionSource", "NutritionAdapted", "TextInfoAi", "PhotoInfoAi", "PhotoInfoOneRecipe", "CookingSwipeHint"];
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(client, "*.resx", SearchOption.AllDirectories))
        {
            var root = XDocument.Load(file).Root!;
            foreach (var data in root.Elements("data"))
            {
                var key = (string)data.Attribute("name")!;
                var value = ((string)data.Element("value")!).TrimEnd();
                if (value.Length > 80 && !key.EndsWith("More", StringComparison.Ordinal) && !kept.Contains(key))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {key} ({value.Length} characters)");
                }
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    // Label in Name (WCAG 2.5.3): an accessible name that replaces a button's visible word holds that word.
    // Each row is the key of the accessible name and the key of the visible word.
    [Theory]
    [InlineData("GroupRemoveLabel", "Remove")]
    [InlineData("GroupInviteBackLabel", "Remove")]
    [InlineData("GroupAddLabel", "Add")]
    [InlineData("GroupAcceptLabel", "GroupAccept")]
    [InlineData("GroupDeclineLabel", "GroupDecline")]
    [InlineData("SendAgainLabel", "SendAgain")]
    [InlineData("WithdrawLabel", "Withdraw")]
    [InlineData("RemoveMemberLabel", "RemoveMember")]
    [InlineData("BackTo", "Back")]
    public void AccessibleName_OfAButton_ContainsItsVisibleWord_InBothLanguages(string labelKey, string visibleKey)
    {
        foreach (var file in new[] { "Strings.resx", "Strings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            var name = texts[labelKey].Replace("{0}", "Sam");
            var visible = texts[visibleKey];
            Assert.True(name.Contains(visible, StringComparison.OrdinalIgnoreCase), $"{file}: \"{name}\" does not hold \"{visible}\"");
        }
    }

    [Fact]
    public void AccessibleName_OfTheButtonThatDropsAReplacement_ContainsItsVisibleWord_InBothLanguages()
    {
        foreach (var file in new[] { "IngredientStrings.resx", "IngredientStrings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            Assert.Contains(texts["RemoveOnly"], texts["DropReplacement"], StringComparison.OrdinalIgnoreCase);
        }
    }

    // The variation step buttons say only the step; their accessible name keeps the variation's name and holds the
    // visible words (WCAG 2.5.3). Both keys take the same arguments as VariationSteps.razor passes them, so both are
    // formatted with them here; the theory above replaces only {0} and cannot take these rows.
    [Fact]
    public void VariationStepButtons_NameHoldsTheVisibleWords_InBothLanguages()
    {
        foreach (var file in new[] { "Strings.resx", "Strings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            var replaceName = string.Format(texts["VariationReplaceStep"], 1, "Sam");
            var replaceVisible = string.Format(texts["VariationReplaceStepShort"], 1);
            var addName = string.Format(texts["VariationAddStep"], "Sam");
            var addVisible = texts["VariationAddStepShort"];

            Assert.True(replaceName.Contains(replaceVisible, StringComparison.OrdinalIgnoreCase), $"{file}: \"{replaceName}\" does not hold \"{replaceVisible}\"");
            Assert.True(addName.Contains(addVisible, StringComparison.OrdinalIgnoreCase), $"{file}: \"{addName}\" does not hold \"{addVisible}\"");
            Assert.Contains("Sam", replaceName, StringComparison.Ordinal);
            Assert.Contains("Sam", addName, StringComparison.Ordinal);
        }
    }

    // A button that only opens a next step (a question, a page that asks, the share sheet) has no dots: the next step says what happens.
    // People's Remove also has a name that starts with the visible word (WCAG 2.5.3).
    [Theory]
    [InlineData("Strings.resx", "Remove", "Delete my account", "Share", "Remove Sam")]
    [InlineData("Strings.nl.resx", "Verwijder", "Mijn account verwijderen", "Delen", "Verwijder Sam")]
    public void ButtonsThatOpenANextStep_HaveNoDots(string file, string remove, string deleteAccount, string share, string removeName)
    {
        var texts = ResourceTexts.Read(file);

        Assert.Equal(remove, texts["RemoveMember"]);
        Assert.Equal(deleteAccount, texts["DeleteAccountLink"]);
        Assert.Equal(share, texts["ShareSend"]);
        Assert.Equal(removeName, texts["RemoveMemberLabel"].Replace("{0}", "Sam"));
        Assert.StartsWith(texts["RemoveMember"], texts["RemoveMemberLabel"], StringComparison.Ordinal);
    }

    // The gap error names the dots in words, in both languages, so a screen reader reads them out at any punctuation level;
    // the dots stay visible between brackets. The ingredient one names the ingredient.
    [Fact]
    public void GapErrors_SayToFillInTheSpot_InBothLanguages()
    {
        var english = ResourceTexts.Read("Strings.resx");
        var dutch = ResourceTexts.Read("Strings.nl.resx");

        Assert.Contains("three dots", english["RuleGap"], StringComparison.Ordinal);
        Assert.Contains("drie puntjes", dutch["RuleGap"], StringComparison.Ordinal);
        Assert.Contains("three dots", english["RuleGapIngredient"], StringComparison.Ordinal);
        Assert.Contains("drie puntjes", dutch["RuleGapIngredient"], StringComparison.Ordinal);
        Assert.Contains("(...)", english["RuleGap"], StringComparison.Ordinal);
        Assert.Contains("(...)", dutch["RuleGap"], StringComparison.Ordinal);
        Assert.Contains("(...)", english["RuleGapIngredient"], StringComparison.Ordinal);
        Assert.Contains("(...)", dutch["RuleGapIngredient"], StringComparison.Ordinal);
        Assert.NotEqual(english["RuleGap"], dutch["RuleGap"]);
        Assert.NotEqual(english["RuleGapIngredient"], dutch["RuleGapIngredient"]);
    }

    [Fact]
    public void AiPickedIngredient_ShowsTheOriginalWordsOnThePageAndInTheForm_InBothLanguages()
    {
        Assert.Equal("In the recipe:", ResourceTexts.Read("ImportStrings.resx")["InRecipe"]);
        Assert.Equal("In het recept:", ResourceTexts.Read("ImportStrings.nl.resx")["InRecipe"]);
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var mark = File.ReadAllText(Path.Combine(client, "Components", "ImportLineMark.razor"));
        var page = File.ReadAllText(Path.Combine(client, "Pages", "Editor", "EditIngredients.razor"));
        var form = File.ReadAllText(Path.Combine(client, "Components", "IngredientForm.razor"));

        Assert.Contains("@Words[\"InRecipe\"]", mark, StringComparison.Ordinal);
        Assert.Contains("lang=\"@RecipeText.LangFor(Language)\"", mark, StringComparison.Ordinal);
        Assert.Contains("@SourceText", mark, StringComparison.Ordinal);
        Assert.Contains("SourceText=\"@line.SourceText\"", page, StringComparison.Ordinal);
        Assert.Contains("SourceText=\"@Line.SourceText\"", form, StringComparison.Ordinal);
        Assert.Contains("SourceText = null", File.ReadAllText(Path.Combine(client, "Services", "LineDraft.cs")), StringComparison.Ordinal);
    }

    // Only a status text ends in dots (a wait or a retry, not a button). The list is the keys that may: a new text with dots fails here,
    // so a button label cannot get them back unseen. The type picker's "…" button is markup (TypePicker.razor), not a resource text.
    [Fact]
    public void OnlyStatusTexts_EndInDots()
    {
        HashSet<string> status =
        [
            "Importing", "ImportReading", "JobReadingOne", "JobReadingMany", "JobReadingText", "Loading", "LoadingRecipe", "LoadingRecipes", "Searching", "LoadingWeek", "LoadingList", "LoadingOffers", "LoadingStatistics", "ScanPreparing", "ProductLoading", "UpdateBarUpdating",
            "PhotoPreparing", "PhotoSending",
        ];
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var files = Directory.EnumerateFiles(client, "*.resx", SearchOption.AllDirectories).ToList();
        var offenders = new List<string>();
        foreach (var file in files)
        {
            var root = XDocument.Load(file).Root!;
            foreach (var data in root.Elements("data"))
            {
                var key = (string)data.Attribute("name")!;
                var value = ((string)data.Element("value")!).TrimEnd();
                if ((value.EndsWith('…') || value.EndsWith("...", StringComparison.Ordinal)) && !status.Contains(key))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {key}");
                }
            }
        }

        Assert.NotEmpty(files);
        Assert.True(offenders.Count == 0, $"A text that ends in dots is not on the status list (a button that opens a next step has no dots): {string.Join(", ", offenders)}");
    }

    // The ingredient form's Remove button has no dots (the real action is the button inside the question), and its accessible name
    // starts with the visible word (WCAG 2.5.3, label in name; voice control says the visible word). The button inside the question
    // keeps its own name.
    [Fact]
    public void IngredientRemoveButton_HasNoDots_AndItsNameStartsWithTheVisibleWord()
    {
        foreach (var (file, visible, named) in new[] { ("IngredientStrings.resx", "Remove", "Remove Sam"), ("IngredientStrings.nl.resx", "Verwijder", "Verwijder Sam") })
        {
            var texts = ResourceTexts.Read(file);
            var name = texts["RemoveFormNamed"].Replace("{0}", "Sam");
            Assert.Equal(visible, texts["RemoveButton"]);
            Assert.Equal(named, name);
            Assert.StartsWith(visible, name, StringComparison.Ordinal);
        }
    }

    // The accessible name of a button holds its visible words too (WCAG 2.5.3): the question's "Replace and remove" and the notice's "Change".
    [Theory]
    [InlineData("ReplaceAndRemoveNamed", "ReplaceAndRemove")]
    [InlineData("ReplacedChangeLabel", "ReplacedChange")]
    public void IngredientButtons_NameHoldsTheVisibleWords_InBothLanguages(string labelKey, string visibleKey)
    {
        foreach (var file in new[] { "IngredientStrings.resx", "IngredientStrings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            var name = texts[labelKey].Replace("{0}", "Sam");
            Assert.True(name.Contains(texts[visibleKey], StringComparison.OrdinalIgnoreCase), $"{file}: \"{name}\" does not hold \"{texts[visibleKey]}\"");
        }
    }

    // The same for the ingredient row's Edit button, whose visible word is the shared one.
    [Theory]
    [InlineData("")]
    [InlineData(".nl")]
    public void IngredientEditButton_NameHoldsTheVisibleWord(string language)
    {
        var name = ResourceTexts.Read($"IngredientStrings{language}.resx")["EditNamed"];

        Assert.Contains(ResourceTexts.Read($"Strings{language}.resx")["Edit"], name, StringComparison.OrdinalIgnoreCase);
    }

    // "Show without swaps" turns only the swaps off, on the recipe page as in cooking mode: picking Original would drop the variation too.
    [Theory]
    [InlineData("RecipePage.razor", "RecipePage.Variations.cs")]
    [InlineData("CookingPage.razor", "CookingPage.razor")]
    public void ShowWithoutSwaps_TurnsOnlyTheSwapsOff(string markup, string code)
    {
        var pages = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages");
        var source = File.ReadAllText(Path.Combine(pages, code));
        var start = source.IndexOf("void ShowWithoutSwaps()", StringComparison.Ordinal);
        var method = source[start..source.IndexOf("void ShowSwaps()", start, StringComparison.Ordinal)];

        Assert.Contains("OnShowWithoutSwaps=\"ShowWithoutSwaps\"", File.ReadAllText(Path.Combine(pages, markup)), StringComparison.Ordinal);
        Assert.Contains(".TurnSwapsOff(", method, StringComparison.Ordinal);
        Assert.DoesNotContain("PickOriginal(", method, StringComparison.Ordinal);
        Assert.DoesNotContain("PickVariation(", method, StringComparison.Ordinal);
    }

    // The sign-in sentence is markup, so the typed address must be encoded; Find and the editor each name their own error.
    [Theory]
    [InlineData("Components/SignInForm.razor", "WebUtility.HtmlEncode(_sentTo)")]
    [InlineData("Pages/FindPage.razor", "role=\"alert\">@Text[\"ListFailed\"]")]
    [InlineData("Pages/Editor/EditorPage.cs", "Text[\"ProductPhotoNotLoaded\"]")]
    public void SignInFindAndEditor_EncodeTheAddressAndNameTheirOwnErrors(string file, string expected) =>
        Assert.Contains(expected, File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", file)), StringComparison.Ordinal);

    [Fact]
    public void SignIn_AfterAFailedMail_EndsTheWait_AndSendsTheFailedRequestsId()
    {
        var form = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Components", "SignInForm.razor"));

        Assert.Matches(@"_failedRequestId = requestId;\s*StartWait\(TimeSpan\.Zero\);", form);
        Assert.Contains("Accounts.AskCodeAsync(_sentTo!, Language, _failedRequestId)", form, StringComparison.Ordinal);
    }

    [Fact]
    public void IngredientRemoveQuestionButton_KeepsItsOwnName()
    {
        Assert.Equal("Remove {0}", ResourceTexts.Read("IngredientStrings.resx")["RemoveNamed"]);
        Assert.Equal("{0} verwijderen", ResourceTexts.Read("IngredientStrings.nl.resx")["RemoveNamed"]);
    }

    [Fact]
    public void IngredientEditForm_NamesItsRemoveButtonWithRemoveFormNamed()
    {
        var row = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Components", "IngredientAdminRow.razor"));
        Assert.Contains("aria-label=\"@Words[\"RemoveFormNamed\", Primary]\"", row, StringComparison.Ordinal);
    }

    // Every back button at the top of a page says only "Back" ("Terug"): BackLink takes no label, only the name of its target, which
    // is in its accessible name. A page that gave a label would name where it goes and bring back the long buttons.
    [Fact]
    public void BackLinks_SayOnlyBackAndNameTheTargetInTheAccessibleName()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var uses = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"<BackLink\b[^>]*>").Select(match => (File: Path.GetFileName(file), Tag: match.Value)))
            .ToList();
        var link = File.ReadAllText(Path.Combine(client, "Components", "BackLink.razor"));

        Assert.NotEmpty(uses);
        Assert.All(uses, use => Assert.DoesNotContain(" Text=", use.Tag, StringComparison.Ordinal));
        Assert.Contains("@Text[\"Back\"]", link, StringComparison.Ordinal);
        Assert.Contains("Text[\"BackTo\", Target]", link, StringComparison.Ordinal);
        Assert.Equal("Back", ResourceTexts.Read("Strings.resx")["Back"]);
        Assert.Equal("Terug", ResourceTexts.Read("Strings.nl.resx")["Back"]);
    }

    // A button in a form that closes the form says "Close" ("Sluiten"), not "Back" or "Cancel": "Back" leaves the page, and the same word
    // for both made the two easy to mix up. Only BackLink (top of a page) and CookingNav (previous step) use "Back"; no "Cancel" key is left.
    [Fact]
    public void FormButtons_SayCloseAndNotBackOrCancel()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var backUses = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("Text[\"Back\"]", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Order()
            .ToList();

        var closeUses = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("Text[\"Close\"]", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Equal(["BackLink.razor", "CookingNav.razor"], backUses);
        Assert.All(
            ["IngredientAdminRow.razor", "IngredientsPage.razor", "WeekMealForm.razor", "GroupsPage.razor", "SwapsPage.razor",
             "IngredientForm.razor", "VariationsEditor.razor", "EditIngredients.razor", "ShareDialog.razor", "ContributedVariationPage.razor",
             "CopyVariationsDialog.razor"],
            file => Assert.Contains(file, closeUses));
        Assert.DoesNotContain("Cancel", ResourceTexts.Read("Strings.resx").Keys);
        Assert.DoesNotContain("Cancel", ResourceTexts.Read("Strings.nl.resx").Keys);
        Assert.Equal("Close", ResourceTexts.Read("Strings.resx")["Close"]);
        Assert.Equal("Sluiten", ResourceTexts.Read("Strings.nl.resx")["Close"]);
    }

    // The safe button of a question that deletes or removes says "Keep it" ("Bewaren"): it names what happens to the data. A form and
    // any other question keep "Close". The Share dialog's "Stop sharing" question ends a link, so it keeps "Close" (record 6 of the
    // buttons and focus decisions). Each row is a file and a part of the line of that safe button.
    public static TheoryData<string, string> SafeButtons => new()
    {
        { "Components/DeleteRecipeDialog.razor", "autofocus @onclick=\"Close\"" },
        { "Components/VariationPicker.razor", "@onclick=\"KeepIt\"" },
        { "Components/VariationsEditor.razor", "@onclick=\"() => KeepVariation(variation)\"" },
        { "Pages/Editor/EditIngredients.razor", "@onclick=\"KeepLine\"" },
        { "Pages/SwapsPage.razor", "@onclick=\"() => KeepSwap(swap)\"" },
        { "Components/IngredientAdminRow.razor", "@ref=\"_closeRemove\"" },
        { "Components/RecipeNoteSection.razor", "@onclick=\"KeepIt\"" },
        { "Pages/GroupPage.razor", "@onclick=\"CloseDelete\"" },
        { "Pages/GroupPage.razor", "@onclick=\"CloseLeave\"" },
        { "Pages/People.razor", "@onclick=\"KeepIt\"" },
        { "Pages/ShoppingPage.razor", "@onclick=\"CloseClear\"" },
    };

    [Theory]
    [MemberData(nameof(SafeButtons))]
    public void QuestionsThatDeleteOrRemove_NameTheSafeButtonKeepIt(string file, string safeButton)
    {
        var lines = File.ReadAllLines(Path.Combine(Repository.Root(), "src", "RSipe.Client", file));

        var button = Assert.Single(lines, line => line.Contains(safeButton, StringComparison.Ordinal));
        Assert.Contains("Text[\"KeepIt\"]", button, StringComparison.Ordinal);
    }

    // A screen reader hears the question when the focus is on its safe button: the button points to the question's text, or
    // the question above it is an alert.
    [Theory]
    [MemberData(nameof(SafeButtons))]
    public void QuestionsThatDeleteOrRemove_AreReadWithTheirSafeButton(string file, string safeButton)
    {
        var lines = File.ReadAllLines(Path.Combine(Repository.Root(), "src", "RSipe.Client", file));
        var at = Array.FindIndex(lines, line => line.Contains(safeButton, StringComparison.Ordinal));

        var describedBy = System.Text.RegularExpressions.Regex.Match(lines[at], "aria-describedby=\"([^\"]+)\"");
        if (describedBy.Success)
        {
            var markup = string.Join('\n', lines);
            Assert.All(describedBy.Groups[1].Value.Split(' '), id => Assert.Contains($"id=\"{id}\"", markup, StringComparison.Ordinal));
        }
        else
        {
            Assert.Contains(lines[Math.Max(0, at - 12)..at], line => line.Contains("role=\"alert", StringComparison.Ordinal));
        }
    }

    // FocusAfterStart names the browser tab from a list of pages. The recipe page names it after its recipe itself.
    [Fact]
    public void EveryPageWithARoute_HasABrowserTitle()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var titles = File.ReadAllText(Path.Combine(client, "Layout", "FocusAfterStart.razor"));
        var pages = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadLines(file).Any(line => line.StartsWith("@page ", StringComparison.Ordinal)))
            .Select(Path.GetFileNameWithoutExtension)
            .ToList();

        Assert.NotEmpty(pages);
        Assert.All(pages, page => Assert.Matches($@"nameof\((Pages\.)?{page}\)|typeof\((Pages\.)?{page}\)", titles));
    }

    // A control that is off while its call runs stays focusable: it has aria-disabled="true" (and js/app.js stops its clicks and
    // undoes a pick on a select), not `disabled`, which drops the keyboard focus to the page. A control that is off for another
    // reason (the first row's Up) keeps `disabled`, also together with the busy flag: that part is `aria-disabled`.
    [Fact]
    public void Controls_DoNotSetDisabledFromTheBusyFlagAlone()
    {
        var busyFlags = new[] { "_busy", "Busy", "_saving", "_deleting", "_searching", "_preparing", "Disabled", "Api.IsUnreachable", "_meals is null", "PhotoBusy" };
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories))
        {
            // Inside one <button ...>, <input ...> or <select ...> tag: no "<" between its start and the attribute.
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                File.ReadAllText(file), "<(button|input|select)\\b(?:(?!<).)*?\\sdisabled=\"@([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                var parts = match.Groups[2].Value.Trim('(', ')').Split("||", StringSplitOptions.TrimEntries);
                // Any busy flag in the expression: the other reasons stay in `disabled`, the flag goes to aria-disabled.
                if (parts.Any(busyFlags.Contains))
                {
                    offenders.Add($"{Path.GetFileName(file)}: disabled=\"@{match.Groups[2].Value}\"");
                }
            }
        }

        Assert.Empty(offenders);
        Assert.Contains("aria-disabled", File.ReadAllText(Path.Combine(client, "Components", "SaveButton.razor")), StringComparison.Ordinal);
    }

    // The delete page lists what leaving removes: every DeleteFact text is shown there, so none goes stale unseen.
    [Fact]
    public void DeleteAccountPage_ShowsEveryDeleteFact()
    {
        var page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "DeleteAccount.razor"));
        var keys = ResourceTexts.Read("Strings.resx").Keys.Where(key => key.StartsWith("DeleteFact", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(keys);
        foreach (var key in keys)
        {
            Assert.Contains($"Text[\"{key}\"]", page);
        }
    }

    // An ingredient that is gone (404) is said on the page, not in its row: the row leaves with the reload, so its own message is never seen.
    [Fact]
    public void IngredientsPage_SaysAnIngredientIsGone_NotItsRow()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var page = File.ReadAllText(Path.Combine(client, "Pages", "IngredientsPage.razor"));
        var row = File.ReadAllText(Path.Combine(client, "Components", "IngredientAdminRow.razor"));

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(page, "OnGone=\"RowGoneAsync\"").Count);
        Assert.Contains("Words[\"ErrorGone\"]", page, StringComparison.Ordinal);
        Assert.DoesNotContain("ErrorGone", row, StringComparison.Ordinal);
    }

    // Cooking mode's ingredients column sits before the keyed screen, not in it: a keyed element is made again at each step, which
    // would rebuild the list and scroll it to the top (docs/features/cooking-mode.md, "Motion").
    [Fact]
    public void CookingPage_SideColumn_IsOutsideTheKeyedScreen()
    {
        var page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "CookingPage.razor"));

        var side = page.IndexOf("<section class=\"cook-side\"", StringComparison.Ordinal);
        var keyed = page.IndexOf("@key=\"_screen\"", StringComparison.Ordinal);

        Assert.True(side > 0 && keyed > 0);
        Assert.True(side < keyed, "The ingredients column must come before the keyed screen.");
    }

    // Returns the header of the block that holds the region starting at the line at index, or null. The block is an
    // @if or else if, or an else with nothing else in it.
    // A region with a text that depends on a condition (a "?" in its line) is in the page for both texts, so it is fine.
    // The closest line with less indent is the block's "{".
    private static string? IfHeaderAbove(string[] lines, int index)
    {
        var indent = Indent(lines[index]);
        var open = index - 1;
        while (open >= 0 && (lines[open].Trim().Length == 0 || Indent(lines[open]) >= indent))
        {
            open--;
        }

        if (open < 1 || lines[open].Trim() != "{")
            return null;

        var header = lines[open - 1].Trim();
        if (!header.StartsWith("@if", StringComparison.Ordinal) && !header.StartsWith("else", StringComparison.Ordinal))
            return null;

        // The region's own lines: one line, or its opening and closing tag.
        var oneLine = lines[index].Contains("</", StringComparison.Ordinal);
        if (oneLine && lines[index].Contains(" ? ", StringComparison.Ordinal))
            return null;

        // An @if or an else if with a region in it is flagged also when other elements sit beside the region.
        // A bare else is a page body (a loaded page), so it counts only when the region is its only content.
        if (header != "else")
            return header;

        var blockIndent = Indent(lines[open]);
        var topLevel = 0;
        for (var i = open + 1; i < lines.Length && !(Indent(lines[i]) == blockIndent && lines[i].Trim() == "}"); i++)
        {
            var text = lines[i].Trim();
            if (text.Length > 0 && !text.StartsWith("@*", StringComparison.Ordinal) && Indent(lines[i]) == indent)
            {
                topLevel++;
            }
        }

        return topLevel == (oneLine ? 1 : 2) ? header : null;
    }

    private static int Indent(string line) => line.Length - line.TrimStart().Length;
}
