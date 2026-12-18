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
}
