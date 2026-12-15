using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The brace rule (.editorconfig): an if, else or loop body goes without braces only when it is one return, break, continue,
/// throw or yield break, on the line below a one-line condition. IDE0011 cannot tell that case apart, so this test reads
/// the .cs and .razor files as text. A text scan: it checks only statements that start a line.
/// </summary>
public sealed partial class BracesTests
{
    private static readonly string[] Skipped = ["bin", "obj", "Migrations", "node_modules"];

    [Fact]
    public void EveryBodyWithoutBraces_IsAnExit()
    {
        var root = Repository.Root();
        var offenders = new[] { "src", "tests" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.Split('/').Any(Skipped.Contains))
            .SelectMany(file => Offenders(File.ReadAllLines(Path.Combine(root, file))).Select(line => $"{file}:{line}"))
            .ToList();

        Assert.True(offenders.Count == 0, $"These bodies need braces: {string.Join(", ", offenders)}.");
    }

    [Theory]
    [InlineData("if (a)\n    Run();")]
    [InlineData("if (a) Run();")]
    [InlineData("if (a) return x;")]
    [InlineData("else return x;")]
    [InlineData("else\n    Run();")]
    [InlineData("} else Run();")]
    [InlineData("else if (a)\n    x = 1;")]
    [InlineData("foreach (var item in items)\n    Run(item);")]
    [InlineData("for (var i = 0; i < 3; i++)\n    Run(i);")]
    [InlineData("while (a)\n    Run();")]
    [InlineData("do\n    Run();\nwhile (a);")]
    [InlineData("if (a &&\n    b)\n    Run();")]
    [InlineData("if (a) // why\n    Run();")]
    [InlineData("foreach (var item in items)\n    if (item)\n        return;")]
    [InlineData("if (a)\n    yield return 1;")]
    [InlineData("if (a)\n    returned = true;")]
    [InlineData("if (Text(\")\"))\n    Run();")]
    public void Offenders_FindsABodyThatNeedsBraces(string code)
    {
        Assert.NotEmpty(Offenders(code.Split('\n')));
    }

    [Theory]
    [InlineData("if (a)\n    return;")]
    [InlineData("if (a)\n    throw new InvalidOperationException();")]
    [InlineData("if (a)\n    return 1;\nelse\n    return 2;")]
    [InlineData("while (a)\n    break;")]
    [InlineData("for (var i = 0; i < 3; i++)\n    continue;")]
    [InlineData("if (a)\n    yield break;")]
    [InlineData("if (a)\n{\n    Run();\n}")]
    [InlineData("if (a) {\n    Run();\n}")]
    [InlineData("if (a &&\n    b)\n{\n    Run();\n}")]
    [InlineData("} else {\n    Run();\n}")]
    [InlineData("else if (a)\n    return;")]
    [InlineData("do\n{\n    Run();\n} while (a);")]
    [InlineData("do\n{\n    Run();\n}\nwhile (a);")]
    [InlineData("@if (a)\n{\n    <p>Text</p>\n}")]
    [InlineData("// if (a)\n//     Run();")]
    public void Offenders_AllowsBracesAndTheExits(string code)
    {
        Assert.Empty(Offenders(code.Split('\n')));
    }

    /// <summary>Returns the 1-based line of each body that needs braces.</summary>
    private static IEnumerable<int> Offenders(string[] lines)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith('*') || line.StartsWith("/*", StringComparison.Ordinal))
                continue;

            var header = Header().Match(line);
            if (!header.Success)
                continue;

            // The text after the condition's closing parenthesis, or after else or do.
            var end = i;
            var open = lines[i].Length - lines[i].TrimStart().Length + header.Groups["paren"].Index;
            var rest = header.Groups["paren"].Success ? AfterCondition(lines, ref end, open) : line[header.Length..];
            if (rest is null)
                continue;

            rest = rest.Trim();
            if (rest.StartsWith("//", StringComparison.Ordinal))
            {
                rest = "";
            }

            // The end of a do-while.
            if (rest == ";" && header.Groups["keyword"].Value == "while")
                continue;

            // A body on the header line needs braces, also an exit: the exit goes on the line below.
            if (rest.Length > 0)
            {
                if (!rest.StartsWith('{'))
                {
                    yield return end + 1;
                }

                continue;
            }

            var bodyLine = end + 1;
            while (bodyLine < lines.Length && (lines[bodyLine].Trim().Length == 0 || lines[bodyLine].Trim().StartsWith("//", StringComparison.Ordinal)))
            {
                bodyLine++;
            }

            if (bodyLine == lines.Length)
                continue;

            var body = lines[bodyLine].Trim();
            if (!body.StartsWith('{') && !Exit().IsMatch(body))
            {
                yield return bodyLine + 1;
            }
        }
    }

    /// <summary>Returns the text after the parenthesis that closes the one at <paramref name="open"/>, and sets <paramref name="line"/> to its line; null when it does not close.</summary>
    private static string? AfterCondition(string[] lines, ref int line, int open)
    {
        var depth = 0;
        var column = open;
        for (; line < lines.Length; line++, column = 0)
        {
            var text = lines[line];
            for (; column < text.Length; column++)
            {
                var c = text[column];
                if (c is '"' or '\'')
                {
                    // Skip a string or char literal, with its escapes.
                    for (column++; column < text.Length && text[column] != c; column++)
                    {
                        if (text[column] == '\\')
                        {
                            column++;
                        }
                    }
                }
                else if (c == '(')
                {
                    depth++;
                }
                else if (c == ')' && --depth == 0)
                {
                    return text[(column + 1)..];
                }
            }
        }

        return null;
    }

    [GeneratedRegex(@"^(?:\}\s*)?(?:(?:else\s+)?(?<keyword>if|for|foreach|while)\s*(?<paren>\()|(?<keyword>else|do)\b)")]
    private static partial Regex Header();

    [GeneratedRegex(@"^(return|break|continue|throw|yield\s+break)\b")]
    private static partial Regex Exit();
}
