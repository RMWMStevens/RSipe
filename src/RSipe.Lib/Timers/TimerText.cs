using System.Globalization;
using System.Text;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using static RSipe.Lib.Text.StoredText;

namespace RSipe.Lib.Timers;

/// <summary>
/// The timers as plain text, for the copy the app keeps on the device so they survive a restart.
/// Reading it needs no JSON (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then one record per timer. Records are separated by the ASCII record
/// separator (U+001E), fields by the unit separator (U+001F): recipe id, step number, state (R, P or D),
/// the end time in milliseconds since 1 January 1970 UTC (running and done timers, else empty), the time
/// left in milliseconds (paused timers, else empty), alerted (1 or 0), the timer's name (the recipe's name, with the variation's name in brackets) and the variation's
/// number (0 for the recipe as written, negative for a variation another member added). Names never hold control characters: <see cref="Encode"/> turns
/// any into a space. Version <c>v1</c> has no variation field and reads as variation 0. Version <c>v3</c> adds the box's barcode as a ninth
/// field (empty for a recipe step); the text is <c>v3</c> only while a product timer exists, else <c>v2</c>.
/// </remarks>
public static class TimerText
{
    private const string VersionWithProduct = "v3";
    private const string Version = "v2";
    private const string VersionWithoutVariation = "v1";

    // The recipe's name, then the variation's in brackets (" (" and ")" are 3 characters).
    private const int TimerNameMax = RecipeRules.NameMax + RecipeRules.VariationNameMax + 3;

    public static string Encode(IEnumerable<StepTimer> timers)
    {
        // A text with product timers is v3; without them it stays v2, so the release before still reads the timers of recipe steps.
        var all = timers.ToList();
        var withProducts = all.Exists(timer => timer.Key.IsProduct);
        var text = new StringBuilder(withProducts ? VersionWithProduct : Version);
        foreach (var timer in all)
        {
            var running = timer.State is TimerState.Running or TimerState.Done;
            text.Append(RecordSeparator)
                .Append(timer.Key.RecipeId.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.Key.Step.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.State switch { TimerState.Running => 'R', TimerState.Paused => 'P', _ => 'D' }).Append(FieldSeparator)
                .Append(running ? timer.EndsAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture) : "").Append(FieldSeparator)
                .Append(running ? "" : ((long)timer.Left.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.Alerted ? '1' : '0').Append(FieldSeparator)
                .Append(TextNormalizer.ReplaceControls(timer.RecipeName)).Append(FieldSeparator)
                .Append(timer.Key.Variation.ToString(CultureInfo.InvariantCulture));
            if (withProducts)
            {
                text.Append(FieldSeparator).Append(timer.Key.Barcode);
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Returns the timers in <paramref name="text"/>. Missing text, text of another version and a
    /// damaged record give no timer for that record: one bad record never takes the others along.
    /// A second timer for the same step is dropped.
    /// </summary>
    public static IReadOnlyList<StepTimer> Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var records = text.Split(RecordSeparator);
        var fieldCount = records[0] switch
        {
            VersionWithProduct => 9,
            Version => 8,
            VersionWithoutVariation => 7,
            _ => 0,
        };
        if (fieldCount == 0)
            return [];

        var timers = new List<StepTimer>(records.Length - 1);
        foreach (var record in records.AsSpan(1))
        {
            if (TryDecode(record, fieldCount, out var timer) && !timers.Exists(other => other.Key == timer.Key))
            {
                timers.Add(timer);
            }
        }

        return timers;
    }

    private static bool TryDecode(string record, int fieldCount, out StepTimer timer)
    {
        timer = null!;
        var fields = record.Split(FieldSeparator);
        var variation = 0L;
        var recipeId = 0;
        if (fields.Length != fieldCount
            || (fields[0] != "0" && !TryRecipeId(fields[0], out recipeId))
            || !TryNumber(fields[1], out var step) || step < 1 || step > RecipeRules.StepsMax
            || fields[5] is not ("0" or "1")
            || (fieldCount >= 8 && !RecipeVariations.TryParseNumber(fields[7], out variation))
            || !TryKey(recipeId, (int)step, (int)variation, fieldCount == 9 ? fields[8] : "", out var key))
        {
            return false;
        }

        var name = fields[6].Length > TimerNameMax ? fields[6][..TimerNameMax] : fields[6];
        var alerted = fields[5] == "1";

        switch (fields[2])
        {
            // A running timer is never alerted: the alert comes when it ends.
            case "R" when fields[4].Length == 0 && !alerted && TryTime(fields[3], out var endsAt):
                timer = new StepTimer(key, name, TimerState.Running, endsAt, TimeSpan.Zero, false);
                return true;
            case "D" when fields[4].Length == 0 && TryTime(fields[3], out var endedAt):
                timer = new StepTimer(key, name, TimerState.Done, endedAt, TimeSpan.Zero, alerted);
                return true;
            case "P" when fields[3].Length == 0 && !alerted && TryNumber(fields[4], out var leftMilliseconds)
                && leftMilliseconds > 0 && leftMilliseconds <= RecipeRules.StepMinutesMax * 60_000L:
                timer = new StepTimer(key, name, TimerState.Paused, DateTimeOffset.UnixEpoch, TimeSpan.FromMilliseconds(leftMilliseconds), false);
                return true;
            default:
                return false;
        }
    }

    // A step timer names a recipe (negative for one that is only on this device) and has no barcode. A product timer has a
    // stored barcode, recipe 0, step 1 and variation 0.
    private static bool TryKey(int recipeId, int step, int variation, string barcode, out TimerKey key)
    {
        key = default;
        if (barcode.Length == 0)
        {
            key = new TimerKey(recipeId, step, variation);
            return recipeId != 0;
        }

        if (recipeId != 0 || step != 1 || variation != 0 || !Barcode.TryNormalize(barcode, out var stored) || stored != barcode)
            return false;

        key = TimerKey.Product(barcode);
        return true;
    }

    private static bool TryTime(string text, out DateTimeOffset time)
    {
        time = default;
        if (!TryNumber(text, out var milliseconds) || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
            return false;

        time = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        return true;
    }
}
