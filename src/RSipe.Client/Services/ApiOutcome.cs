namespace RSipe.Client.Services;

/// <summary>How a call to the recipe API ended.</summary>
public enum ApiOutcome
{
    Ok,
    /// <summary>401: nobody is signed in.</summary>
    SignedOut,
    /// <summary>403: the recipe is someone else's.</summary>
    NotYours,
    /// <summary>404: no such recipe, or someone else's draft.</summary>
    NotFound,
    /// <summary>409: the recipe changed since the version the editor started from.</summary>
    Stale,
    /// <summary>400: the recipe breaks rules; <see cref="ApiResult{T}.Errors"/> says which.</summary>
    Invalid,
    /// <summary>No answer, or an answer the app can't read.</summary>
    Failed,
}
