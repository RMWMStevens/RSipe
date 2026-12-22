namespace RSipe.Client.Services;

/// <summary>Where the focus goes when a row leaves a list or moves in it.</summary>
public static class ListFocus
{
    /// <summary>Returns the row after the one at <paramref name="index"/>, else the one before it, else null.</summary>
    public static T? Neighbour<T>(IReadOnlyList<T> list, int index)
        where T : class =>
        index + 1 < list.Count ? list[index + 1] : index > 0 ? list[index - 1] : null;

    /// <summary>
    /// For a list the row at <paramref name="removed"/> already left, with <paramref name="count"/> rows now: returns the place
    /// of the row that came after it, else of the one before it, else -1.
    /// </summary>
    public static int After(int removed, int count) => Math.Min(removed, count - 1);

    /// <summary>
    /// Returns true when the up arrow takes the focus after a move: the pressed arrow, or the other one when the pressed one is
    /// off now.
    /// </summary>
    public static bool UpArrow(bool pressedUp, bool canMoveUp, bool canMoveDown) => pressedUp ? canMoveUp : !canMoveDown;
}
