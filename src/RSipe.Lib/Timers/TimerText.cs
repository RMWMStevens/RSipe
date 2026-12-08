using System.Globalization;
using System.Text;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Timers;

/// <summary>
/// The timers as plain text, for the copy the app keeps on the device so they survive a restart.
/// Reading it needs no JSON (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then one record per timer. Records are separated by the ASCII record
/// separator (U+001E), fields by the unit separator (U+001F): recipe id, step number, state (R, P or D),
/// the end time in milliseconds since 1 January 1970 UTC (running and done timers, else empty), the time
/// left in milliseconds (paused timers, else empty), the length in seconds, alerted (1 or 0) and the
/// recipe's name. Names never hold control characters: <see cref="Encode"/> turns any into a space.
/// </remarks>
public static class TimerText
{
    private const char RecordSeparator = '\u001E';
    private const char FieldSeparator = '\u001F';
    private const string Version = "v1";

    public static string Encode(IEnumerable<StepTimer> timers)
    {
        var text = new StringBuilder(Version);
        foreach (var timer in timers)
        {
            var running = timer.State is TimerState.Running or TimerState.Done;
            text.Append(RecordSeparator)
                .Append(timer.Key.RecipeId.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.Key.Step.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.State switch { TimerState.Running => 'R', TimerState.Paused => 'P', _ => 'D' }).Append(FieldSeparator)
                .Append(running ? timer.EndsAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture) : "").Append(FieldSeparator)
                .Append(running ? "" : ((long)timer.Left.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(((long)timer.Length.TotalSeconds).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(timer.Alerted ? '1' : '0').Append(FieldSeparator)
                .Append(Clean(timer.RecipeName));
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
        if (records[0] != Version)
            return [];

        var timers = new List<StepTimer>(records.Length - 1);
        foreach (var record in records.AsSpan(1))
        {
            if (TryDecode(record, out var timer) && !timers.Exists(other => other.Key == timer.Key))
                timers.Add(timer);
        }

        return timers;
    }

    private static bool TryDecode(string record, out StepTimer timer)
    {
        timer = null!;
        var fields = record.Split(FieldSeparator);
        if (fields.Length != 8
            || !TryNumber(fields[0], out var recipeId) || recipeId is < 1 or > int.MaxValue
            || !TryNumber(fields[1], out var step) || step < 1 || step > RecipeRules.StepsMax
            || !TryNumber(fields[5], out var lengthSeconds) || lengthSeconds < 60 || lengthSeconds > RecipeRules.StepMinutesMax * 60L
            || fields[6] is not ("0" or "1"))
        {
            return false;
        }

        var key = new TimerKey((int)recipeId, (int)step);
        var name = fields[7].Length > RecipeRules.NameMax ? fields[7][..RecipeRules.NameMax] : fields[7];
        var length = TimeSpan.FromSeconds(lengthSeconds);
        var alerted = fields[6] == "1";

        switch (fields[2])
        {
            // A running timer is never alerted: the alert comes when it ends.
            case "R" when fields[4].Length == 0 && !alerted && TryTime(fields[3], out var endsAt):
                timer = new StepTimer(key, name, length, TimerState.Running, endsAt, TimeSpan.Zero, false);
                return true;
            case "D" when fields[4].Length == 0 && TryTime(fields[3], out var endedAt):
                timer = new StepTimer(key, name, length, TimerState.Done, endedAt, TimeSpan.Zero, alerted);
                return true;
            case "P" when fields[3].Length == 0 && !alerted && TryNumber(fields[4], out var leftMilliseconds)
                && leftMilliseconds > 0 && leftMilliseconds <= lengthSeconds * 1000:
                timer = new StepTimer(key, name, length, TimerState.Paused, DateTimeOffset.UnixEpoch, TimeSpan.FromMilliseconds(leftMilliseconds), false);
                return true;
            default:
                return false;
        }
    }

    private static bool TryNumber(string text, out long value) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static bool TryTime(string text, out DateTimeOffset time)
    {
        time = default;
        if (!TryNumber(text, out var milliseconds) || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
            return false;

        time = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        return true;
    }

    private static string Clean(string? text) =>
        text is null ? "" : string.Create(text.Length, text, (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
                span[index] = char.IsControl(source[index]) ? ' ' : source[index];
        });
}
