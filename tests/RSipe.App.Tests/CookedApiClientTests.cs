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
    // 404: not all of At home was put back, but the rows are gone.
    [InlineData(HttpStatusCode.NotFound, ApiOutcome.NotFound, 1)]
    public async Task UndoAsync_RaisesUndoneOnlyWhenTheRowsAreGone(HttpStatusCode status, ApiOutcome expected, int raised)
    {
        // Undo reads no "Who's eating" pick, so the eating calls are not needed.
        var api = new CookedApi(Support.FakeFetch.Client(new FixedHandler(status)), NullLogger<CookedApi>.Instance, null!, Support.RecipeKit.Status());
        var count = 0;
        api.Undone += () => count++;

        var result = await api.UndoAsync(5, [1, 2]);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(raised, count);
    }

    [Fact]
    public async Task UndoAsync_SendsTakenOnlyWhenTheSaveTookSomething()
    {
        var handler = new FixedHandler(HttpStatusCode.NoContent);
        var api = new CookedApi(Support.FakeFetch.Client(handler), NullLogger<CookedApi>.Instance, null!, Support.RecipeKit.Status());
        var taken = Guid.NewGuid();

        await api.UndoAsync(5, [1, 2]);
        Assert.DoesNotContain("taken", handler.Asked!.Query, StringComparison.Ordinal);

        await api.UndoAsync(5, [], taken);
        Assert.Contains($"taken={taken}", handler.Asked!.Query, StringComparison.Ordinal);
    }

    private sealed class FixedHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }
}
