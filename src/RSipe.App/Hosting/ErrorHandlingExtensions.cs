namespace RSipe.App.Hosting;

public static class ErrorHandlingExtensions
{
    /// <summary>
    /// Turns errors under <c>/api</c> into JSON ProblemDetails, without exception details.
    /// A request body over the limit answers 413 (<see cref="BodyTooLargeMiddleware"/>), not 500.
    /// Other paths answer with the bare status code.
    /// </summary>
    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        app.UseWhen(context => ApiPaths.IsApi(context.Request.Path), api =>
        {
            api.UseExceptionHandler();
            api.UseStatusCodePages();
            api.UseMiddleware<BodyTooLargeMiddleware>();
        });

        return app;
    }
}
