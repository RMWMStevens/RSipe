namespace RSipe.Lib.Import;

/// <summary>Why an AI import found no recipe. Each reason has its own message in the app.</summary>
public enum AiImportReason
{
    /// <summary>No provider key is set, or the provider refused it.</summary>
    NotSetUp,

    /// <summary>The provider's API allowance is used up until next month (402).</summary>
    Paused,

    /// <summary>The provider is busy (429).</summary>
    Busy,

    /// <summary>The provider did not answer, or its answer was not usable.</summary>
    Failed,

    /// <summary>The photo or the text holds no recipe.</summary>
    NoRecipe,

    /// <summary>The read took longer than the photo time-out. Only a photo job answers it; a text import answers <see cref="Failed"/>.</summary>
    TimedOut,

    /// <summary>A job that the app stopped (a restart) before the read ended. Only a job has it.</summary>
    Stopped,
}
