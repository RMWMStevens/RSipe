using RSipe.Client.Services;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class LineDraftTests
{
    [Fact]
    public void CopyFrom_ImportedLineMarkedToCheck_TakesTheMarkOfTheEditedCopy()
    {
        var line = new LineDraft { ToCheck = true };
        var edited = line.Copy();
        edited.ToCheck = false;

        line.CopyFrom(edited);

        Assert.False(line.ToCheck);
    }

    [Fact]
    public void MarkChecked_LineWithAUkHint_RemovesTheMarkAndTheHint()
    {
        var line = new LineDraft { ToCheck = true, Uk = new UkValue(UsUnit.Pint, 570) };
        var edited = line.Copy();

        edited.MarkChecked();
        line.CopyFrom(edited);

        Assert.False(line.ToCheck);
        Assert.Null(line.Uk);
    }

    [Fact]
    public void Fill_ImportedPintLine_KeepsTheMarkAndTheUkValue()
    {
        var draft = new RecipeDraft();
        var uk = new UkValue(UsUnit.Pint, 570);
        var imported = new ImportDraft(
            "Ale pie", "", 4, null, SourceKind.Own, "", "",
            [new ImportDraftLine(475, Unit.Millilitre, null, "ale", null, "", true, uk)], [], new ImportReport(1, 0, 1, 0), null);

        ImportDraftMapper.Fill(draft, imported);

        Assert.True(draft.Lines[0].ToCheck);
        Assert.Equal(uk, draft.Lines[0].Uk);
    }

    [Fact]
    public void MarkChecked_LineWithAnAiPick_RemovesTheMarkAndTheOriginalWords()
    {
        var line = new LineDraft { ToCheck = true, SourceText = "50 g koude boter" };
        var edited = line.Copy();

        edited.MarkChecked();
        line.CopyFrom(edited);

        Assert.False(line.ToCheck);
        Assert.Null(line.SourceText);
    }

    [Fact]
    public void Fill_ImportedAiLine_KeepsTheOriginalWords()
    {
        var draft = new RecipeDraft();
        var imported = new ImportDraft(
            "Toast", "", 4, null, SourceKind.Own, "", "",
            [new ImportDraftLine(50, Unit.Gram, new IngredientName(3, "roomboter", null, "butter", null), "", null, "koud", true, SourceText: "50 g koude boter")],
            [], new ImportReport(1, 0, 0, 0), null);

        ImportDraftMapper.Fill(draft, imported);

        Assert.Equal("50 g koude boter", draft.Lines[0].SourceText);
        Assert.True(draft.Lines[0].ToCheck);
    }

    [Fact]
    public void StoredForm_AnAiPick_SurvivesAReload_AndAFormFromAnOlderAppHasNoSourceText()
    {
        var draft = new RecipeDraft();
        draft.Lines.Add(new LineDraft { ToCheck = true, SourceText = "50 g koude boter" });
        var store = Support.RecipeKit.Device(out var storage);
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(draft) });

        var reloaded = Support.RecipeKit.Device(storage).Find(-1)!.Form.ToDraft();
        Assert.Equal("50 g koude boter", reloaded.Lines[0].SourceText);

        var older = System.Text.Json.Nodes.JsonNode.Parse(storage.Get(DeviceRecipeStore.Key)!)!;
        Assert.Equal(1, Remove(older, "sourceText"));
        storage.Set(DeviceRecipeStore.Key, older.ToJsonString());
        var read = Support.RecipeKit.Device(storage).Find(-1)!.Form.ToDraft();
        Assert.Null(read.Lines[0].SourceText);
        Assert.True(read.Lines[0].ToCheck);
    }

    private static int Remove(System.Text.Json.Nodes.JsonNode? node, string property) => node switch
    {
        System.Text.Json.Nodes.JsonObject item => (item.Remove(property) ? 1 : 0) + item.Sum(child => Remove(child.Value, property)),
        System.Text.Json.Nodes.JsonArray list => list.Sum(child => Remove(child, property)),
        _ => 0,
    };
}
