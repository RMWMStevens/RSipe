namespace RSipe.Client.Services;

/// <summary>
/// The browser's side of an API call, under <see cref="ApiClient"/>: it sends one and stops it. A test puts a fake server here.
/// </summary>
public interface IBrowserFetch
{
    /// <summary>
    /// Sends a call, with <paramref name="json"/> as its JSON body (null: no body), and returns the reply as
    /// <see cref="ApiAnswer.Parse"/> reads it. Cancelling <paramref name="cancel"/> stops the call.
    /// </summary>
    /// <exception cref="NoAnswerException">The browser got no answer.</exception>
    /// <exception cref="OperationCanceledException">The call was stopped.</exception>
    Task<string> SendAsync(string method, string path, string? json, CancellationToken cancel);
}
