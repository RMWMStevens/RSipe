using RSipe.DAL.Entities;
using RSipe.Lib.Text;

namespace RSipe.App.Sharing;

/// <summary>The secret code in a share link: a <see cref="RandomName"/>, <see cref="ShareLink.CodeLength"/> characters.</summary>
public static class ShareCode
{
    public static string New() => RandomName.New();

    /// <summary>Returns <see langword="true"/> for text that has the shape of a code, so a lookup is worth making.</summary>
    public static bool HasShape(string? code) => RandomName.HasShape(code);
}
