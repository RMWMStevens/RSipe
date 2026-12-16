using RSipe.Lib.Text;

namespace RSipe.Client.Services;

/// <summary>
/// Takes the invisible characters out of the texts of the editor's draft (<see cref="InvisibleText"/>) before a save,
/// so the editor shows what the server stores.
/// </summary>
internal static class DraftCleaning
{
    public static void RemoveInvisible(this RecipeDraft draft)
    {
        draft.Name = Clean(draft.Name);
        draft.Description = Clean(draft.Description);
        draft.SourceName = Clean(draft.SourceName);
        draft.SourceBrand = Clean(draft.SourceBrand);
        foreach (var line in draft.Lines)
        {
            Clean(line);
        }
        foreach (var step in draft.Steps)
        {
            step.Text = Clean(step.Text);
        }
        foreach (var variation in draft.Variations)
        {
            variation.Name = Clean(variation.Name);
            foreach (var change in variation.Changes)
            {
                if (change.To is { } line)
                {
                    Clean(line);
                }
            }
            foreach (var own in variation.Steps)
            {
                own.Step.Text = Clean(own.Step.Text);
            }
        }
    }

    private static void Clean(LineDraft line)
    {
        line.NewName = Clean(line.NewName);
        line.Section = InvisibleText.Remove(line.Section);
        line.Note = Clean(line.Note);
    }

    private static string Clean(string text) => InvisibleText.Remove(text)!;
}
