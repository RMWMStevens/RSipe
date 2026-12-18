using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

// The rules for variations: the author's, and the ones a member contributes.
public static partial class RecipeRules
{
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
        {
            errors.Add(new("variations[0]", RecipeRule.NeedsChange));
        }
        if (save.Language is not null && !RecipeLanguages.IsValid(save.Language))
        {
            errors.Add(new("language", RecipeRule.UnknownValue));
        }
        CheckBodySize(errors, BodyBytes(save));
        return errors;
    }

    // One variation: a name that is one line and not in names yet (it joins them), a code, and its changes and steps.
    private static void CheckVariation(List<RuleError> errors, string field, RecipeVariationSave variation, int lineCount, int stepCount, HashSet<string> names)
    {
        CheckLine(errors, $"{field}.name", variation.Name, VariationNameMax, required: true);
        var normalized = TextNormalizer.Normalize(variation.Name?.Trim() ?? "");
        if (normalized.Length > 0 && !names.Add(normalized))
        {
            errors.Add(new($"{field}.name", RecipeRule.NotUnique));
        }

        if (!Enum.IsDefined(variation.Code))
        {
            errors.Add(new($"{field}.code", RecipeRule.UnknownValue));
        }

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
                {
                    errors.Add(new($"{field}.fromLine", RecipeRule.UnknownValue));
                }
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
                {
                    errors.Add(new($"{field}.to", RecipeRule.UnknownValue));
                }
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
                {
                    errors.Add(new($"{field}.afterStep", RecipeRule.UnknownValue));
                }
                if (replaces < 0 || replaces >= baseStepCount)
                {
                    errors.Add(new($"{field}.replacesStep", RecipeRule.OutOfRange));
                }
                else if (!replaced.Add(replaces))
                {
                    errors.Add(new($"{field}.replacesStep", RecipeRule.NotUnique));
                }
            }
            else if (step.AfterStep is { } after)
            {
                added++;
                if (after < -1 || after >= baseStepCount)
                {
                    errors.Add(new($"{field}.afterStep", RecipeRule.OutOfRange));
                }
            }
            else
            {
                errors.Add(new($"{field}.replacesStep", RecipeRule.UnknownValue));
            }
        }

        if (!StepsFit(baseStepCount, added))
        {
            errors.Add(new($"{variation}.steps", RecipeRule.TooMany));
        }
    }

    /// <summary>Returns true when the recipe's steps plus the steps a variation adds are at most <see cref="StepsMax"/>.</summary>
    public static bool StepsFit(int baseStepCount, int added) => baseStepCount + added <= StepsMax;
}
