using System.Text;
using RSipe.Lib.Week;

namespace RSipe.App.Push;

/// <summary>What one plan has to move from the freezer to the fridge. <see cref="Name"/> is <see langword="null"/> for "Only me".</summary>
public sealed record PlanThaw(string? Name, IReadOnlyList<ThawItem> Items);

/// <summary>The words of the freezer reminder, in Dutch or English: the same lines as the week page's "For tomorrow".</summary>
public static class ReminderText
{
    // A notification shows a few lines, and a push holds about 4 KB.
    private const int LinesMax = 12;
    private const int LineMax = 100;

    public static string Title(string language) =>
        language == "nl" ? "Voor morgen: van vriezer naar koelkast" : "For tomorrow: freezer to fridge";

    /// <summary>One line per thing to move. With more than one plan, each plan's lines come under its name.</summary>
    public static string Body(string language, IReadOnlyList<PlanThaw> plans)
    {
        var lines = new List<string>();
        foreach (var plan in plans)
        {
            if (plans.Count > 1)
            {
                lines.Add((plan.Name ?? (language == "nl" ? "Alleen ik" : "Only me")) + ":");
            }

            lines.AddRange(plan.Items.Select(item => Line(language, item)));
        }

        var body = new StringBuilder();
        foreach (var line in lines.Take(LinesMax))
        {
            body.Append(body.Length > 0 ? "\n" : "").Append(Cut(line));
        }

        return lines.Count > LinesMax ? body.Append("\n…").ToString() : body.ToString();
    }

    private static string Line(string language, ThawItem item) => item switch
    {
        { Kind: ThawKind.Ingredient } => $"{item.RecipeName}: {item.IngredientName}",
        { Portions: 1 } => $"{item.RecipeName}: {(language == "nl" ? "1 portie" : "1 portion")}",
        { Portions: > 1 } => $"{item.RecipeName}: {item.Portions} {(language == "nl" ? "porties" : "portions")}",
        _ => item.RecipeName,
    };

    // Cuts between characters, never inside a surrogate pair.
    private static string Cut(string line)
    {
        if (line.Length <= LineMax)
        {
            return line;
        }

        var length = char.IsHighSurrogate(line[LineMax - 1]) ? LineMax - 1 : LineMax;
        return line[..length] + "…";
    }
}
