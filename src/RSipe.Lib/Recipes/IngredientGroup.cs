namespace RSipe.Lib.Recipes;

/// <summary>
/// Ingredient lines under one section heading, as the recipe page and cooking mode show them.
/// <see cref="Start"/> is the position of the first line in the list the groups come from: the recipe's, or a variation's.
/// </summary>
public sealed record IngredientGroup(string? Section, int Start, IReadOnlyList<RecipeIngredientLine> Lines)
{
    /// <summary>Returns the lines in the author's order, a new group where the section changes.</summary>
    public static IReadOnlyList<IngredientGroup> Of(IReadOnlyList<RecipeIngredientLine> lines)
    {
        var groups = new List<(string? Section, int Start, List<RecipeIngredientLine> Lines)>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (groups.Count == 0 || groups[^1].Section != line.Section)
            {
                groups.Add((line.Section, index, []));
            }
            groups[^1].Lines.Add(line);
        }

        return [.. groups.Select(group => new IngredientGroup(group.Section, group.Start, group.Lines))];
    }
}
