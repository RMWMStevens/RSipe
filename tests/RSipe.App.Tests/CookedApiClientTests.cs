using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;

namespace RSipe.App.Tests;

/// <summary>The client's Undo of a Cooked save: an open week page reads again on <see cref="CookedApi.Undone"/>.</summary>
public sealed class CookedApiClientTests
{
    [Theory]
    [InlineData(HttpStatusCode.NoContent, ApiOutcome.Ok, 1)]
    [InlineData(HttpStatusCode.BadRequest, ApiOutcome.Invalid, 0)]
    [InlineData(HttpStatusCode.InternalServerError, ApiOutcome.Failed, 0)]
    public async Task UndoAsync_RaisesUndoneOnlyWhenTheRowsAreGone(HttpStatusCode status, ApiOutcome expected, int raised)
    {
        // Undo reads no "Who's eating" pick, so the eating calls are not needed.
        var api = new CookedApi(new HttpClient(new FixedHandler(status)) { BaseAddress = new Uri("http://localhost") }, NullLogger<CookedApi>.Instance, null!, Support.RecipeKit.Status());
        var count = 0;
        api.Undone += () => count++;

        var result = await api.UndoAsync(5, [1, 2]);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(raised, count);
    }

    private sealed class FixedHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }
}
