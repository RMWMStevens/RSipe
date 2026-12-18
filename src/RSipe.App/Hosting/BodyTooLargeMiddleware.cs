namespace RSipe.App.Hosting;

/// <summary>
/// Answers 413 when a request body is over the server's limit. Kestrel throws <see cref="BadHttpRequestException"/>
/// when an endpoint reads such a body. Left alone, the exception handler turns it into a 500 and an error in the log.
/// </summary>
public sealed class BodyTooLargeMiddleware(RequestDelegate next, ILogger<BodyTooLargeMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge && !context.Response.HasStarted)
        {
            logger.LogWarning("{Method} {Path}: request body over the limit", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        }
    }
}
