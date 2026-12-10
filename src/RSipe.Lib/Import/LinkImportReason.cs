namespace RSipe.Lib.Import;

/// <summary>Why a link import found no recipe. Each reason has its own message in the app.</summary>
public enum LinkImportReason
{
    /// <summary>Not an http or https address, or too long.</summary>
    BadLink,

    /// <summary>The address points to a machine inside a network, which RSipe does not fetch from.</summary>
    NotAllowed,

    /// <summary>The site answered with an error, such as 403 for a visitor that is not a browser.</summary>
    Refused,

    /// <summary>No answer in time, or the connection failed.</summary>
    Unreachable,

    /// <summary>The page is larger than the limit.</summary>
    TooBig,

    /// <summary>The page loaded, but holds no recipe data.</summary>
    NoRecipe,
}
