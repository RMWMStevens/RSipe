using System.Runtime.InteropServices.JavaScript;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using RSipe.Lib.Versioning;

namespace RSipe.Client.Services;

/// <summary>
/// Hands each unhandled .NET error, and each handled failure passed to <see cref="ReportHandled"/>, to js/app.js, which
/// reports it to the API. Blazor logs an unhandled error as <see cref="LogLevel.Critical"/>, and that log is what shows
/// the error bar ("Something went wrong").
/// </summary>
/// <remarks>
/// <see cref="AddClientErrorReporting"/> filters the logs to Critical, so logging calls below that
/// never reach this code: nothing of it runs at start unless an error happens.
/// </remarks>
public static partial class ClientErrorLogger
{
    /// <summary>Adds the logger. Call it once, in Program.cs.</summary>
    public static ILoggingBuilder AddClientErrorReporting(this ILoggingBuilder logging) =>
        logging
            .AddProvider(new Provider())
            .AddFilter<Provider>(category: null, LogLevel.Critical);

    /// <summary>
    /// Returns the app's build version. js/app.js calls it when it reports an error, through
    /// <c>DotNet.invokeMethodAsync</c>, so nothing has to set it at start.
    /// </summary>
    [JSInvokable]
    public static string ClientVersion() => AppVersion.Of(typeof(ClientErrorLogger).Assembly);

    /// <summary>
    /// Sends a report for a failure the app handles itself, such as a browser that refuses storage. Unlike a Critical log it does
    /// not show the error bar.
    /// </summary>
    public static void ReportHandled(string message, string? stack)
    {
        // Outside the browser, such as in a test, there is no script to report to.
        if (!OperatingSystem.IsBrowser())
            return;

        try
        {
            Report("dotnet", message, stack);
        }
        catch (System.Runtime.InteropServices.JavaScript.JSException)
        {
            // Reporting must never throw.
        }
    }

    [JSImport("globalThis.rsipe.errors.report")]
    private static partial void Report(string kind, string message, string? stack);

    private sealed class Provider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => Logger.Instance;

        public void Dispose()
        {
        }
    }

    private sealed class Logger : ILogger
    {
        public static readonly Logger Instance = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Critical;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            // The console logger has shown the error already; ReportHandled never throws on a JS failure.
            ReportHandled(formatter(state, exception), exception?.ToString());
        }
    }
}
