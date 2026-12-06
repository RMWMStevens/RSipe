namespace RSipe.Lib.Statistics;

public static class Median
{
    /// <summary>
    /// Returns the median of <paramref name="values"/>, or <see langword="null"/> when there are none.
    /// For an even count it returns the mean of the two middle values.
    /// </summary>
    public static double? Of(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
            return null;

        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[middle]
            : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
