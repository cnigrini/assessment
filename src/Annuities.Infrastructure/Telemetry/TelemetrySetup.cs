using Annuities.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Annuities.Infrastructure.Telemetry;

public static class TelemetrySetup
{
    // Logs, traces and metrics through OpenTelemetry. The API and the Worker each add their own name,
    // so Grafana shows which process did what. The API adds its HTTP instrumentation on top.
    public static OpenTelemetryBuilder AddTelemetry(this IServiceCollection services, IConfiguration configuration, string serviceName)
    {
        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddSource(Tracing.SourceName)
                .AddNpgsql()
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(BusinessMetrics.MeterName, OutboxMetrics.MeterName)
                .AddRuntimeInstrumentation()
                .AddHttpClientInstrumentation())
            .WithLogging();

        // Telemetry is only sent where a collector is configured, such as Grafana in Docker Compose.
        // The tests and a plain `dotnet run` have none, so nothing is sent.
        if (!string.IsNullOrEmpty(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }

        return telemetry;
    }
}
