using RSipe.Lib.Products;
using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The rules for a recipe, checked by the server on every save and by the editor before it saves.
/// The rules for variations are in <c>RecipeRules.Variations.cs</c>.
/// </summary>
public static partial class RecipeRules
{
    public const int NameMax = 120;
    public const int DescriptionMax = 2000;
    public const int IngredientsMax = 100;
    public const int StepsMax = 50;
    public const int StepTextMax = 2000;
    public const decimal AmountMax = 100_000m;
    public const int StepMinutesMax = 1440;
    public const int YieldMin = 1;
    public const int YieldMax = 1000;
    public const int ReadyInMax = 10_080;
    public const int SourceNameMax = 120;
    public const int SourceLinkMax = 500;
    public const int SectionMax = 60;
    public const int NoteMax = 200;
    public const int IngredientNameMax = 80;
    public const int VariationsMax = 10;
    public const int VariationNameMax = 60;
    public const int VariationChangesMax = 30;
    public const int ContributedPerRecipeMax = 10;

    /// <summary>Returns every rule the save breaks, or none.</summary>
    public static IReadOnlyList<RuleError> CheckSave(RecipeSave recipe)
    {
        var errors = new List<RuleError>();

        CheckLine(errors, "name", recipe.Name, NameMax, required: true);
        if ((recipe.Description?.Length ?? 0) > DescriptionMax)
        {
            errors.Add(new("description", RecipeRule.TooLong));
        }
        else
        {
            CheckContact(errors, "description", recipe.Description);
        }
        if ((recipe.Types & ~RecipeTypeOrder.Defined) != 0)
        {
            errors.Add(new("types", RecipeRule.UnknownValue));
        }
        if (recipe.Seasons is { } seasons && (seasons & ~RecipeSeasonOrder.Defined) != 0)
        {
            errors.Add(new("seasons", RecipeRule.UnknownValue));
        }
        if (recipe.Style is { } style && !Enum.IsDefined(style))
        {
            errors.Add(new("style", RecipeRule.UnknownValue));
        }
        if (recipe.Spice is { } spice && !Enum.IsDefined(spice))
        {
            errors.Add(new("spice", RecipeRule.UnknownValue));
        }
        if (recipe.YieldAmount is < YieldMin or > YieldMax)
        {
            errors.Add(new("yieldAmount", RecipeRule.OutOfRange));
        }
        if (!Enum.IsDefined(recipe.YieldUnit))
        {
            errors.Add(new("yieldUnit", RecipeRule.UnknownValue));
        }
        if (recipe.ReadyInMinutes is < 0 or > ReadyInMax)
        {
            errors.Add(new("readyInMinutes", RecipeRule.OutOfRange));
        }
        if (!Enum.IsDefined(recipe.StepLayout))
        {
            errors.Add(new("stepLayout", RecipeRule.UnknownValue));
        }
        if (recipe.Language is not null && !RecipeLanguages.IsValid(recipe.Language))
        {
            errors.Add(new("language", RecipeRule.UnknownValue));
        }

        CheckSource(errors, recipe);
        CheckIngredients(errors, recipe.Ingredients);
        CheckSteps(errors, recipe.Steps);
        CheckVariations(errors, recipe);
        CheckBodySize(errors, BodyBytes(recipe));

        return errors;
    }

    /// <summary>
    /// Returns every rule the recipe breaks to be published: the save rules, a type, an ingredient
    /// and a step, a change or a step in each variation, and no gap in its texts. A published recipe
    /// keeps to these on every save.
    /// </summary>
    public static IReadOnlyList<RuleError> CheckPublish(RecipeSave recipe)
    {
        var errors = CheckSave(recipe).ToList();
        if (recipe.Types == RecipeTypes.None)
        {
            errors.Add(new("types", RecipeRule.NeedsType));
        }
        if (recipe.Ingredients is not { Count: > 0 })
        {
            errors.Add(new("ingredients", RecipeRule.NeedsIngredient));
        }
        if (recipe.Steps is not { Count: > 0 })
        {
            errors.Add(new("steps", RecipeRule.NeedsStep));
        }
        for (var index = 0; index < (recipe.Variations?.Count ?? 0); index++)
        {
            if (recipe.Variations![index] is { Changes.Count: 0, Steps.Count: 0 })
            {
                errors.Add(new($"variations[{index}]", RecipeRule.NeedsChange));
            }
        }

        CheckGaps(errors, recipe);

        return errors;
    }

    // A gap may stay in a draft, but a published recipe holds none: the author fills the spot the reader
    // left open. The new ingredient name is refused on every save already (CheckIngredientLine).
    private static void CheckGaps(List<RuleError> errors, RecipeSave recipe)
    {
        Gap(errors, "name", recipe.Name);
        Gap(errors, "description", recipe.Description);
        for (var index = 0; index < (recipe.Ingredients?.Count ?? 0); index++)
        {
            if (recipe.Ingredients![index] is { } line)
            {
                Gap(errors, $"ingredients[{index}].section", line.Section);
                Gap(errors, $"ingredients[{index}].note", line.Note);
            }
        }

        for (var index = 0; index < (recipe.Steps?.Count ?? 0); index++)
        {
            if (recipe.Steps![index] is { } step)
            {
                Gap(errors, $"steps[{index}].text", step.Text);
            }
        }

        for (var v = 0; v < (recipe.Variations?.Count ?? 0); v++)
        {
            if (recipe.Variations![v] is not { } variation)
                continue;

            Gap(errors, $"variations[{v}].name", variation.Name);
            for (var s = 0; s < (variation.Steps?.Count ?? 0); s++)
            {
                if (variation.Steps![s] is { } step)
                {
                    Gap(errors, $"variations[{v}].steps[{s}].text", step.Text);
                }
            }

            for (var c = 0; c < (variation.Changes?.Count ?? 0); c++)
            {
                if (variation.Changes![c]?.To is { } to)
                {
                    Gap(errors, $"variations[{v}].changes[{c}].to.section", to.Section);
                    Gap(errors, $"variations[{v}].changes[{c}].to.note", to.Note);
                }
            }
        }
    }

    private static void Gap(List<RuleError> errors, string field, string? text)
    {
        if (Gaps.HasGap(text))
        {
            errors.Add(new(field, RecipeRule.HasGap));
        }
    }

    /// <summary>
    /// Returns the error when a recipe to publish has an ingredient that no step names. It comes next
    /// to <see cref="CheckPublish"/>: a save names a catalogue ingredient by id only, so the caller
    /// brings the names. With no step the result is empty, because <see cref="CheckPublish"/> already
    /// reports that.
    /// </summary>
    public static IReadOnlyList<RuleError> CheckCoverage(IEnumerable<CoverageIngredient> ingredients, IReadOnlyList<RecipeStep> steps) =>
        steps.Count > 0 && IngredientCoverage.Missing(ingredients, steps.Select(step => step.Text ?? "")).Count > 0
            ? [new RuleError("steps.ingredients", RecipeRule.NeedsIngredientsInSteps)]
            : [];

    /// <summary>
    /// Returns an error for each variation of a recipe to publish whose ingredients are not all named by
    /// the steps it shows (<see cref="VariationCoverage"/>). <paramref name="baseLines"/> are the
    /// ingredients of the recipe's lines, in order (null for a line without one), and
    /// <paramref name="variations"/> brings each variation's changes (with the ingredient of each new
    /// line) and its own steps. The field is <c>variations[i].steps.ingredients</c>, so the error names the variation.
    /// </summary>
    public static IReadOnlyList<RuleError> CheckVariationCoverage(
        IReadOnlyList<CoverageIngredient?> baseLines,
        IReadOnlyList<RecipeStep> baseSteps,
        IReadOnlyList<(IReadOnlyList<CoverageChange> Changes, IReadOnlyList<RecipeVariationStep> Steps)> variations)
    {
        var errors = new List<RuleError>();
        for (var index = 0; index < variations.Count; index++)
        {
            var (changes, steps) = variations[index];
            if (baseSteps.Count > 0 && VariationCoverage.Missing(baseLines, baseSteps, changes, steps).Count > 0)
            {
                errors.Add(new($"variations[{index}].steps.ingredients", RecipeRule.NeedsIngredientsInSteps));
            }
        }

        return errors;
    }

    /// <summary>
    /// Returns <see langword="true"/> for an absolute http or https link with a host, such as
    /// <c>https://example.com/satay</c>. A <c>javascript:</c> link is not one.
    /// </summary>
    public static bool IsWebLink(string link) =>
        (link.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || link.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        && !link.Any(char.IsWhiteSpace)
        && Uri.TryCreate(link, UriKind.Absolute, out var uri)
        && uri.Scheme is "https" or "http"
        && uri.Host.Length > 0;

    private static void CheckSource(List<RuleError> errors, RecipeSave recipe)
    {
        switch (recipe.SourceKind)
        {
            case SourceKind.Own:
                return;
            case SourceKind.Website:
                // A name may be a bare domain: the link import fills the source name with the host.
                CheckLine(errors, "sourceName", recipe.SourceName, SourceNameMax, required: true, bareDomains: false);
                CheckLink(errors, recipe.SourceLink, required: true);
                return;
            case SourceKind.Product:
                CheckLine(errors, "sourceBrand", recipe.SourceBrand, SourceNameMax, required: true, bareDomains: false);
                CheckLine(errors, "sourceName", recipe.SourceName, SourceNameMax, required: false, bareDomains: false);
                CheckLink(errors, recipe.SourceLink, required: false);
                if (!string.IsNullOrWhiteSpace(recipe.SourceBarcode) && !Barcode.TryNormalize(recipe.SourceBarcode, out _))
                {
                    errors.Add(new("sourceBarcode", RecipeRule.UnknownValue));
                }

                return;
            default:
                // Copied is not used (SourceKind), so a save can't choose it.
                errors.Add(new("sourceKind", RecipeRule.UnknownValue));
                return;
        }
    }

    private static void CheckLink(List<RuleError> errors, string? link, bool required)
    {
        if (string.IsNullOrWhiteSpace(link))
        {
            if (required)
            {
                errors.Add(new("sourceLink", RecipeRule.Required));
            }
            return;
        }

        if (link.Trim().Length > SourceLinkMax)
        {
            errors.Add(new("sourceLink", RecipeRule.TooLong));
        }
        else if (!IsWebLink(link.Trim()))
        {
            errors.Add(new("sourceLink", RecipeRule.LinkNotWeb));
        }
    }

    private static void CheckIngredients(List<RuleError> errors, IReadOnlyList<RecipeIngredientSave>? lines)
    {
        if (lines is null)
        {
            errors.Add(new("ingredients", RecipeRule.Required));
            return;
        }

        if (lines.Count > IngredientsMax)
        {
            errors.Add(new("ingredients", RecipeRule.TooMany));
            return;
        }

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var field = $"ingredients[{index}]";
            if (line is null)
            {
                errors.Add(new(field, RecipeRule.Required));
                continue;
            }

            CheckIngredientLine(errors, field, line);
        }
    }

    // The rules of one ingredient line, also for the line a variation's change brings in.
    private static void CheckIngredientLine(List<RuleError> errors, string field, RecipeIngredientSave line)
    {
        if (line.Amount is { } amount && (amount <= 0 || amount > AmountMax))
        {
            errors.Add(new($"{field}.amount", RecipeRule.OutOfRange));
        }
        if (!Enum.IsDefined(line.Unit))
        {
            errors.Add(new($"{field}.unit", RecipeRule.UnknownValue));
        }

        if (line.IngredientId is null)
        {
            // A gap is never a catalogue ingredient's name, so even a draft cannot be saved with one.
            if (Gaps.HasGap(line.NewIngredientName))
            {
                errors.Add(new($"{field}.ingredient", RecipeRule.HasGap));
            }

            CheckLine(errors, $"{field}.ingredient", line.NewIngredientName, IngredientNameMax, required: true);
            if (line.NewIngredientLanguage is not ("nl" or "en"))
            {
                errors.Add(new($"{field}.newIngredientLanguage", RecipeRule.UnknownValue));
            }
        }

        CheckLine(errors, $"{field}.section", line.Section, SectionMax, required: false);
        CheckLine(errors, $"{field}.note", line.Note, NoteMax, required: false);
    }

    private static void CheckSteps(List<RuleError> errors, IReadOnlyList<RecipeStep>? steps)
    {
        if (steps is null)
        {
            errors.Add(new("steps", RecipeRule.Required));
            return;
        }

        if (steps.Count > StepsMax)
        {
            errors.Add(new("steps", RecipeRule.TooMany));
            return;
        }

        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            var field = $"steps[{index}]";
            if (step is null)
            {
                errors.Add(new(field, RecipeRule.Required));
                continue;
            }

            CheckStepFields(errors, field, step.Text, step.DurationMinutes);
        }
    }

    // The text and the minutes of a step, for a step of the recipe and for one of a variation.
    private static void CheckStepFields(List<RuleError> errors, string field, string? text, int? minutes)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            errors.Add(new($"{field}.text", RecipeRule.Required));
        }
        else if (trimmed.Length > StepTextMax)
        {
            errors.Add(new($"{field}.text", RecipeRule.TooLong));
        }
        else
        {
            CheckContact(errors, $"{field}.text", trimmed);
        }

        if (minutes is < 0 or > StepMinutesMax)
        {
            errors.Add(new($"{field}.durationMinutes", RecipeRule.OutOfRange));
        }
    }

    /// <summary>
    /// Returns the error for a text with a link, an email address or a phone number (<see cref="ContactDetails"/>),
    /// else <see langword="null"/>. With <paramref name="bareDomains"/> false a name with a web ending passes.
    /// </summary>
    internal static RuleError? ContactError(string field, string? text, bool bareDomains = true) =>
        ContactDetails.Find(text, bareDomains) is not { } found ? null : new(field, found.Kind switch
        {
            ContactKind.Email => RecipeRule.EmailInText,
            ContactKind.Phone => RecipeRule.PhoneInText,
            _ => RecipeRule.LinkInText,
        }, found.Bit);

    private static void CheckContact(List<RuleError> errors, string field, string? text, bool bareDomains = true)
    {
        if (ContactError(field, text, bareDomains) is { } error)
        {
            errors.Add(error);
        }
    }

    // A one-line field: trimmed length, no control characters (no line breaks), and no contact details. A required
    // field of only characters that the normalized name drops (a zero-width space, a soft hyphen, a loose
    // accent mark) is empty too, because its normalized name would be empty.
    private static void CheckLine(List<RuleError> errors, string field, string? value, int max, bool required, bool bareDomains = true)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0 || (required && TextNormalizer.Normalize(text).Length == 0))
        {
            if (required)
            {
                errors.Add(new(field, RecipeRule.Required));
            }
            return;
        }

        if (text.Length > max)
        {
            errors.Add(new(field, RecipeRule.TooLong));
        }
        else if (text.Any(char.IsControl))
        {
            errors.Add(new(field, RecipeRule.ControlCharacters));
        }
        else
        {
            CheckContact(errors, field, text, bareDomains);
        }
    }
}
