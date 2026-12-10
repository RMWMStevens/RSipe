using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>The browser's <c>localStorage</c> in memory. <see cref="OnGet"/> sees each read, to count them.</summary>
internal sealed class FakeStorage : BrowserStorage
{
    private readonly Dictionary<string, string> _items = [];

    public Action<string>? OnGet { get; init; }

    public override string? Get(string key)
    {
        OnGet?.Invoke(key);
        return _items.GetValueOrDefault(key);
    }

    public override void Set(string key, string value) => _items[key] = value;
}
