using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The rules for a recipe, checked by the server on every save and by the editor before it saves.
/// </summary>
public static class RecipeRules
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
            errors.Add(new("description", RecipeRule.TooLong));
        if ((recipe.Types & ~RecipeTypeOrder.Defined) != 0)
            errors.Add(new("types", RecipeRule.UnknownValue));
        if (recipe.YieldAmount is < YieldMin or > YieldMax)
            errors.Add(new("yieldAmount", RecipeRule.OutOfRange));
        if (!Enum.IsDefined(recipe.YieldUnit))
            errors.Add(new("yieldUnit", RecipeRule.UnknownValue));
        if (recipe.ReadyInMinutes is < 0 or > ReadyInMax)
            errors.Add(new("readyInMinutes", RecipeRule.OutOfRange));
        if (!Enum.IsDefined(recipe.StepLayout))
            errors.Add(new("stepLayout", RecipeRule.UnknownValue));
        if (recipe.Language is not null && !RecipeLanguages.IsValid(recipe.Language))
            errors.Add(new("language", RecipeRule.UnknownValue));

        CheckSource(errors, recipe);
        CheckIngredients(errors, recipe.Ingredients);
        CheckSteps(errors, recipe.Steps);
        CheckVariations(errors, recipe);

        return errors;
    }

    /// <summary>
    /// Returns every rule the recipe breaks to be published: the save rules, a type, an ingredient
    /// and a step, and a change or a step in each variation. A published recipe keeps to these on every save.
    /// </summary>
    public static IReadOnlyList<RuleError> CheckPublish(RecipeSave recipe)
    {
        var errors = CheckSave(recipe).ToList();
        if (recipe.Types == RecipeTypes.None)
            errors.Add(new("types", RecipeRule.NeedsType));
        if (recipe.Ingredients is not { Count: > 0 })
            errors.Add(new("ingredients", RecipeRule.NeedsIngredient));
        if (recipe.Steps is not { Count: > 0 })
            errors.Add(new("steps", RecipeRule.NeedsStep));
        for (var index = 0; index < (recipe.Variations?.Count ?? 0); index++)
        {
            if (recipe.Variations![index] is { Changes.Count: 0, Steps.Count: 0 })
                errors.Add(new($"variations[{index}]", RecipeRule.NeedsChange));
        }

        return errors;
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
                errors.Add(new($"variations[{index}].steps.ingredients", RecipeRule.NeedsIngredientsInSteps));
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
                CheckLine(errors, "sourceName", recipe.SourceName, SourceNameMax, required: true);
                CheckLink(errors, recipe.SourceLink, required: true);
                return;
            case SourceKind.Product:
                CheckLine(errors, "sourceBrand", recipe.SourceBrand, SourceNameMax, required: true);
                CheckLine(errors, "sourceName", recipe.SourceName, SourceNameMax, required: false);
                CheckLink(errors, recipe.SourceLink, required: false);
                return;
            default:
                // Copied is set by the copy feature only, so a save can't choose it.
                errors.Add(new("sourceKind", RecipeRule.UnknownValue));
                return;
        }
    }

    private static void CheckLink(List<RuleError> errors, string? link, bool required)
    {
        if (string.IsNullOrWhiteSpace(link))
        {
            if (required)
                errors.Add(new("sourceLink", RecipeRule.Required));
            return;
        }

        if (link.Trim().Length > SourceLinkMax)
            errors.Add(new("sourceLink", RecipeRule.TooLong));
        else if (!IsWebLink(link.Trim()))
            errors.Add(new("sourceLink", RecipeRule.LinkNotWeb));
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
            errors.Add(new($"{field}.amount", RecipeRule.OutOfRange));
        if (!Enum.IsDefined(line.Unit))
            errors.Add(new($"{field}.unit", RecipeRule.UnknownValue));

        if (line.IngredientId is null)
        {
            CheckLine(errors, $"{field}.ingredient", line.NewIngredientName, IngredientNameMax, required: true);
            if (line.NewIngredientLanguage is not ("nl" or "en"))
                errors.Add(new($"{field}.newIngredientLanguage", RecipeRule.UnknownValue));
        }

        CheckLine(errors, $"{field}.section", line.Section, SectionMax, required: false);
        CheckLine(errors, $"{field}.note", line.Note, NoteMax, required: false);
    }

    // The variations: a name that is one line and unique, at most 30 changes that point at lines of this
    // recipe, and steps that replace or follow a base step. A missing list counts as none.
    private static void CheckVariations(List<RuleError> errors, RecipeSave recipe)
    {
        var variations = recipe.Variations;
        if (variations is null)
            return;

        if (variations.Count > VariationsMax)
        {
            errors.Add(new("variations", RecipeRule.TooMany));
            return;
        }

        var lineCount = recipe.Ingredients?.Count ?? 0;
        var stepCount = recipe.Steps?.Count ?? 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < variations.Count; index++)
        {
            var variation = variations[index];
            var field = $"variations[{index}]";
            if (variation is null)
            {
                errors.Add(new(field, RecipeRule.Required));
                continue;
            }

            CheckVariation(errors, field, variation, lineCount, stepCount, names);
        }
    }

    /// <summary>
    /// Returns every rule a contributed variation breaks, on the recipe version it was made for, which has
    /// <paramref name="lineCount"/> lines and <paramref name="stepCount"/> steps. The same rules as for the author's
    /// variation, with the fields under <c>variations[0]</c> so the editor shows them as it does there. The name
    /// must differ from <paramref name="takenNames"/>, the names of the recipe's other variations, and the variation
    /// needs a change or a step.
    /// </summary>
    public static IReadOnlyList<RuleError> CheckContributed(ContributedVariationSave save, int lineCount, int stepCount, IEnumerable<string> takenNames)
    {
        var errors = new List<RuleError>();
        var names = takenNames.Select(name => TextNormalizer.Normalize(name.Trim())).ToHashSet(StringComparer.Ordinal);
        var variation = save.AsVariation();
        CheckVariation(errors, "variations[0]", variation, lineCount, stepCount, names);
        if (variation is { Changes.Count: 0, Steps.Count: 0 })
            errors.Add(new("variations[0]", RecipeRule.NeedsChange));
        if (save.Language is not null && !RecipeLanguages.IsValid(save.Language))
            errors.Add(new("language", RecipeRule.UnknownValue));
        return errors;
    }

    // One variation: a name that is one line and not in names yet (it joins them), a code, and its changes and steps.
    private static void CheckVariation(List<RuleError> errors, string field, RecipeVariationSave variation, int lineCount, int stepCount, HashSet<string> names)
    {
        CheckLine(errors, $"{field}.name", variation.Name, VariationNameMax, required: true);
        var normalized = TextNormalizer.Normalize(variation.Name?.Trim() ?? "");
        if (normalized.Length > 0 && !names.Add(normalized))
            errors.Add(new($"{field}.name", RecipeRule.NotUnique));

        if (!Enum.IsDefined(variation.Code))
            errors.Add(new($"{field}.code", RecipeRule.UnknownValue));

        CheckVariationChanges(errors, field, variation.Changes, lineCount);
        CheckVariationSteps(errors, field, variation.Steps, stepCount);
    }

    private static void CheckVariationChanges(List<RuleError> errors, string variation, IReadOnlyList<RecipeVariationChangeSave>? changes, int lineCount)
    {
        if (changes is null)
        {
            errors.Add(new($"{variation}.changes", RecipeRule.Required));
            return;
        }

        if (changes.Count > VariationChangesMax)
        {
            errors.Add(new($"{variation}.changes", RecipeRule.TooMany));
            return;
        }

        var changed = new HashSet<int>();
        for (var index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            var field = $"{variation}.changes[{index}]";
            if (change is null)
            {
                errors.Add(new(field, RecipeRule.Required));
                continue;
            }

            if (!Enum.IsDefined(change.Kind))
            {
                errors.Add(new($"{field}.kind", RecipeRule.UnknownValue));
                continue;
            }

            if (change.Kind == VariationChangeKind.Add)
            {
                if (change.FromLine is not null)
                    errors.Add(new($"{field}.fromLine", RecipeRule.UnknownValue));
            }
            else if (change.FromLine is not { } from)
            {
                errors.Add(new($"{field}.fromLine", RecipeRule.Required));
            }
            else if (from < 0 || from >= lineCount)
            {
                errors.Add(new($"{field}.fromLine", RecipeRule.OutOfRange));
            }
            else if (!changed.Add(from))
            {
                errors.Add(new($"{field}.fromLine", RecipeRule.NotUnique));
            }

            if (change.Kind == VariationChangeKind.LeaveOut)
            {
                if (change.To is not null)
                    errors.Add(new($"{field}.to", RecipeRule.UnknownValue));
            }
            else if (change.To is null)
            {
                errors.Add(new($"{field}.to", RecipeRule.Required));
            }
            else
            {
                CheckIngredientLine(errors, $"{field}.to", change.To);
            }
        }
    }

    // A step replaces a base step, or follows one (-1 for before the first). A reader of the variation
    // sees the base steps and the added ones: at most StepsMax. So the list holds at most StepsMax steps.
    private static void CheckVariationSteps(List<RuleError> errors, string variation, IReadOnlyList<RecipeVariationStep>? steps, int baseStepCount)
    {
        if (steps is null)
        {
            errors.Add(new($"{variation}.steps", RecipeRule.Required));
            return;
        }

        if (steps.Count > StepsMax)
        {
            errors.Add(new($"{variation}.steps", RecipeRule.TooMany));
            return;
        }

        var replaced = new HashSet<int>();
        var added = 0;
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            var field = $"{variation}.steps[{index}]";
            if (step is null)
            {
                errors.Add(new(field, RecipeRule.Required));
                continue;
            }

            CheckStepFields(errors, field, step.Text, step.DurationMinutes);

            if (step.ReplacesStep is { } replaces)
            {
                if (step.AfterStep is not null)
                    errors.Add(new($"{field}.afterStep", RecipeRule.UnknownValue));
                if (replaces < 0 || replaces >= baseStepCount)
                    errors.Add(new($"{field}.replacesStep", RecipeRule.OutOfRange));
                else if (!replaced.Add(replaces))
                    errors.Add(new($"{field}.replacesStep", RecipeRule.NotUnique));
            }
            else if (step.AfterStep is { } after)
            {
                added++;
                if (after < -1 || after >= baseStepCount)
                    errors.Add(new($"{field}.afterStep", RecipeRule.OutOfRange));
            }
            else
            {
                errors.Add(new($"{field}.replacesStep", RecipeRule.UnknownValue));
            }
        }

        if (!StepsFit(baseStepCount, added))
            errors.Add(new($"{variation}.steps", RecipeRule.TooMany));
    }

    /// <summary>Returns true when the recipe's steps plus the steps a variation adds are at most <see cref="StepsMax"/>.</summary>
    public static bool StepsFit(int baseStepCount, int added) => baseStepCount + added <= StepsMax;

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
            errors.Add(new($"{field}.text", RecipeRule.Required));
        else if (trimmed.Length > StepTextMax)
            errors.Add(new($"{field}.text", RecipeRule.TooLong));

        if (minutes is < 0 or > StepMinutesMax)
            errors.Add(new($"{field}.durationMinutes", RecipeRule.OutOfRange));
    }

    // A one-line field: trimmed length, and no control characters (no line breaks, no tabs). A required
    // field of only characters that the normalized name drops (a zero-width space, a soft hyphen, a loose
    // accent mark) is empty too, because its normalized name would be empty.
    private static void CheckLine(List<RuleError> errors, string field, string? value, int max, bool required)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0 || (required && TextNormalizer.Normalize(text).Length == 0))
        {
            if (required)
                errors.Add(new(field, RecipeRule.Required));
            return;
        }

        if (text.Length > max)
            errors.Add(new(field, RecipeRule.TooLong));
        else if (text.Any(char.IsControl))
            errors.Add(new(field, RecipeRule.ControlCharacters));
    }
}
