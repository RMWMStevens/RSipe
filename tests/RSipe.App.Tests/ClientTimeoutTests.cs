using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// A call that hangs gives up after the client's own limit, not after the HttpClient's 100 seconds
/// (src/RSipe.Client/Program.cs): Apache cuts a request at 30 s, so the limit is 30 s. The client has no
/// component tests, so the program is read as text.
/// </summary>
public sealed class ClientTimeoutTests
{
    private static string Program => File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Program.cs"));

    [Fact]
    public void HttpClient_HasItsOwnTimeoutUnderTheDefault()
    {
        var program = Program;

        Assert.Contains("Timeout = TimeSpan.FromSeconds(30)", program, StringComparison.Ordinal);
    }
}
