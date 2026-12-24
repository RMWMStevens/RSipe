using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Offers;

namespace RSipe.App.Tests;

// The offers switch on the device (OffersState): a 404 means the feature is off, a failed call asks again next time.
public sealed class OffersStateTests
{
    [Fact]
    public async Task EnsureAsync_AnAnswer_SetsAvailableAndAsksOnlyOnce()
    {
        var sent = 0;
        var state = State(_ =>
        {
            sent++;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new StorePick(StoreChains.Jumbo), RSipeJsonContext.Default.StorePick),
            };
        });
        var raised = 0;
        state.Changed += () => raised++;

        await state.EnsureAsync();
        await state.EnsureAsync();

        Assert.True(state.Available);
        Assert.Equal(1, raised);
        Assert.Equal(1, sent);
    }

    [Fact]
    public async Task EnsureAsync_A404_MeansTheFeatureIsOff()
    {
        var state = State(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        await state.EnsureAsync();

        Assert.False(state.Available);
    }

    [Fact]
    public async Task EnsureAsync_AFailedCall_AsksAgainNextTime()
    {
        var sent = 0;
        var state = State(_ =>
        {
            sent++;
            return sent == 1
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new StorePick(StoreChains.Jumbo), RSipeJsonContext.Default.StorePick),
                };
        });

        await state.EnsureAsync();
        Assert.Null(state.Available);

        await state.EnsureAsync();
        Assert.True(state.Available);
        Assert.Equal(2, sent);
    }

    private static OffersState State(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var http = new HttpClient(new Handler(answer)) { BaseAddress = new Uri("http://localhost") };
        var api = new OffersApi(http, NullLogger<OffersApi>.Instance, RecipeKit.Eating(http), RecipeKit.Status());
        return new OffersState(api, NullLogger<OffersState>.Instance);
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
