namespace RSipe.Lib.Import;

/// <summary>Why an AI import found no recipe. Each reason has its own message in the app. Stored as its number, so keep the numbers.</summary>
public enum AiImportReason
{
    /// <summary>No provider key is set, or the provider refused it.</summary>
    NotSetUp = 0,

    /// <summary>The provider's API allowance is used up until next month (402).</summary>
    Paused = 1,

    /// <summary>The provider is busy (429).</summary>
    Busy = 2,

    /// <summary>The provider did not answer, or its answer was not usable.</summary>
    Failed = 3,

    /// <summary>The photo or the text holds no recipe.</summary>
    NoRecipe = 4,

    /// <summary>The read took longer than the photo time-out. Only a photo job answers it; a text import answers <see cref="Failed"/>.</summary>
    TimedOut = 5,

    /// <summary>A job that the app stopped (a restart) before the read ended. Only a job has it.</summary>
    Stopped = 6,
}
