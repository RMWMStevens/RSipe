using System.Globalization;
using System.Text;
using static RSipe.Lib.Import.LineScan;

namespace RSipe.Lib.Import;

/// <summary>Turns oven temperatures in °F into °C in a step text: "350 °F" becomes "175 °C".</summary>
public static class TemperatureText
{
    private const string Degrees = "°º˚";

    // Words between the two numbers of a range, each with the space that follows it.
    private static readonly string[] RangeWords = ["tot ", "to ", "and ", "en ", "or ", "of "];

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
                {
                    digitsEnd++;
                }

                var fits = digitsEnd - index <= 4;
                var first = fits ? int.Parse(text.AsSpan(index, digitsEnd - index), NumberStyles.None, CultureInfo.InvariantCulture) : 0;
                if (fits && TryReadMarker(text, digitsEnd, first, out var markerEnd))
                {
                    var fahrenheit = first;
                    // "-4°F", "–4°F" (en dash) and "−4°F" (minus sign): a minus right before the number, after a space or a bracket, is its sign.
                    if (index > 0 && text[index - 1] is '-' or '–' or '−' && (index == 1 || text[index - 2] is ' ' or '('))
                    {
                        result.Length--;
                        fahrenheit = -fahrenheit;
                    }

                    result.Append(Celsius(fahrenheit).ToString(CultureInfo.InvariantCulture)).Append(" °C");
                    converted++;
                    index = markerEnd;
                    continue;
                }

                // A range with one marker, "350-375°F" or "350 to 375 degrees F": both numbers are °F.
                // "Step 2 - 350°F" is no range: the first number must be a temperature of its own.
                if (fits && TryReadRange(text, digitsEnd, out var separatorStart, out var secondStart, out var high, out var rangeEnd) && IsRange(first, high))
                {
                    var low = first;
                    // Both ends can round to the same 5 ("75-80°F"): then round to whole degrees, "24-27 °C".
                    var sameRounded = Celsius(low) == Celsius(high);
                    result.Append((sameRounded ? WholeCelsius(low) : Celsius(low)).ToString(CultureInfo.InvariantCulture))
                        .Append(text, separatorStart, secondStart - separatorStart)
                        .Append((sameRounded ? WholeCelsius(high) : Celsius(high)).ToString(CultureInfo.InvariantCulture)).Append(" °C");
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

    private static int WholeCelsius(int fahrenheit) =>
        (int)Math.Round((fahrenheit - 32) * 5m / 9m, MidpointRounding.AwayFromZero);

    private static bool IsPartOfWord(char character) => char.IsLetterOrDigit(character) || character is '.' or ',';

    // The two numbers are one range when they are close: "75-80", "350-375" and "425 to 350", not
    // "2 - 350" (a step number or an amount before a temperature).
    private static bool IsRange(int first, int second) => Math.Max(first, second) <= Math.Min(first, second) * 2;

    // After the first number: spaces, "-", "–", "—", "to", "tot", "and", "en", "or" or "of", spaces, a second number
    // of at most four digits (returned as second) and then the marker.
    // The first number may have a degree sign of its own ("350° to 375°F"); the separator starts after it.
    private static bool TryReadRange(string text, int start, out int separatorStart, out int secondStart, out int second, out int end)
    {
        secondStart = end = start;
        second = 0;
        separatorStart = start;
        if (separatorStart < text.Length && Degrees.Contains(text[separatorStart], StringComparison.Ordinal))
        {
            separatorStart++;
        }

        var index = SkipSpaces(text, separatorStart);
        if (index < text.Length && LineScan.IsDash(text[index]))
        {
            index++;
        }
        else if (RangeWords.FirstOrDefault(word => string.Compare(text, index, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0) is { } rangeWord)
        {
            index += rangeWord.Length - 1;
        }
        else
        {
            return false;
        }

        index = SkipSpaces(text, index);
        secondStart = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }
        if (index - secondStart is < 1 or > 4)
            return false;

        second = int.Parse(text.AsSpan(secondStart, index - secondStart), NumberStyles.None, CultureInfo.InvariantCulture);
        return TryReadMarker(text, index, second, out end);
    }

    // After the digits: spaces, a degree sign or "degrees", spaces, then F or Fahrenheit. A number from
    // 200 up may have only a capital F: "350F" (a smaller number with a lone F is not a temperature).
    private static bool TryReadMarker(string text, int start, int number, out int end)
    {
        end = start;
        var index = SkipSpaces(text, start);
        var bareF = number >= 200 && index < text.Length && text[index] == 'F';
        if (index < text.Length && Degrees.Contains(text[index], StringComparison.Ordinal))
        {
            index++;
        }
        else if (string.Compare(text, index, "degrees", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
        {
            index += 7;
        }
        else if (!bareF)
        {
            return false;
        }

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
