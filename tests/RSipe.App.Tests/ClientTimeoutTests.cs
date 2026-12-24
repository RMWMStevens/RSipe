using RSipe.App.Tests.Support;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>A call that hangs gives up after 30 s: Apache cuts a request at 30 s.</summary>
public sealed class ClientTimeoutTests
{
    [Fact]
    public void ApiClient_GivesUpAfter30Seconds()
    {
        var client = FakeFetch.Client(new HttpClientHandler());

        Assert.Equal(TimeSpan.FromSeconds(30), client.Timeout);
    }
}
