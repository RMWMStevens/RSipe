namespace RSipe.DAL.Seed;

/// <summary>What the seed readers share: splitting the text of a seed file into its data lines.</summary>
internal static class SeedCsv
{
    /// <summary>
    /// Returns the lines of <paramref name="csv"/> after the header line, without a last empty line. The data line
    /// at index <c>i</c> of the result is line <c>i + 2</c> of the file.
    /// </summary>
    /// <exception cref="InvalidDataException">The first line is not <paramref name="header"/>; the message names <paramref name="source"/>.</exception>
    public static IReadOnlyList<string> Rows(string csv, string source, string header)
    {
        var lines = csv.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
        if (lines.Count == 0 || lines[0] != header)
            throw new InvalidDataException($"{source}: the first line must be '{header}'.");

        return lines.Skip(1).ToList();
    }
}
