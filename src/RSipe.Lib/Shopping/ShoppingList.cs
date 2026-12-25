using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The recipes the cook picked for one shopping trip, oldest first, and the staples the cook moved onto
/// the list. Kept on the device (<see cref="ShoppingText"/>).
/// </summary>
public sealed class ShoppingList
{
    /// <summary>At most this many recipes are on the list.</summary>
    public const int Max = 20;

    private readonly List<ShoppingPick> _picks;
    private readonly SortedSet<int> _staples;

    /// <summary>
    /// Makes a list of <paramref name="picks"/> and <paramref name="movedStaples"/> (catalogue ingredient
    /// ids). A pick with servings or a variation outside the recipe rules, a repeated recipe and any pick past
    /// <see cref="Max"/> are left out, so a damaged copy never gives a list the rules forbid.
    /// </summary>
    public ShoppingList(IEnumerable<ShoppingPick> picks, IEnumerable<int> movedStaples)
    {
        _picks = [];
        foreach (var pick in picks)
        {
            if (_picks.Count < Max && IsValid(pick) && !_picks.Exists(other => other.RecipeId == pick.RecipeId))
            {
                _picks.Add(pick);
            }
        }

        _staples = [.. movedStaples.Where(id => id >= 1)];
        if (_picks.Count == 0)
        {
            _staples.Clear();
        }
    }

    public ShoppingList() : this([], [])
    {
    }

    public IReadOnlyList<ShoppingPick> Picks => _picks;

    /// <summary>The catalogue ids of the staples the cook moved onto the list.</summary>
    public IReadOnlySet<int> MovedStaples => _staples;

    /// <summary>
    /// Puts a recipe on the list at <paramref name="servings"/>, as the newest one. A recipe that is on the list keeps its place,
    /// its variation and its swaps state, and takes the new servings (the stepper and the week plan use this). A new one reads
    /// "as the recipe opens" (<see cref="ShoppingPick.Variation"/> is <see langword="null"/>), with the swaps on.
    /// </summary>
    public ShoppingSet Set(int recipeId, decimal servings)
    {
        if (!ServingRules.IsStorable(servings))
            throw new ArgumentOutOfRangeException(nameof(servings), servings, "Not a valid number of servings.");

        var existing = _picks.Find(other => other.RecipeId == recipeId);
        return Set(existing is null ? new ShoppingPick(recipeId, servings) : existing with { Servings = servings });
    }

    /// <summary>
    /// Puts <paramref name="pick"/> on the list as the newest recipe; a recipe that is on the list keeps its place, and the pick
    /// replaces the one it had (the recipe page's Add). A recipe is on the list once, whatever its variation.
    /// </summary>
    public ShoppingSet Set(ShoppingPick pick)
    {
        if (!IsValid(pick))
            throw new ArgumentOutOfRangeException(nameof(pick), pick, "Not a valid shopping list pick.");

        var index = _picks.FindIndex(other => other.RecipeId == pick.RecipeId);
        if (index >= 0)
        {
            if (_picks[index] == pick)
                return ShoppingSet.Same;

            _picks[index] = pick;
            return ShoppingSet.Changed;
        }

        if (_picks.Count >= Max)
            return ShoppingSet.Full;

        _picks.Add(pick);
        return ShoppingSet.Added;
    }

    /// <summary>
    /// As <see cref="Set(int, decimal)"/>, with the day the recipe is shopped for (the week plan's Add). The day replaces
    /// the one the pick had.
    /// </summary>
    public ShoppingSet Set(int recipeId, decimal servings, DateOnly? shoppingDay)
    {
        if (!ServingRules.IsStorable(servings))
            throw new ArgumentOutOfRangeException(nameof(servings), servings, "Not a valid number of servings.");

        var existing = _picks.Find(other => other.RecipeId == recipeId) ?? new ShoppingPick(recipeId, servings);
        return Set(existing with { Servings = servings, ShoppingDay = shoppingDay });
    }

    /// <summary>
    /// Gives the pick of <paramref name="recipeId"/> the id <paramref name="newId"/>, in its place. When that id is on the
    /// list already, its pick stays and this one goes, so no recipe is on the list twice. False when it is not on the list.
    /// </summary>
    public bool Rename(int recipeId, int newId)
    {
        var index = _picks.FindIndex(pick => pick.RecipeId == recipeId);
        if (index < 0)
            return false;

        if (_picks.Exists(pick => pick.RecipeId == newId))
        {
            _picks.RemoveAt(index);
            return true;
        }

        _picks[index] = _picks[index] with { RecipeId = newId };
        return true;
    }

    /// <summary>
    /// Takes a recipe off the list. The last one going takes the moved staples with it. Returns what went, so
    /// <see cref="Restore"/> can put it back, or <see langword="null"/> for a recipe that was not on the list.
    /// </summary>
    public ShoppingRemoved? Remove(int recipeId)
    {
        var index = _picks.FindIndex(pick => pick.RecipeId == recipeId);
        if (index < 0)
            return null;

        var pick = _picks[index];
        _picks.RemoveAt(index);
        int[] staples = [];
        if (_picks.Count == 0)
        {
            staples = [.. _staples];
            _staples.Clear();
        }

        return new ShoppingRemoved(pick, index, staples);
    }

    /// <summary>
    /// Puts back what <see cref="Remove"/> took, in its old place, or at the end of a list that is shorter now. A recipe that is
    /// on the list again keeps the pick it has, and a full list takes nothing.
    /// </summary>
    public ShoppingSet Restore(ShoppingRemoved removed)
    {
        if (_picks.Exists(pick => pick.RecipeId == removed.Pick.RecipeId))
            return ShoppingSet.Same;

        if (_picks.Count >= Max)
            return ShoppingSet.Full;

        _picks.Insert(Math.Min(removed.Index, _picks.Count), removed.Pick);
        _staples.UnionWith(removed.Staples);
        return ShoppingSet.Added;
    }

    /// <summary>Moves a staple onto the list, so its amount is on the list and in the export.</summary>
    public void MoveStaple(int ingredientId)
    {
        if (ingredientId >= 1)
        {
            _staples.Add(ingredientId);
        }
    }

    public void Clear()
    {
        _picks.Clear();
        _staples.Clear();
    }

    private static bool IsValid(ShoppingPick pick) =>
        // A negative id is a recipe that is only on this device.
        pick.RecipeId != 0 && ServingRules.IsStorable(pick.Servings)
        && (pick.Variation is null || pick.Variation <= RecipeRules.VariationsMax)
        && (pick.VariationName is null || pick.VariationName.Length <= RecipeRules.VariationNameMax);
}
