using System.Reflection;

namespace RSipe.Lib.Versioning;

public static class AppVersion
{
    private const int ShortShaLength = 7;

    /// <summary>
    /// Returns the informational version of <paramref name="assembly"/>, with the commit sha
    /// shortened, for example <c>0.1.0+abc1234</c>.
    /// </summary>
    public static string Of(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? throw new InvalidOperationException($"{assembly.GetName().Name} has no AssemblyInformationalVersionAttribute.");
        return Shorten(informationalVersion);
    }

    /// <summary>
    /// Returns <c>0.1.0+abc1234</c> for <c>0.1.0+{40-character sha}</c>. A version without a sha,
    /// or with one of 7 characters or fewer, comes back unchanged.
    /// </summary>
    public static string Shorten(string informationalVersion)
    {
        ArgumentNullException.ThrowIfNull(informationalVersion);

        var plus = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        if (plus < 0 || informationalVersion.Length - plus - 1 <= ShortShaLength)
            return informationalVersion;

        return informationalVersion[..(plus + 1 + ShortShaLength)];
    }
}
