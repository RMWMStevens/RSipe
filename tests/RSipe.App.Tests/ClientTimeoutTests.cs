using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// A call that hangs gives up after 30 s (src/RSipe.Client/Program.cs), not after the .NET default of 100 s:
/// Apache cuts a request at 30 s. The client has no component tests, so the program is read as text.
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
