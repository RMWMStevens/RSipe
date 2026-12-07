namespace RSipe.App.Hosting;

public static class ErrorHandlingExtensions
{
    /// <summary>
    /// Turns errors under <c>/api</c> into JSON ProblemDetails, without exception details.
    /// Other paths answer with the bare status code.
    /// </summary>
    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseWhen(context => ApiPaths.IsApi(context.Request.Path), api =>
        {
            api.UseExceptionHandler();
            api.UseStatusCodePages();
        });

        return app;
    }
}
