using System.Globalization;

namespace RSipe.Lib.Text;

/// <summary>What a <see cref="ContactDetails"/> search found.</summary>
public enum ContactKind
{
    Link,
    Email,
    Phone,
}

/// <summary>A link, email address or phone number in a text. <see cref="Bit"/> is the part of the text to take out.</summary>
public sealed record ContactFind(ContactKind Kind, string Bit);

/// <summary>
/// Finds a link, an email address or a phone number in typed text, for the server and the editor. Spam and phishing
/// need one of them to send a reader somewhere. It reads character by character: the Blazor client has no use for a
/// regular expression engine in its download.
/// </summary>
public static class ContactDetails
{
    private const int PhoneDigitsMin = 9;

    // The web endings a name without "http" or "www" counts with. A missing space after a full stop would make a link
    // of two words, so "to", "it" and "in" are left out, and "de" counts only with a path after it. "be" and "me" stay:
    // spam uses them often.
    private static readonly HashSet<string> WebEndings = new(StringComparer.OrdinalIgnoreCase)
    {
        "ai", "app", "be", "biz", "cc", "click", "cn", "co", "com", "dev", "eu", "fr", "gg", "info", "io", "link",
        "ly", "me", "net", "nl", "online", "org", "ru", "shop", "site", "store", "tk", "top", "tv", "uk", "xyz",
    };

    /// <summary>
    /// Returns the first link, email address or phone number in <paramref name="text"/>, or <see langword="null"/>.
    /// A link starts with <c>http://</c>, <c>https://</c> or <c>www.</c>, or is a name with a web ending such as
    /// <c>bit.ly</c>. With <paramref name="bareDomains"/> false that last kind passes, unless a path follows it.
    /// </summary>
    public static ContactFind? Find(string? text, bool bareDomains = true)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        // The emoji joiner stays in stored text, and it is invisible: it must not split a link.
        text = text.Replace("\u200D", "", StringComparison.Ordinal);

        (int Start, int End, ContactKind Kind)? first = null;
        void Take((int Start, int End)? found, ContactKind kind)
        {
            // At the same start the one that was looked for first stays: an email address before the domain in it.
            if (found is { } at && (first is null || at.Start < first.Value.Start))
            {
                first = (at.Start, at.End, kind);
            }
        }

        Take(FindEmail(text), ContactKind.Email);
        Take(FindScheme(text, "http://"), ContactKind.Link);
        Take(FindScheme(text, "https://"), ContactKind.Link);
        Take(FindWww(text), ContactKind.Link);
        Take(FindDomain(text, pathOnly: !bareDomains), ContactKind.Link);
        Take(FindPhone(text), ContactKind.Phone);

        return first is { } result ? new ContactFind(result.Kind, text[result.Start..result.End]) : null;
    }

    // A name, "@" and a domain with a dot and an ending of two letters or more.
    private static (int Start, int End)? FindEmail(string text)
    {
        for (var at = text.IndexOf('@'); at >= 0; at = text.IndexOf('@', at + 1))
        {
            var start = at;
            while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '.' or '_' or '-' or '+' or '%'))
            {
                start--;
            }

            var end = EndOfDomain(text, at + 1);
            var domain = text.AsSpan(at + 1, end - at - 1);
            var dot = domain.LastIndexOf('.');
            if (start < at && dot > 0 && IsEnding(domain[(dot + 1)..]))
                return (start, end);
        }

        return null;
    }

    private static bool IsEnding(ReadOnlySpan<char> ending)
    {
        if (ending.Length < 2)
            return false;

        foreach (var character in ending)
        {
            if (!char.IsLetter(character))
                return false;
        }

        return true;
    }

    private static (int Start, int End)? FindScheme(string text, string scheme)
    {
        var start = text.IndexOf(scheme, StringComparison.OrdinalIgnoreCase);
        return start < 0 ? null : (start, EndOfAddress(text, start + scheme.Length));
    }

    private static (int Start, int End)? FindWww(string text)
    {
        for (var start = text.IndexOf("www.", StringComparison.OrdinalIgnoreCase); start >= 0; start = text.IndexOf("www.", start + 1, StringComparison.OrdinalIgnoreCase))
        {
            if ((start == 0 || !char.IsLetterOrDigit(text[start - 1])) && start + 4 < text.Length && char.IsLetterOrDigit(text[start + 4]))
                return (start, EndOfAddress(text, start + 4));
        }

        return null;
    }

    // Names separated by dots, the last one a web ending: "example.com", "bit.ly/abc".
    private static (int Start, int End)? FindDomain(string text, bool pathOnly)
    {
        var start = 0;
        while (start < text.Length)
        {
            if (!char.IsLetterOrDigit(text[start]))
            {
                start++;
                continue;
            }

            var end = EndOfDomain(text, start);
            // An ellipsis ends a name, so the words on both sides of it are looked at: "more...bit.ly".
            var ellipsis = text.IndexOf("..", start, end - start, StringComparison.Ordinal);
            if (ellipsis >= 0)
            {
                end = ellipsis;
            }

            var domain = text[start..end];
            var dot = domain.LastIndexOf('.');
            // "(klaar.Top?)" asks a question: a path has more after its first sign than closing punctuation.
            var path = end < text.Length && text[end] is '/' or '?' or '#' && EndOfAddress(text, end + 1) > end + 1;
            if (dot > 0 && (path || !pathOnly) && IsWebEnding(domain[(dot + 1)..], path))
                return (start, path ? EndOfAddress(text, end + 1) : end);

            start = end + 1;
        }

        return null;
    }

    // "Stir the sauce.Be quick" is a missing space, not a web address: an ending with one capital first counts only
    // with a path after it, as in "Bit.Ly/abc".
    private static bool IsWebEnding(string ending, bool path) =>
        path
            ? WebEndings.Contains(ending) || ending.Equals("de", StringComparison.OrdinalIgnoreCase)
            : WebEndings.Contains(ending) && !(char.IsUpper(ending[0]) && ending.Skip(1).All(char.IsLower));

    // Where the letters, digits, hyphens and dots that start at "from" end, without the dots and hyphens at the end.
    private static int EndOfDomain(string text, int from)
    {
        var end = from;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '-' or '.'))
        {
            end++;
        }

        while (end > from && text[end - 1] is '-' or '.')
        {
            end--;
        }

        return end;
    }

    // Where the address ends: at the next space, without the punctuation that closes the sentence around it.
    private static int EndOfAddress(string text, int from)
    {
        var end = from;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        while (end > from && text[end - 1] is '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']' or '}' or '"' or '\'')
        {
            end--;
        }

        return end;
    }

    // Nine or more digits with one space, dash, dot or bracket between two of them at most, and an optional "+" first.
    // A dash with a space on each side counts as one ("06 - 12345678"), and so does a closing bracket with its space
    // ("(020) 123 45 67").
    private static (int Start, int End)? FindPhone(string text)
    {
        var index = 0;
        while (index < text.Length)
        {
            if (!char.IsAsciiDigit(text[index]))
            {
                index++;
                continue;
            }

            var start = index > 0 && text[index - 1] is '+' or '(' ? index - 1 : index;
            var digits = 0;
            var end = index;
            while (IsDigit(text, index))
            {
                digits++;
                index++;
                end = index;
                // "24-12-2025 18.00 uur": what follows a date and a space is a time, not more of the number.
                if (IsSpace(text, index) && IsDate(text.AsSpan(start, end - start).TrimStart('(')))
                    break;

                index += SeparatorBeforeDigit(text, index);
            }

            if (digits >= PhoneDigitsMin)
                return (start, end);
        }

        return null;
    }

    // The length of the separator at "from" when a digit follows it, else 0.
    private static int SeparatorBeforeDigit(string text, int from)
    {
        if (IsDigit(text, from + 1) && (IsSpace(text, from) || IsDash(text, from) || text[from] is '.' or '(' or ')'))
            return 1;

        if (IsDigit(text, from + 2) && text[from] == ')' && IsSpace(text, from + 1))
            return 2;

        return IsDigit(text, from + 3) && IsSpace(text, from) && IsDash(text, from + 1) && IsSpace(text, from + 2) ? 3 : 0;
    }

    // Day, month and year, or year, month and day, with dashes or dots: "24-12-2025", "2025-12-24".
    private static bool IsDate(ReadOnlySpan<char> number)
    {
        var first = number.IndexOfAny('-', '.');
        var last = number.LastIndexOfAny('-', '.');
        return (first is 1 or 2 && last - first is 2 or 3 && number.Length - last == 5)
            || (first == 4 && last == 7 && number.Length == 10);
    }

    private static bool IsDigit(string text, int index) => index < text.Length && char.IsAsciiDigit(text[index]);

    // A space of any width, not a line break.
    private static bool IsSpace(string text, int index) =>
        index < text.Length && char.GetUnicodeCategory(text[index]) == UnicodeCategory.SpaceSeparator;

    // A hyphen or a dash of any length.
    private static bool IsDash(string text, int index) =>
        index < text.Length && char.GetUnicodeCategory(text[index]) == UnicodeCategory.DashPunctuation;
}
