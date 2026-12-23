using Microsoft.AspNetCore.Components;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app at <c>http://localhost/app/</c>, opened on <paramref name="address"/>. Each navigation lands in
/// <paramref name="moves"/> as "push …" or "replace …"; nothing moves.
/// </summary>
public sealed class FakeNavigation : NavigationManager
{
    private readonly List<string> _moves;

    public FakeNavigation(List<string> moves, string address)
    {
        _moves = moves;
        Initialize("http://localhost/app/", $"http://localhost/app/{address}");
    }

    protected override void NavigateToCore(string uri, NavigationOptions options) =>
        _moves.Add($"{(options.ReplaceHistoryEntry ? "replace" : "push")} {uri}");
}
