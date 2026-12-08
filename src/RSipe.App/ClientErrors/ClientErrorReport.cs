using System.Text.Json;
using System.Text.Json.Serialization;

namespace RSipe.App.ClientErrors;

/// <summary>
/// One error report from the app in the browser, as <c>js/app.js</c> posts it.
/// </summary>
/// <param name="Kind">What failed: one of <see cref="Kinds"/>.</param>
/// <param name="Message">The error message. Required.</param>
/// <param name="Stack">The stack trace, or the .NET exception with its stack.</param>
/// <param name="Version">The app's build version, when .NET was running to tell it.</param>
/// <param name="Path">The page's path, without query string.</param>
public sealed record ClientErrorReport(string? Kind, string? Message, string? Stack, string? Version, string? Path)
{
    /// <summary>
    /// <c>dotnet</c>: an unhandled .NET error, which shows the error bar. <c>start</c>: Blazor
    /// failed to start. <c>error</c>: an uncaught JavaScript error. <c>rejection</c>: a promise
    /// that was rejected and never handled.
    /// </summary>
    public static readonly IReadOnlySet<string> Kinds = new HashSet<string>(StringComparer.Ordinal)
    {
        "dotnet", "start", "error", "rejection",
    };

    public bool IsValid => Kind is not null && Kinds.Contains(Kind) && !string.IsNullOrWhiteSpace(Message);
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ClientErrorReport))]
internal sealed partial class ClientErrorJsonContext : JsonSerializerContext;
