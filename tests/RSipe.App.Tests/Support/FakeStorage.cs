using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>The browser's <c>localStorage</c> in memory. <see cref="OnGet"/> sees each read, to count them.</summary>
internal sealed class FakeStorage : BrowserStorage
{
    private readonly Dictionary<string, string> _items = [];

    public Action<string>? OnGet { get; init; }

    /// <summary>Called with each write, before it happens.</summary>
    public Action<string, string>? OnSet { get; set; }

    public override string? Get(string key)
    {
        OnGet?.Invoke(key);
        return _items.GetValueOrDefault(key);
    }

    /// <summary>The characters it holds: a write that would pass it is refused, as a full storage does.</summary>
    public int? Capacity { get; set; }

    public int Size => _items.Sum(item => item.Value.Length);

    /// <summary>A key whose writes are refused.</summary>
    public string? Refused { get; set; }

    public override void Set(string key, string value)
    {
        OnSet?.Invoke(key, value);
        if (key == Refused)
            return;

        if (Capacity is { } capacity && Size - _items.GetValueOrDefault(key, "").Length + value.Length > capacity)
            return;

        _items[key] = value;
    }
}
