using System.Globalization;
using System.Text.Json;
using RSipe.Client.Components;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Holds the recipe the editor works on, so its three pages share what was typed: Next, and Back
/// on pages 2 and 3, keep it; only Back on page 1, the end of the editor or the end of a session drops it, and so does going
/// back to the original from a copy nobody changed. One per app.
/// </summary>
public sealed partial class RecipeEditor
{
    /// <summary>The recipe being edited, or <see langword="null"/> when the editor is closed.</summary>
    public RecipeDraft? Draft { get; private set; }

    /// <summary>The recipe's id, or <see langword="null"/> for a new recipe that was not saved yet.</summary>
    public int? Id { get; private set; }

    /// <summary>The version the next save is based on.</summary>
    public int Version { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>The author of the recipe when it is not the member's own, else <see langword="null"/>.</summary>
    public OtherAuthor? Other { get; private set; }

    /// <summary>The dish photo, and the change to it that waits for the save.</summary>
    public PhotoSlot Dish { get; } = new(PhotoKind.Dish);

    /// <summary>The box photo of a product recipe, and the change to it that waits for the save.</summary>
    public PhotoSlot Box { get; } = new(PhotoKind.Box);

    /// <summary>True when the editor holds the recipe <paramref name="id"/>, or a new one for <see langword="null"/>.</summary>
    public bool Holds(int? id) => Draft is not null && Id == id;

    /// <summary>True when the editor still holds this visit's draft, also when the same recipe id was reopened.</summary>
    public bool HoldsDraft(RecipeDraft draft) => ReferenceEquals(Draft, draft);

    /// <summary>True when both the recipe id and this visit's draft are still held.</summary>
    public bool Holds(int? id, RecipeDraft draft) => Holds(id) && HoldsDraft(draft);

    /// <summary>
    /// Another tab sent the new recipe the editor holds, by <paramref name="sentAs"/>: it goes on under the server's id. The
    /// next save goes on the first version, so a change made elsewhere since is not written over.
    /// </summary>
    public void FollowSent(Func<int, int?> sentAs)
    {
        if (Id is { } id && sentAs(id) is { } sent)
        {
            Id = sent;
            Version = 1;
        }
    }

    // The form as the last Mark saw it, so typing since then shows.
    private string? _marked;

    /// <summary>The import job the draft was made from, until the first save; null for any other draft.</summary>
    public int? ImportJobId { get; private set; }

    /// <summary>Returns true when the form differs from the last call, a load or a start. The call keeps the form as it is now.</summary>
    public bool Mark()
    {
        var now = Draft is null ? null : Serialized(Draft);
        if (now == _marked)
            return false;

        _marked = now;
        return true;
    }

    /// <summary>
    /// Starts with what the device keeps of a recipe, dropping anything typed before. <paramref name="server"/> is the
    /// recipe as the server has it, for its photos, or <see langword="null"/> when there is none.
    /// </summary>
    public void Restore(DeviceRecipe kept, RecipeDetails? server = null)
    {
        if (server is null)
        {
            StartNew();
            Other = kept.Other;
        }
        else
        {
            Load(server);
        }

        Draft = (kept.Typed ?? kept.Form).ToDraft();
        _copiedFrom = PageOf(Draft.BasedOn);
        Id = kept.Id == DeviceRecipe.Typing ? null : kept.Id;
        Version = kept.Version;
        IsPublished = kept.IsPublished;
        ImportJobId = kept.ImportJobId;
        Mark();
    }

    /// <summary>A save of the recipe was kept on the device under <paramref name="id"/>.</summary>
    public void KeptAs(int id)
    {
        Id = id;
        Mark();
    }

    /// <summary>A save that was sent from the device landed. The recipe <paramref name="id"/> goes on as the server answered.</summary>
    public void Landed(int id, RecipeDetails recipe, int version)
    {
        if (!Holds(id))
            return;

        Saved(recipe);
        Version = version;
    }

    public void StartNew()
    {
        Draft = new RecipeDraft { Language = RecipeText.Language };
        _copiedFrom = null;
        ImportJobId = null;
        Id = null;
        Version = 0;
        IsPublished = false;
        Other = null;
        Dish.Reset(null);
        Box.Reset(null);
        Mark();
    }

    /// <summary>
    /// Starts a new recipe that holds what an import found, dropping anything typed before. The recipe's language is the
    /// import's, or the app's when the import found none.
    /// </summary>
    public void StartImported(ImportDraft imported, int? importJobId = null)
    {
        StartNew();
        ImportDraftMapper.Fill(Draft!, imported);
        ImportJobId = importJobId;
    }

    /// <summary>
    /// Returns the import job of the draft, once: the first save takes it and ends the job. Null for a draft that came from
    /// no job, and for a draft whose job was taken.
    /// </summary>
    public int? TakeImportJob()
    {
        var jobId = ImportJobId;
        ImportJobId = null;
        return jobId;
    }

    /// <summary>Starts editing <paramref name="recipe"/>, dropping anything typed before.</summary>
    public void Load(RecipeDetails recipe)
    {
        ImportJobId = null;
        Draft = DraftOf(recipe);
        Id = recipe.Id;
        Version = recipe.Version;
        IsPublished = !recipe.IsDraft;
        Other = recipe.IsMine ? null : new OtherAuthor(recipe.AuthorName);
        Dish.Reset(recipe.DishPhoto);
        Box.Reset(recipe.BoxPhoto);
        Mark();
    }

    // The form filled with the recipe.
    private static RecipeDraft DraftOf(RecipeDetails recipe)
    {
        var draft = new RecipeDraft
        {
            Name = recipe.Name,
            Description = recipe.Description ?? "",
            Types = recipe.Types,
            Seasons = recipe.Seasons,
            Style = recipe.Style,
            Spice = recipe.Spice,
            YieldText = recipe.YieldAmount.ToString(CultureInfo.InvariantCulture),
            YieldUnit = recipe.YieldUnit,
            Layout = recipe.StepLayout,
            Source = recipe.SourceKind,
            SourceName = recipe.SourceName ?? "",
            SourceBrand = recipe.SourceBrand ?? "",
            SourceLink = recipe.SourceLink ?? "",
            SourceBarcode = recipe.SourceBarcode ?? "",
            Language = StartLanguage(recipe),
            BasedOn = recipe.BasedOn,
        };
        draft.Lines.AddRange(recipe.Ingredients.Select(LineOf));
        draft.Steps.AddRange(recipe.Steps.Select(step => StepOf(step.Text, step.DurationMinutes, step.IsPrep)));
        // The variations point at the recipe's lines and steps by position, so they are read before the prep steps move.
        foreach (var variation in recipe.Variations)
        {
            draft.Variations.Add(VariationOf(variation, draft));
        }
        // The editor keeps prep steps first in the prep-first layout; a recipe saved in the other
        // layout may hold them anywhere.
        if (draft.Layout == StepLayout.PrepFirst)
        {
            draft.OrderPrepFirst();
        }
        // "Ready in" follows the steps unless the author typed another number.
        if (recipe.ReadyInMinutes != draft.StepMinutes)
        {
            draft.ReadyInText = recipe.ReadyInMinutes?.ToString(CultureInfo.InvariantCulture) ?? "";
        }

        return draft;
    }

    /// <summary>
    /// Returns the language the editor starts with: the recipe's. A recipe saved before the field existed has none: the first
    /// value is a guess from its text, else the app's language, and the next save stores it.
    /// </summary>
    internal static string StartLanguage(RecipeDetails recipe) =>
        recipe.Language
        ?? RecipeLanguages.Guess([recipe.Name, recipe.Description ?? "", .. recipe.Steps.Select(step => step.Text)])
        ?? RecipeText.Language;

    internal static LineDraft LineOf(RecipeIngredientLine line) => new()
    {
        AmountText = line.Amount is { } amount ? AmountText.Format(amount, line.Unit, CultureInfo.CurrentCulture) : "",
        Unit = line.Unit,
        Ingredient = line.Ingredient,
        Section = line.Section,
        Note = line.Note ?? "",
        DontScale = line.DontScale,
    };

    internal static StepDraft StepOf(string text, int? minutes, bool isPrep) => new()
    {
        Text = text,
        MinutesText = minutes?.ToString(CultureInfo.InvariantCulture) ?? "",
        IsPrep = isPrep,
    };

    // A position that holds no line has no change to point at, so that change is left out. A position
    // that holds no step puts the variation's step before the first step.
    internal static VariationDraft VariationOf(RecipeVariation variation, RecipeDraft draft)
    {
        var result = new VariationDraft { Name = variation.Name, Code = variation.Code };
        foreach (var change in variation.Changes)
        {
            var from = change.FromLine is { } line && line >= 0 && line < draft.Lines.Count ? draft.Lines[line] : null;
            if (change.Kind != VariationChangeKind.Add && from is null)
                continue;

            result.Changes.Add(new ChangeDraft(change.Kind, from, change.To is null ? null : LineOf(change.To)));
        }

        foreach (var step in variation.Steps)
        {
            var replaces = step.ReplacesStep is { } replaced && replaced >= 0 && replaced < draft.Steps.Count ? draft.Steps[replaced] : null;
            var after = step.AfterStep is { } previous && previous >= 0 && previous < draft.Steps.Count ? draft.Steps[previous] : null;
            result.Steps.Add(new VariationStepDraft(StepOf(step.Text, step.DurationMinutes, step.IsPrep), replaces, after));
        }

        return result;
    }

    /// <summary>Keeps what was typed, and takes the id and version of the saved recipe.</summary>
    public void Saved(RecipeDetails recipe)
    {
        Id = recipe.Id;
        Version = recipe.Version;
        IsPublished = !recipe.IsDraft;
        Dish.SetCurrent(recipe.DishPhoto);
        Box.SetCurrent(recipe.BoxPhoto);
    }

    /// <summary>Drops the box photo change that waits when the recipe's source is not a product: only a product has a box photo.</summary>
    public void DropBoxUnlessProduct()
    {
        if (Draft?.Source != SourceKind.Product)
        {
            Box.CancelPick();
            Box.Drop();
        }
    }

    public void Close()
    {
        Draft = null;
        ImportJobId = null;
        Id = null;
        Dish.Reset(null);
        Box.Reset(null);
    }

    /// <summary>
    /// Takes the invisible characters out of the draft, then returns it as a save, and the numbers that could not be read.
    /// </summary>
    public (RecipeSave Save, IReadOnlyList<RuleError> Errors) ToSave()
    {
        var draft = Draft ?? throw new InvalidOperationException("The editor holds no recipe.");
        var errors = new List<RuleError>();
        draft.RemoveInvisible();

        if (!int.TryParse(draft.YieldText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var yieldAmount))
        {
            errors.Add(new RuleError("yieldAmount", RecipeRule.NotANumber));
        }

        int? readyIn = draft.StepMinutes;
        if (draft.ReadyInText.Trim().Length > 0)
        {
            if (int.TryParse(draft.ReadyInText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed))
            {
                readyIn = typed;
            }
            else
            {
                errors.Add(new RuleError("readyInMinutes", RecipeRule.NotANumber));
            }
        }

        var lines = new List<RecipeIngredientSave>(draft.Lines.Count);
        for (var index = 0; index < draft.Lines.Count; index++)
        {
            lines.Add(LineSaveOf(draft.Lines[index], $"ingredients[{index}]", draft.Language, errors));
        }

        for (var index = 0; index < draft.Steps.Count; index++)
        {
            CheckMinutes(draft.Steps[index], $"steps[{index}]", errors);
        }
        var steps = draft.ToRecipeSteps();

        var variations = new List<RecipeVariationSave>(draft.Variations.Count);
        for (var index = 0; index < draft.Variations.Count; index++)
        {
            variations.Add(VariationSaveOf(draft, draft.Variations[index], $"variations[{index}]", errors));
        }

        var save = new RecipeSave(
            draft.Name,
            draft.Description,
            draft.Types,
            yieldAmount,
            draft.YieldUnit,
            readyIn,
            draft.Layout,
            draft.Source,
            draft.SourceName,
            draft.SourceBrand,
            draft.SourceLink,
            Version,
            lines,
            steps,
            variations,
            draft.Language,
            draft.Source == SourceKind.Product ? draft.SourceBarcode : null,
            Seasons: draft.Seasons,
            BasedOn: draft.BasedOn?.RecipeId,
            Style: draft.Style,
            Spice: draft.Spice);
        return (save, errors);
    }

    /// <summary>
    /// Returns one variation of <paramref name="draft"/> as a save. The numbers that could not be read go into
    /// <paramref name="errors"/>, named under <paramref name="field"/>, such as <c>variations[0]</c>.
    /// </summary>
    internal static RecipeVariationSave VariationSaveOf(RecipeDraft draft, VariationDraft variation, string field, List<RuleError> errors)
    {
        var changes = new List<RecipeVariationChangeSave>(variation.Changes.Count);
        for (var position = 0; position < variation.Changes.Count; position++)
        {
            var change = variation.Changes[position];
            changes.Add(new RecipeVariationChangeSave(
                change.Kind,
                change.From is null ? null : draft.Lines.IndexOf(change.From),
                change.To is null ? null : LineSaveOf(change.To, $"{field}.changes[{position}].to", draft.Language, errors)));
        }

        for (var position = 0; position < variation.Steps.Count; position++)
        {
            CheckMinutes(variation.Steps[position].Step, $"{field}.steps[{position}]", errors);
        }
        return new RecipeVariationSave(variation.Name, changes, draft.ToVariationSteps(variation), variation.Code);
    }

    private static RecipeIngredientSave LineSaveOf(LineDraft line, string field, string language, List<RuleError> errors)
    {
        decimal? amount = null;
        if (line.AmountText.Trim().Length > 0)
        {
            if (AmountText.TryParse(line.AmountText, out var parsed))
            {
                amount = parsed;
            }
            else
            {
                errors.Add(new RuleError($"{field}.amount", RecipeRule.NotANumber));
            }
        }

        return new RecipeIngredientSave(
            amount,
            line.Unit,
            line.Ingredient?.Id,
            line.Ingredient is null ? line.NewName.Trim() : null,
            line.Ingredient is null ? language : null,
            line.Section,
            line.Note,
            line.DontScale);
    }

    private static void CheckMinutes(StepDraft step, string field, List<RuleError> errors)
    {
        if (step.MinutesText.Trim().Length > 0 && step.Minutes is null)
        {
            errors.Add(new RuleError($"{field}.durationMinutes", RecipeRule.NotANumber));
        }
    }
}
