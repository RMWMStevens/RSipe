namespace RSipe.Client.Services;

/// <summary>How a call to the API ended.</summary>
public enum ApiOutcome
{
    Ok,
    /// <summary>401: nobody is signed in.</summary>
    SignedOut,
    /// <summary>403: someone else's recipe or contributed variation, an add by the recipe's author, or a call only an admin may make.</summary>
    Forbidden,
    /// <summary>404: no such recipe, variation, invite or member, or someone else's draft. For <c>/api/v1/me</c>: the login is off.</summary>
    NotFound,
    /// <summary>409: the recipe changed since the version the editor started from, or the invited address is taken.</summary>
    Conflict,
    /// <summary>
    /// 400: the input breaks rules; <see cref="ApiResult{T}.Errors"/> says which for a recipe, and
    /// <see cref="ApiResult{T}.Failure"/> why a sign-in failed.
    /// </summary>
    Invalid,
    /// <summary>413: the body is over the limit of the app or of the server in front of it (which may answer with an HTML page).</summary>
    TooLarge,
    /// <summary>429: a limit is reached; <see cref="ApiResult{T}.RetryAfter"/> says for how long.</summary>
    TooMany,
    /// <summary>503: the mail could not be sent, or the server is down.</summary>
    Unavailable,
    /// <summary>No answer, or an answer the app can't read.</summary>
    Failed,
}
