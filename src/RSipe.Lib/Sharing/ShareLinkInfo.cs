namespace RSipe.Lib.Sharing;

/// <summary>A recipe's share link as the share panel shows it: the full address, and the author's name switch.</summary>
public sealed record ShareLinkInfo(string Url, bool ShowAuthor);
