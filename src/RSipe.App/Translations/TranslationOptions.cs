namespace RSipe.App.Translations;

/// <summary>
/// The sweep's settings under <c>Translation</c>. The provider's key and model are under <c>Mistral</c>, read by
/// <c>RSipe.Providers.Mistral</c>.
/// </summary>
public sealed class TranslationOptions
{
    public const string Section = "Translation";

    /// <summary>
    /// The most provider calls in one UTC day. The Pro plan's API allowance is the other limit; this one stops a loop from using it up. The count is
    /// kept in memory, so a restart starts it again.
    /// </summary>
    public int DailyCap { get; set; } = 200;

    /// <summary>The most of those calls for one author's recipes and variations, so one member cannot use up the day for all.</summary>
    public int AuthorDailyCap { get; set; } = 60;

    /// <summary>The minutes between sweeps. A publish or a save also wakes the sweep, after <see cref="WakeDelaySeconds"/>.</summary>
    public int SweepMinutes { get; set; } = 10;

    /// <summary>The seconds the sweep waits after a wake, so a run of saves is translated once.</summary>
    public int WakeDelaySeconds { get; set; } = 30;
}
