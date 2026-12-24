using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.AtHome;

namespace RSipe.App.Tests;

/// <summary>The client's Undo of an At home removal: the pages read again only after it saved.</summary>
public sealed class AtHomeApiClientTests
{
    [Theory]
    [InlineData(HttpStatusCode.Created, ApiOutcome.Ok, 1)]
    [InlineData(HttpStatusCode.Conflict, ApiOutcome.Conflict, 0)]
    [InlineData(HttpStatusCode.BadRequest, ApiOutcome.Invalid, 0)]
    [InlineData(HttpStatusCode.InternalServerError, ApiOutcome.Failed, 0)]
    public async Task RestoreAsync_RaisesRestored_OnlyWhenTheItemIsBack(HttpStatusCode status, ApiOutcome expected, int raised)
    {
        var item = new AtHomeItem(3, null, "soup", 2, null, false);
        var answer = new HttpResponseMessage(status) { Content = status == HttpStatusCode.Created ? JsonContent.Create(item, RSipeJsonContext.Default.AtHomeItem) : null };
        var api = new AtHomeApi(new HttpClient(new FixedHandler(answer)) { BaseAddress = new Uri("http://localhost") },
            NullLogger<AtHomeApi>.Instance, RecipeKit.Status(), new KeptAtHome(new FakeStorage()));
        var count = 0;
        api.Restored += () => count++;

        var result = await api.RestoreAsync(null, new AtHomeAddRequest(null, "soup", null, null, false, 2));

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(raised, count);
    }

    private sealed class FixedHandler(HttpResponseMessage answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer);
    }
}
