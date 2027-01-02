using System.Globalization;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>Puts an <see cref="ImportDraft"/> into the editor's <see cref="RecipeDraft"/>.</summary>
public static class ImportDraftMapper
{
    /// <summary>
    /// Fills <paramref name="draft"/>, which starts empty, with the imported values. Amounts are
    /// written the way the editor writes them, in the app's number format.
    /// </summary>
    public static void Fill(RecipeDraft draft, ImportDraft imported)
    {
        draft.Name = imported.Name;
        draft.Description = imported.Description;
        draft.YieldText = imported.YieldAmount.ToString(CultureInfo.InvariantCulture);
        // "Ready in" follows the steps unless a number is typed; the import's own time is typed for the author.
        draft.ReadyInText = imported.ReadyInMinutes?.ToString(CultureInfo.InvariantCulture) ?? "";
        draft.Language = imported.Language ?? draft.Language;
        draft.Source = imported.SourceKind;
        draft.SourceName = imported.SourceName;
        draft.SourceLink = imported.SourceLink;
        draft.Import = imported.Report;

        draft.Lines.AddRange(imported.Lines.Select(line => new LineDraft
        {
            AmountText = line.Amount is { } amount ? AmountText.Format(amount, line.Unit, CultureInfo.CurrentCulture) : "",
            Unit = line.Unit,
            Ingredient = line.Ingredient,
            NewName = line.NewName,
            Section = line.Section,
            Note = line.Note,
            ToCheck = line.ToCheck,
            Uk = line.Uk,
            SourceText = line.SourceText,
        }));
        draft.Steps.AddRange(imported.Steps.Select(step => new StepDraft { Text = step }));
    }
}
