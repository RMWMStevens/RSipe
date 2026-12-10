using System.Globalization;

namespace RSipe.Client.Services;

/// <summary>A step as the editor holds it. <see cref="Key"/> stays the same while the step moves.</summary>
public sealed class StepDraft
{
    private static int _nextKey;

    public int Key { get; } = Interlocked.Increment(ref _nextKey);

    public string Text { get; set; } = "";

    public string MinutesText { get; set; } = "";

    public bool IsPrep { get; set; }

    /// <summary>The minutes as a number, or <see langword="null"/> when empty or not a number.</summary>
    public int? Minutes => int.TryParse(MinutesText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) ? minutes : null;

    /// <summary>Puts an ingredient's name at the end of the text, after a space unless the text is empty or ends in a space or "(".</summary>
    public void AppendName(string name) =>
        Text = Text.Length == 0 || char.IsWhiteSpace(Text[^1]) || Text[^1] == '(' ? Text + name : $"{Text} {name}";
}
