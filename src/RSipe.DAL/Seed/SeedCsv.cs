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

    /// <summary>
    /// Reads the data lines of <paramref name="csv"/> as rows, for a seed file whose first column names an ingredient. Each line is
    /// split on commas only: a line with a quote is refused. A line must hold <paramref name="fieldCount"/> fields and a first
    /// field that is not empty. <paramref name="read"/> turns the fields and the file's line number into a row.
    /// </summary>
    /// <exception cref="InvalidDataException">The header or a line breaks the format; the message names the line.</exception>
    public static IReadOnlyList<T> Parse<T>(string csv, string source, string header, int fieldCount, Func<string[], int, T> read)
    {
        var lines = Rows(csv, source, header);
        var rows = new List<T>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            var line = index + 2;
            if (lines[index].Contains('"', StringComparison.Ordinal))
                throw new InvalidDataException($"{source}, line {line}: holds a quote; fields are split on commas only.");

            var fields = lines[index].Split(',');
            if (fields.Length != fieldCount)
                throw new InvalidDataException($"{source}, line {line}: {fields.Length} fields instead of {fieldCount}.");
            if (fields[0].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: {header[..header.IndexOf(',', StringComparison.Ordinal)]} is empty.");

            rows.Add(read(fields, line));
        }

        return rows;
    }
}
