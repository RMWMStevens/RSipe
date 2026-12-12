using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using RSipe.App.Health;
using RSipe.App.Import;
using RSipe.Lib.Accounts;
using RSipe.Lib.Sharing;

namespace RSipe.App.Telemetry;

public static class TelemetryExtensions
{
    /// <summary>
    /// The setting that turns the export on: the base URL of OpenObserve's OTLP API, for example
    /// <c>http://127.0.0.1:5090/api/default</c>. The exporter adds <c>/v1/traces</c>, <c>/v1/logs</c>
    /// and <c>/v1/metrics</c>. Same name as OpenTelemetry's standard environment variable.
    /// </summary>
    public const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The <c>service.name</c> on every span, log and metric.</summary>
    public const string ServiceName = "rsipe";

    /// <summary>
    /// Logs the app version at start, and sends traces, logs and metrics over OTLP when
    /// <see cref="EndpointSetting"/> is set. Without it, the app exports nothing.
    /// </summary>
    /// <remarks>
    /// The exporter reads the rest of its settings from the standard <c>OTEL_</c> variables, such as
    /// the token in <c>OTEL_EXPORTER_OTLP_HEADERS</c>. Console logging to the journal stays as it is.
    /// </remarks>
    public static WebApplicationBuilder AddRSipeTelemetry(this WebApplicationBuilder builder)
    {
        builder.Services.AddHostedService<StartLog>();

        var endpoint = builder.Configuration[EndpointSetting];
        if (string.IsNullOrWhiteSpace(endpoint))
            return builder;

        // "localhost:5090/api/default" parses as a URL with the scheme "localhost", so the scheme is checked too.
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var baseUrl)
            || (baseUrl.Scheme != Uri.UriSchemeHttp && baseUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"The setting '{EndpointSetting}' is not an http or https URL: '{endpoint}'. " +
                "Set it to OpenObserve's OTLP base URL, for example http://127.0.0.1:5090/api/default, or remove it.");
        }

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName, serviceVersion: HealthEndpoints.Version))
            .WithTracing(tracing => tracing
                // Request spans: method, route, status code and duration. Query string values show
                // as "Redacted"; headers, bodies and the client address stay out. The path of a
                // share link holds its secret code, and the path of a sign-in mail check holds a
                // request id, so their spans show the route instead.
                .AddAspNetCoreInstrumentation(options => options.EnrichWithHttpRequest = (activity, request) =>
                {
                    if (request.Path.StartsWithSegments(SharePaths.Public, StringComparison.OrdinalIgnoreCase))
                    {
                        activity.SetTag("url.path", SharePaths.PublicRoute);
                    }
                    else if (request.Path.StartsWithSegments(AccountPaths.Code, StringComparison.OrdinalIgnoreCase, out var rest) && rest.HasValue)
                    {
                        // Only the status call, not the POST to the code route itself.
                        activity.SetTag("url.path", AccountPaths.CodeStatusRoute);
                    }
                })
                // A span per SQL command, with the SQL text but not the parameter values: only the
                // experimental variable OTEL_DOTNET_EXPERIMENTAL_EFCORE_ENABLE_TRACE_DB_QUERY_PARAMETERS
                // adds them, and the server never sets it. A test checks this.
                .AddEntityFrameworkCoreInstrumentation()
                // One span per link import, with the scheme and the host of the page, never its path.
                .AddSource(LinkImporter.SourceName))
            .WithMetrics(metrics => metrics
                // Request rate, errors and duration.
                .AddAspNetCoreInstrumentation()
                // Memory, CPU, garbage collection and thread pool, built into .NET.
                .AddMeter("System.Runtime"))
            // Every log at the levels in appsettings.json. Each placeholder value of a message is
            // sent as an attribute, so docs/features/logging.md lists what a log may never hold.
            .WithLogging(configureBuilder: null, options => options.IncludeFormattedMessage = true)
            .UseOtlpExporter(OtlpExportProtocol.HttpProtobuf, baseUrl);

        return builder;
    }
}
