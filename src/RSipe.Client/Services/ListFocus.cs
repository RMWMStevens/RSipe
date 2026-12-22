namespace RSipe.Client.Services;

/// <summary>Where the focus goes when a row leaves a list.</summary>
public static class ListFocus
{
    /// <summary>Returns the row after the one at <paramref name="index"/>, else the one before it, else null.</summary>
    public static T? Neighbour<T>(IReadOnlyList<T> list, int index)
        where T : class =>
        index + 1 < list.Count ? list[index + 1] : index > 0 ? list[index - 1] : null;
}
