namespace RSipe.App.Hosting;

public static class ErrorHandlingExtensions
{
    /// <summary>
    /// Turns errors under <c>/api</c> into JSON ProblemDetails, without exception details.
    /// A request body over the limit answers 413 (<see cref="BodyTooLargeMiddleware"/>), not 500.
    /// Other paths answer with the bare status code, a crash too: handled here, the 500 keeps the
    /// security headers, which Kestrel would drop from an unhandled one.
    /// </summary>
    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        app.UseWhen(context => ApiPaths.IsApi(context.Request.Path), api =>
        {
            api.UseExceptionHandler();
            api.UseStatusCodePages();
            api.UseMiddleware<BodyTooLargeMiddleware>();
        });
        app.UseWhen(context => !ApiPaths.IsApi(context.Request.Path), pages =>
            pages.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = _ => Task.CompletedTask }));

        return app;
    }
}
