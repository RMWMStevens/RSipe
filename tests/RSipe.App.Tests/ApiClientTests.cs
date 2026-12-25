using System.Net;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Groups;

namespace RSipe.App.Tests;

/// <summary>What <see cref="ApiClient"/> hands to the browser's fetch, what it reads from the reply, and when it stops a call.</summary>
public sealed class ApiClientTests
{
    private sealed class Browser : IBrowserFetch
    {
        public List<(string Method, string Path, string? Json)> Sent { get; } = [];

        public string Reply { get; init; } = "200\n\n\n\n";

        // A call that gets no reply ends only when it is stopped, as fetch does.
        public bool Silent { get; init; }

        public CancellationToken Cancel { get; private set; }

        public async Task<string> SendAsync(string method, string path, string? json, CancellationToken cancel)
        {
            Sent.Add((method, path, json));
            Cancel = cancel;
            if (Silent)
            {
                await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancel);
            }

            return Reply;
        }
    }

    [Fact]
    public async Task EachCall_SendsItsMethodAndPath_AndABodyOnlyWhenGiven()
    {
        var browser = new Browser();
        var client = new ApiClient(browser);
        var save = new GroupRequest("Thuis");
        var type = RSipeJsonContext.Default.GroupRequest;

        await client.GetAsync("/a?b=1", TestContext.Current.CancellationToken);
        await client.DeleteAsync("/a");
        await client.PostAsync("/a");
        await client.PostAsync("/a", save, type);
        await client.PutAsync("/a");
        await client.PutAsync("/a", save, type);

        const string Json = """{"name":"Thuis"}""";
        Assert.Equal(
            [("GET", "/a?b=1", null), ("DELETE", "/a", null), ("POST", "/a", null), ("POST", "/a", Json), ("PUT", "/a", null), ("PUT", "/a", Json)],
            browser.Sent);
    }

    [Fact]
    public async Task TheReply_GivesStatusMediaTypeAndTheWholeBody()
    {
        var client = new ApiClient(new Browser { Reply = "409\napplication/json; charset=utf-8\n\n\n{\n\"name\":\"a\\nb\"\n}" });

        var answer = await client.GetAsync("/a", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, answer.Status);
        Assert.Equal("application/json", answer.MediaType);
        Assert.Null(answer.RetryAfter);
        Assert.Equal("", answer.Corrected);
        Assert.Equal("{\n\"name\":\"a\\nb\"\n}", answer.Body);
    }

    [Fact]
    public async Task TheReply_GivesTheCorrectedHeaderBeforeTheBody()
    {
        var client = new ApiClient(new Browser { Reply = "200\napplication/json\n\n%5B%5D\n[]" });

        var answer = await client.GetAsync("/a", TestContext.Current.CancellationToken);

        Assert.Equal("%5B%5D", answer.Corrected);
        Assert.Equal("[]", answer.Body);
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData("0", 0)]
    [InlineData("", null)]
    [InlineData("Wed, 21 Oct 2026 07:28:00 GMT", null)]
    [InlineData("-1", null)]
    [InlineData("soon", null)]
    public async Task RetryAfter_IsAWaitOnlyInSeconds(string header, int? seconds)
    {
        var client = new ApiClient(new Browser { Reply = $"429\n\n{header}\n\n" });

        var answer = await client.GetAsync("/a", TestContext.Current.CancellationToken);

        Assert.Equal(seconds is { } wait ? TimeSpan.FromSeconds(wait) : null, answer.RetryAfter);
    }

    // Apache cuts a request at 30 s.
    [Fact]
    public void ACall_GivesUpAfter30SecondsByDefault()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), new ApiClient(new Browser()).Timeout);
    }

    [Fact]
    public async Task ACallWithoutAnAnswer_IsStoppedAtTheTimeLimit()
    {
        var browser = new Browser { Silent = true };
        var client = new ApiClient(browser) { Timeout = TimeSpan.FromMilliseconds(50) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("/a", TestContext.Current.CancellationToken));

        Assert.True(browser.Cancel.IsCancellationRequested);
    }

    [Fact]
    public async Task ACancelledCall_IsStopped()
    {
        var browser = new Browser { Silent = true };
        using var cancel = new CancellationTokenSource();
        var call = new ApiClient(browser).GetAsync("/a", cancel.Token);

        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.True(browser.Cancel.IsCancellationRequested);
    }

    [Fact]
    public async Task ACallCancelledBeforeItStarts_SendsNothing()
    {
        var browser = new Browser();
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ApiClient(browser).GetAsync("/a", cancel.Token));

        Assert.Empty(browser.Sent);
    }

    [Fact]
    public async Task AnAnsweredCall_LeavesNoTimerAndNoLinkBehind()
    {
        var browser = new Browser();
        // Wide enough that a slow first run of the call stays under it.
        var client = new ApiClient(browser) { Timeout = TimeSpan.FromMilliseconds(500) };
        using var cancel = new CancellationTokenSource();

        await client.GetAsync("/a", cancel.Token);
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        await cancel.CancelAsync();

        Assert.False(browser.Cancel.IsCancellationRequested);
    }

    // The point of ApiClient: HttpClient is a large part of the first download.
    [Fact]
    public void TheClient_DoesNotReferenceSystemNetHttp()
    {
        var references = typeof(ApiClient).Assembly.GetReferencedAssemblies().Select(name => name.Name);

        Assert.DoesNotContain("System.Net.Http", references);
    }
}
