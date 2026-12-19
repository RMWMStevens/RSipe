using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Hosting;

namespace RSipe.App.Tests;

/// <summary>A body over the server's limit answers 413, not an error (docs/features/recipe-api.md, "The size budget").</summary>
public sealed class BodyTooLargeMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_ABodyOverTheServerLimit_Answers413InsteadOfThrowing()
    {
        var context = new DefaultHttpContext();
        var middleware = new BodyTooLargeMiddleware(
            _ => throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge), NullLogger<BodyTooLargeMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_AnotherBadRequest_PassesThrough()
    {
        var context = new DefaultHttpContext();
        var middleware = new BodyTooLargeMiddleware(
            _ => throw new BadHttpRequestException("Bad.", StatusCodes.Status400BadRequest), NullLogger<BodyTooLargeMiddleware>.Instance);

        await Assert.ThrowsAsync<BadHttpRequestException>(() => middleware.InvokeAsync(context));
    }
}
