using System.Globalization;
using System.Text;
using static RSipe.Lib.Import.LineScan;

namespace RSipe.Lib.Import;

/// <summary>Turns oven temperatures in °F into °C in a step text: "350 °F" becomes "175 °C".</summary>
public static class TemperatureText
{
    private const string Degrees = "°º˚";

    /// <summary>
    /// Returns <paramref name="text"/> with each number followed by "°F", "° F", "degrees F" or
    /// "degrees Fahrenheit" turned into °C, rounded to the nearest 5, and how many it turned.
    /// </summary>
    public static string ToCelsius(string text, out int converted)
    {
        converted = 0;
        var result = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            if (char.IsAsciiDigit(text[index]) && (index == 0 || !IsPartOfWord(text[index - 1])))
            {
                var digitsEnd = index;
                while (digitsEnd < text.Length && char.IsAsciiDigit(text[digitsEnd]))
                    digitsEnd++;

                if (digitsEnd - index <= 4 && TryReadMarker(text, digitsEnd, out var markerEnd))
                {
                    var fahrenheit = int.Parse(text.AsSpan(index, digitsEnd - index), NumberStyles.None, CultureInfo.InvariantCulture);
                    result.Append(Celsius(fahrenheit).ToString(CultureInfo.InvariantCulture)).Append(" °C");
                    converted++;
                    index = markerEnd;
                    continue;
                }

                // A range with one marker, "350-375°F" or "350 to 375 degrees F": both numbers are °F.
                if (digitsEnd - index <= 4 && TryReadRange(text, digitsEnd, out var secondStart, out var secondEnd, out var rangeEnd))
                {
                    var low = int.Parse(text.AsSpan(index, digitsEnd - index), NumberStyles.None, CultureInfo.InvariantCulture);
                    var high = int.Parse(text.AsSpan(secondStart, secondEnd - secondStart), NumberStyles.None, CultureInfo.InvariantCulture);
                    result.Append(Celsius(low).ToString(CultureInfo.InvariantCulture))
                        .Append(text, digitsEnd, secondStart - digitsEnd)
                        .Append(Celsius(high).ToString(CultureInfo.InvariantCulture)).Append(" °C");
                    converted++;
                    index = rangeEnd;
                    continue;
                }

                result.Append(text, index, digitsEnd - index);
                index = digitsEnd;
                continue;
            }

            result.Append(text[index]);
            index++;
        }

        return result.ToString();
    }

    /// <summary>Returns °F as °C, rounded to the nearest 5.</summary>
    public static int Celsius(int fahrenheit) =>
        (int)(Math.Round((fahrenheit - 32) * 5m / 9m / 5m, MidpointRounding.AwayFromZero) * 5);

    private static bool IsPartOfWord(char character) => char.IsLetterOrDigit(character) || character is '.' or ',';

    // After the first number: spaces, "-", "–", "—", "to" or "tot", spaces, a second number of at most
    // four digits and then the marker.
    private static bool TryReadRange(string text, int start, out int secondStart, out int secondEnd, out int end)
    {
        secondStart = secondEnd = end = start;
        var index = SkipSpaces(text, start);
        if (index < text.Length && text[index] is '-' or '–' or '—')
            index++;
        else if (string.Compare(text, index, "tot ", 0, 4, StringComparison.OrdinalIgnoreCase) == 0)
            index += 3;
        else if (string.Compare(text, index, "to ", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
            index += 2;
        else
            return false;

        index = SkipSpaces(text, index);
        secondStart = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
            index++;
        secondEnd = index;
        return secondEnd - secondStart is >= 1 and <= 4 && TryReadMarker(text, secondEnd, out end);
    }

    // After the digits: spaces, a degree sign or "degrees", spaces, then F or Fahrenheit.
    private static bool TryReadMarker(string text, int start, out int end)
    {
        end = start;
        var index = SkipSpaces(text, start);
        if (index < text.Length && Degrees.Contains(text[index], StringComparison.Ordinal))
            index++;
        else if (string.Compare(text, index, "degrees", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            index += 7;
        else
            return false;

        index = SkipSpaces(text, index);
        if (index >= text.Length || char.ToUpperInvariant(text[index]) != 'F')
            return false;

        if (string.Compare(text, index, "Fahrenheit", 0, 10, StringComparison.OrdinalIgnoreCase) == 0)
        {
            end = index + 10;
            return true;
        }

        // A lone F: the next character may not continue a word ("°Fresh" is not a temperature).
        if (index + 1 < text.Length && char.IsLetter(text[index + 1]))
            return false;

        end = index + 1;
        return true;
    }
}
