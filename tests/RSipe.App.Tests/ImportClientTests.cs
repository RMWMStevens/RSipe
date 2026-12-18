using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The editor's side of an import: the draft the editor holds, and the summary sentence.</summary>
public sealed class ImportClientTests
{
    private static readonly IngredientName Flour = new(1, "bloem", null, "flour", null);

    private static ImportDraft Imported(int? readyIn = null, ImportReport? report = null) => new(
        "Pannenkoeken", "Lekker", 4, readyIn, SourceKind.Website, "example.com", "https://example.com/p",
        [
            new ImportDraftLine(1.5m, Unit.Gram, Flour, "", "Beslag", "gezeefd", false),
            new ImportDraftLine(null, Unit.None, null, "een snufje iets", null, "", true),
        ],
        ["Meng alles.", "Bak."],
        report ?? new ImportReport(2, 2, 0, 0));

    [Fact]
    public void StartImported_Draft_HoldsTheValuesAndTheMarks()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("nl-NL");
        try
        {
            var editor = new RecipeEditor();

            editor.StartImported(Imported(readyIn: 30));

            var draft = editor.Draft!;
            Assert.Equal("Pannenkoeken", draft.Name);
            Assert.Equal("4", draft.YieldText);
            Assert.Equal("30", draft.ReadyInText);
            Assert.Equal(SourceKind.Website, draft.Source);
            Assert.Equal("example.com", draft.SourceName);
            Assert.Equal("https://example.com/p", draft.SourceLink);
            Assert.Equal("1,5", draft.Lines[0].AmountText);
            Assert.Equal("gezeefd", draft.Lines[0].Note);
            Assert.False(draft.Lines[0].ToCheck);
            Assert.Equal("", draft.Lines[1].AmountText);
            Assert.Equal("een snufje iets", draft.Lines[1].NewName);
            Assert.True(draft.Lines[1].ToCheck);
            Assert.Equal(["Meng alles.", "Bak."], draft.Steps.Select(step => step.Text));
            Assert.NotNull(draft.Import);
            Assert.Null(editor.Id);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void StartImported_NoTime_LeavesReadyInToFollowTheSteps()
    {
        var editor = new RecipeEditor();

        editor.StartImported(Imported(readyIn: null));

        Assert.Equal("", editor.Draft!.ReadyInText);
    }

    [Fact]
    public void Summary_OneOfEach_UsesTheSingularTexts()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(1, 1, 1, 0), toCheck: 1);

        Assert.Equal("SummaryStart(IngredientsCountOne, StepsCountOne; ConvertedOne; CheckOne) CheckHint OwnWords", text);
    }

    [Fact]
    public void Summary_SeveralWithACut_UsesCountsAndTheCutNote()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(12, 6, 3, 2), toCheck: 2);

        Assert.Equal("SummaryStart(IngredientsCountMany(12), StepsCountMany(6); ConvertedMany(3); CheckMany(2)) CutNote CheckHint OwnWords", text);
    }

    [Fact]
    public void Summary_NothingToCheckOrConvert_HoldsTheCountsAndTheOwnWordsAdvice()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(2, 3, 0, 0), toCheck: 0);

        Assert.Equal("SummaryStart(IngredientsCountMany(2), StepsCountMany(3)) OwnWords", text);
    }

    [Fact]
    public void UkHint_LineReadAsAUsPint_NamesTheUnitAndTheUkAmount()
    {
        var text = ImportText.UkHint(new KeyLocalizer(), new StringsKeyLocalizer(), new UkValue(UsUnit.Pint, 570));

        Assert.Equal("LineCheckUk(UsPint, 570 UnitMillilitre)", text);
    }

    [Theory]
    [InlineData("ImportStrings.resx")]
    [InlineData("ImportStrings.nl.resx")]
    public void UkHintTexts_ExistForEveryUnitWithAUkTwin_InBothLanguages(string file)
    {
        var texts = ResourceTexts.Read(file);

        Assert.Contains("{0}", texts["LineCheckUk"], StringComparison.Ordinal);
        Assert.Contains("{1}", texts["LineCheckUk"], StringComparison.Ordinal);
        foreach (var unit in new[] { UsUnit.Pint, UsUnit.Quart, UsUnit.Gallon, UsUnit.FluidOunce })
        {
            Assert.False(string.IsNullOrWhiteSpace(texts[$"Us{unit}"]), unit.ToString());
        }
    }

    [Fact]
    public void StartImported_AfterABannerWasClosed_ShowsTheBannerAgain()
    {
        var editor = new RecipeEditor();
        editor.StartImported(Imported(readyIn: null));
        editor.Draft!.ImportBannerClosed = true;

        editor.StartImported(Imported(readyIn: null));

        Assert.False(editor.Draft!.ImportBannerClosed);
    }

    private static ImportApi ApiAnswering(HttpStatusCode status, string body) =>
        new(new HttpClient(new Answer(status, body)) { BaseAddress = new Uri("https://example.com") }, NullLogger<ImportApi>.Instance);

    [Fact]
    public async Task Link_BadRequestWithAReason_IsInvalidWithThatReason()
    {
        var body = JsonSerializer.Serialize(new LinkImportAnswer(null, LinkImportReason.NoRecipe), RSipeJsonContext.Default.LinkImportAnswer);

        var result = await ApiAnswering(HttpStatusCode.BadRequest, body).LinkAsync("https://example.com/p");

        Assert.Equal(ApiOutcome.Invalid, result.Outcome);
        Assert.Equal(LinkImportReason.NoRecipe, result.Value!.Reason);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task Link_BadRequestWithoutAReason_Fails(string body)
    {
        var result = await ApiAnswering(HttpStatusCode.BadRequest, body).LinkAsync("https://example.com/p");

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
    }

    // A stand-in server: every call gets the same status and JSON body.
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    /// <summary>Gives each text of the editor's strings as its key.</summary>
    private sealed class StringsKeyLocalizer : IStringLocalizer<Strings>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] => new(name, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    /// <summary>Gives each text as its key and arguments, so a test sees which text was picked.</summary>
    private sealed class KeyLocalizer : IStringLocalizer<ImportStrings>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, $"{name}({string.Join(", ", arguments)})");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
