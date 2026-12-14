namespace RSipe.App.Translations;

/// <summary>
/// The sweep's settings under <c>Translation</c> (the provider's key and model are in the same section, read by
/// <c>RSipe.Providers.Translation</c>).
/// </summary>
public sealed class TranslationOptions
{
    public const string Section = "Translation";

    /// <summary>
    /// The most provider calls in one UTC day. Prepaid credit is the other limit; this one stops a loop from spending it. The count is
    /// kept in memory, so a restart starts it again.
    /// </summary>
    public int DailyCap { get; set; } = 200;

    /// <summary>The minutes between sweeps. A publish or a save also wakes the sweep, after <see cref="WakeDelaySeconds"/>.</summary>
    public int SweepMinutes { get; set; } = 10;

    /// <summary>The seconds the sweep waits after a wake, so a run of saves is translated once.</summary>
    public int WakeDelaySeconds { get; set; } = 30;
}
