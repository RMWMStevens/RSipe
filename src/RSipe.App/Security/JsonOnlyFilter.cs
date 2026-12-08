namespace RSipe.App.Security;

/// <summary>
/// Answers 415 to a call that changes data and sends a body that is not JSON. A form on another site
/// can post a form body without asking the browser first, but not a JSON body, so this closes one
/// way of sending a call from another site. Calls without a body pass.
/// </summary>
public sealed class JsonOnlyFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || request.ContentType is null || request.HasJsonContentType())
            return next(context);

        return ValueTask.FromResult<object?>(TypedResults.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType));
    }
}
