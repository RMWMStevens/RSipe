namespace RSipe.Client.Services;

/// <summary>
/// One short message: <paramref name="Text"/>, and a button when <paramref name="Button"/> says its word. A text that holds a name
/// in another language has <see cref="Components.NameInSentence.Mark"/> in the name's place.
/// </summary>
public sealed record ShortMessage(string Text)
{
    public string? Name { get; init; }

    /// <summary>The <c>lang</c> of <see cref="Name"/>; null when it is the app's language.</summary>
    public string? Lang { get; init; }

    public string? Button { get; init; }

    public Action? Pressed { get; init; }

    /// <summary>The selectors that get the focus when the button goes (<c>data-focus-next</c>, js/app.js).</summary>
    public string FocusNext { get; init; } = "main h1";
}

/// <summary>
/// The short message at the bottom of the window (Layout/ShortMessageBar.razor). One at a time: a new one takes the old one's
/// place. It goes by itself, after <see cref="WithButton"/> or <see cref="Plain"/>, and stays while it has the focus or the
/// pointer. It stays across pages. Docs: docs/features/short-messages.md.
/// </summary>
public sealed class ShortMessages(TimeProvider? time = null)
{
    public static readonly TimeSpan WithButton = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan Plain = TimeSpan.FromSeconds(4);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private CancellationTokenSource? _wait;
    private bool _focused;
    private bool _pointed;
    private bool _due;

    public ShortMessage? Current { get; private set; }

    /// <summary>A new number for each message, so the same text twice is a new element, which a screen reader says again.</summary>
    public int Number { get; private set; }

    public event Action? Changed;

    public void Show(ShortMessage message)
    {
        Reset();
        Current = message;
        Number++;
        _wait = new CancellationTokenSource();
        _ = ExpireAsync(message.Button is null ? Plain : WithButton, _wait.Token);
        Changed?.Invoke();
    }

    public void Show(string text) => Show(new ShortMessage(text));

    public void Clear()
    {
        if (Current is null)
            return;

        Reset();
        Current = null;
        Changed?.Invoke();
    }

    /// <summary>Runs the button's action; the message goes first, so the action can show the next one.</summary>
    public void Press()
    {
        var pressed = Current?.Pressed;
        Clear();
        pressed?.Invoke();
    }

    public void Focus(bool on)
    {
        _focused = on;
        CloseWhenDue();
    }

    public void Point(bool on)
    {
        _pointed = on;
        CloseWhenDue();
    }

    private void Reset()
    {
        _wait?.Cancel();
        _wait?.Dispose();
        _wait = null;
        _focused = _pointed = _due = false;
    }

    private async Task ExpireAsync(TimeSpan after, CancellationToken token)
    {
        try
        {
            await Task.Delay(after, _time, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // A newer message may have come between the end of the wait and this line.
        if (token.IsCancellationRequested)
            return;

        _due = true;
        CloseWhenDue();
    }

    private void CloseWhenDue()
    {
        if (_due && !_focused && !_pointed)
        {
            Clear();
        }
    }
}
