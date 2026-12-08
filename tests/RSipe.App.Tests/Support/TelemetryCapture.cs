using System.Collections;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using RSipe.App.Telemetry;

namespace RSipe.App.Tests.Support;

/// <summary>
/// Turns the app's export on and keeps a copy of every span, log and metric it exports, through
/// OpenTelemetry's in-memory exporter. Use it with <c>factory.WithWebHostBuilder(capture.Configure)</c>.
/// </summary>
/// <remarks>
/// The OTLP export goes to a port where nothing listens, so it fails at once and sends nothing.
/// Spans come from every app in the test process, because .NET's activity sources are shared, so a
/// test picks its own spans by something unique to it.
/// </remarks>
public sealed class TelemetryCapture
{
    public const string UnusedEndpoint = "http://127.0.0.1:9/api/default";

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    public LockedList<Activity> Spans { get; } = new();

    public LockedList<LogRecord> Logs { get; } = new();

    public LockedList<MetricSnapshot> Metrics { get; } = new();

    public void Configure(IWebHostBuilder builder)
    {
        builder.UseSetting(TelemetryExtensions.EndpointSetting, UnusedEndpoint);
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(Spans));
            services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddInMemoryExporter(Logs));
            services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(Metrics));
        });
    }

    /// <summary>
    /// Returns the first span that matches, once it has ended: the server ends a request's span
    /// just after the client has the response.
    /// </summary>
    public Task<Activity> WaitForSpanAsync(Func<Activity, bool> match, CancellationToken cancellationToken) =>
        WaitForAsync(Spans, match, cancellationToken);

    public Task<LogRecord> WaitForLogAsync(Func<LogRecord, bool> match, CancellationToken cancellationToken) =>
        WaitForAsync(Logs, match, cancellationToken);

    private static async Task<T> WaitForAsync<T>(LockedList<T> items, Func<T, bool> match, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var found = items.Snapshot().FirstOrDefault(match);
            if (found is not null)
                return found;

            if (stopwatch.Elapsed > WaitLimit)
                throw new TimeoutException($"Nothing matched within {WaitLimit.TotalSeconds} s. Collected: {items.Snapshot().Length} items.");

            await Task.Delay(20, cancellationToken);
        }
    }
}

/// <summary>
/// A list the exporter can add to while a test reads it.
/// </summary>
public sealed class LockedList<T> : ICollection<T>
{
    private readonly List<T> _items = [];
    private readonly Lock _lock = new();

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _items.Count;
            }
        }
    }

    public bool IsReadOnly => false;

    public T[] Snapshot()
    {
        lock (_lock)
        {
            return [.. _items];
        }
    }

    public void Add(T item)
    {
        lock (_lock)
        {
            _items.Add(item);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _items.Clear();
        }
    }

    public bool Contains(T item) => Snapshot().Contains(item);

    public void CopyTo(T[] array, int arrayIndex) => Snapshot().CopyTo(array, arrayIndex);

    public bool Remove(T item)
    {
        lock (_lock)
        {
            return _items.Remove(item);
        }
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Snapshot()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
