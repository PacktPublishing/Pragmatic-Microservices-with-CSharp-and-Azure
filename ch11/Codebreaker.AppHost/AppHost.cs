using Codebreaker.ServiceDefaults;
using Codebreaker.AppHost.Extensions;

using Microsoft.Extensions.Configuration;

using static Codebreaker.ServiceDefaults.ServiceNames;



var builder = DistributedApplication.CreateBuilder(args);

CodebreakerSettings settings = new();
builder.Configuration.GetSection("CodebreakerSettings").Bind(settings);

switch (settings.PublishEnvironment)
{
    case PublishEnvironment.ContainerApps:
        builder.AddAzureContainerAppEnvironment("codebreaker-cae");
        break;
}

var gameApis = builder.AddDotnetProject(GamesAPIs, "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj")
    .WithHttpHealthCheck("/health")
    .WithEnvironment(EnvVarNames.DataStore, settings.DataStore.ToString())
    .WithEnvironment(EnvVarNames.TelemetryMode, settings.Telemetry.ToString())
    .WithExternalHttpEndpoints();

var bot = builder.AddDotnetProject(Bot, "../Codebreaker.Bot/Codebreaker.Bot.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(gameApis)
    .WithEnvironment(EnvVarNames.TelemetryMode, settings.Telemetry.ToString())
    .WaitFor(gameApis);

switch (settings.Telemetry)
{
    case TelemetryType.None:
        // no action needed, just using Aspire dashboard
        break;
    case TelemetryType.GrafanaAndPrometheus:
        var prometheus = builder.AddContainer("prometheus", "prom/prometheus")
           .WithBindMount("../prometheus", "/etc/prometheus", isReadOnly: true)
           .WithArgs("--web.enable-otlp-receiver", "--config.file=/etc/prometheus/prometheus.yml")
           .WithHttpEndpoint(targetPort: 9090, name: "http");

        var grafana = builder.AddContainer("grafana", "grafana/grafana")
            .WithBindMount("../grafana/config", "/etc/grafana", isReadOnly: true)
            .WithBindMount("../grafana/dashboards", "/var/lib/grafana/dashboards", isReadOnly: true)
            .WithHttpEndpoint(targetPort: 3000, name: "http")
            .WithEnvironment("PROMETHEUS_ENDPOINT", prometheus.GetEndpoint("http"));

        var otelCollector = builder.AddOpenTelemetryCollector("otelcollector")
            .WithConfig("../otelcollector/config.yaml")
            .WithEndpoint(targetPort: 9464, name: "prometheus");

        gameApis
            .WithEnvironment(EnvVarNames.OtelCollectorMetricsEndpoint, otelCollector.GetEndpoint("http"))
            .WithEnvironment("GRAFANA_URL", grafana.GetEndpoint("http"))
            .WaitFor(grafana)
            .WaitFor(otelCollector);

        bot
            .WithEnvironment(EnvVarNames.OtelCollectorMetricsEndpoint, otelCollector.GetEndpoint("http"))
            .WithEnvironment("GRAFANA_URL", grafana.GetEndpoint("http"))
            .WaitFor(grafana)
            .WaitFor(otelCollector);
        break;
    case TelemetryType.AzureMonitor:
        // Log Analytics workspace is created automatically
        var appInsights = builder.AddAzureApplicationInsights("insights");
        gameApis.WithReference(appInsights)
            .WaitFor(appInsights);
        bot.WithReference(appInsights)
            .WaitFor(appInsights);
        break;
}

switch (settings.DataStore)
{
    case DataStoreType.InMemory:
        // no action needed, in-memory is the default
        break;
    case DataStoreType.SqlServer:
        builder.ConfigureSqlServer(gameApis);
        break;
    case DataStoreType.Cosmos:
        builder.ConfigureCosmos(gameApis, settings.UseEmulator);
        break;
    case DataStoreType.Postgres:
        builder.ConfigurePostgres(gameApis);
        break;
    default:
        throw new NotSupportedException($"DataStore {settings.DataStore} is not supported.");
}

builder.Build().Run();
