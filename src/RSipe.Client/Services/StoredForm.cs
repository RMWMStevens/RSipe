using System.Text.Json.Serialization;
using RSipe.Lib.Import;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The editor's recipe as the device keeps it: every typed text as typed, and a number where a
/// <see cref="RecipeDraft"/> points at one of its own lines or steps.
/// </summary>
public sealed record StoredForm(
    string Name,
    string Description,
    RecipeTypes Types,
    string YieldText,
    YieldUnit YieldUnit,
    string ReadyInText,
    StepLayout Layout,
    SourceKind Source,
    string SourceName,
    string SourceBrand,
    string SourceLink,
    string SourceBarcode,
    bool BoxPhotoFromProduct,
    string Language,
    ImportReport? Import,
    bool ImportBannerClosed,
    IReadOnlyList<StoredForm.Line> Lines,
    IReadOnlyList<StoredForm.Step> Steps,
    IReadOnlyList<StoredForm.Variation> Variations,
    RecipeSeasons? Seasons = null,
    RecipeBasedOn? BasedOn = null,
    RecipeStyle? Style = null,
    RecipeSpice? Spice = null)
{
    // A change or a variation step that points at nothing.
    private const int None = -1;

    public sealed record Line(
        string AmountText, Unit Unit, [property: JsonConverter(typeof(SharedJson.Ingredient))] IngredientName? Ingredient, string NewName, string? Section,
        string Note, bool DontScale, bool ToCheck, UkValue? Uk, string? SourceText = null);

    public sealed record Step(string Text, string MinutesText, bool IsPrep);

    public sealed record Change(VariationChangeKind Kind, int From, Line? To);

    public sealed record VariationStep(Step Step, int Replaces, int After);

    public sealed record Variation(string Name, VariationCode Code, IReadOnlyList<Change> Changes, IReadOnlyList<VariationStep> Steps);

    public static StoredForm Of(RecipeDraft draft) => new(
        draft.Name,
        draft.Description,
        draft.Types,
        draft.YieldText,
        draft.YieldUnit,
        draft.ReadyInText,
        draft.Layout,
        draft.Source,
        draft.SourceName,
        draft.SourceBrand,
        draft.SourceLink,
        draft.SourceBarcode,
        draft.BoxPhotoFromProduct,
        draft.Language,
        draft.Import,
        draft.ImportBannerClosed,
        [.. draft.Lines.Select(LineOf)],
        [.. draft.Steps.Select(StepOf)],
        [.. draft.Variations.Select(variation => new Variation(
            variation.Name,
            variation.Code,
            [.. variation.Changes.Select(change => new Change(
                change.Kind,
                change.From is null ? None : draft.Lines.IndexOf(change.From),
                change.To is null ? null : LineOf(change.To)))],
            [.. variation.Steps.Select(step => new VariationStep(
                StepOf(step.Step),
                step.Replaces is null ? None : draft.Steps.IndexOf(step.Replaces),
                step.After is null ? None : draft.Steps.IndexOf(step.After)))]))],
        draft.Seasons,
        draft.BasedOn,
        draft.Style,
        draft.Spice);

    public RecipeDraft ToDraft()
    {
        var draft = new RecipeDraft
        {
            Name = Name,
            Description = Description,
            Types = Types,
            Seasons = Seasons,
            Style = Style,
            Spice = Spice,
            BasedOn = BasedOn,
            YieldText = YieldText,
            YieldUnit = YieldUnit,
            ReadyInText = ReadyInText,
            Layout = Layout,
            Source = Source,
            SourceName = SourceName,
            SourceBrand = SourceBrand,
            SourceLink = SourceLink,
            SourceBarcode = SourceBarcode,
            BoxPhotoFromProduct = BoxPhotoFromProduct,
            Language = Language,
            Import = Import,
            ImportBannerClosed = ImportBannerClosed,
        };
        draft.Lines.AddRange(Lines.Select(ToLine));
        draft.Steps.AddRange(Steps.Select(ToStep));
        foreach (var stored in Variations)
        {
            var variation = new VariationDraft { Name = stored.Name, Code = stored.Code };
            variation.Changes.AddRange(stored.Changes.Select(change => new ChangeDraft(
                change.Kind, At(draft.Lines, change.From), change.To is null ? null : ToLine(change.To))));
            variation.Steps.AddRange(stored.Steps.Select(step => new VariationStepDraft(
                ToStep(step.Step), At(draft.Steps, step.Replaces), At(draft.Steps, step.After))));
            draft.Variations.Add(variation);
        }

        return draft;
    }

    private static T? At<T>(List<T> items, int index) where T : class =>
        index >= 0 && index < items.Count ? items[index] : null;

    private static Line LineOf(LineDraft line) => new(
        line.AmountText, line.Unit, line.Ingredient, line.NewName, line.Section, line.Note, line.DontScale, line.ToCheck, line.Uk, line.SourceText);

    private static Step StepOf(StepDraft step) => new(step.Text, step.MinutesText, step.IsPrep);

    private static LineDraft ToLine(Line line) => new()
    {
        AmountText = line.AmountText,
        Unit = line.Unit,
        Ingredient = line.Ingredient,
        NewName = line.NewName,
        Section = line.Section,
        Note = line.Note,
        DontScale = line.DontScale,
        ToCheck = line.ToCheck,
        Uk = line.Uk,
        SourceText = line.SourceText,
    };

    private static StepDraft ToStep(Step step) => new() { Text = step.Text, MinutesText = step.MinutesText, IsPrep = step.IsPrep };
}
