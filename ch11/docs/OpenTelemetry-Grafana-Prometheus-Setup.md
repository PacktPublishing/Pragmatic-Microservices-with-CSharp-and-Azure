# OpenTelemetry Collector, Grafana, and Prometheus Setup Guide

## Table of Contents
- [Overview](#overview)
- [Architecture](#architecture)
- [Components](#components)
- [Configuration](#configuration)
- [Telemetry Flow](#telemetry-flow)
- [Troubleshooting](#troubleshooting)
- [Verification Steps](#verification-steps)
- [Key Learnings](#key-learnings)

## Overview

This guide documents the complete setup of an observability stack using OpenTelemetry Collector, Prometheus, and Grafana integrated with .NET Aspire applications.

### Technology Stack
- **.NET Aspire** - Application orchestration and telemetry
- **OpenTelemetry Collector** - Telemetry data pipeline
- **Prometheus** - Metrics storage and querying
- **Grafana** - Visualization and dashboarding
- **Aspire Dashboard** - Development-time observability

## Architecture

```mermaid
graph TB
    subgraph "Host Machine"
        GameAPIs[GameAPIs<br/>.NET Project]
        Bot[Bot<br/>.NET Project]
        Dashboard[Aspire Dashboard]
    end
    
    subgraph "Docker Containers"
        Collector[OpenTelemetry Collector<br/>otelcollector]
        Prom[Prometheus<br/>prometheus:9090]
        Graf[Grafana<br/>grafana:3000]
    end
    
    GameAPIs -->|Logs, traces, metrics| Dashboard
    Bot -->|Logs, traces, metrics| Dashboard
    GameAPIs -->|OTLP HTTP metrics| Collector
    Bot -->|OTLP HTTP metrics| Collector

    Prom -->|Scrape<br/>otelcollector:9464| Collector
    Graf -->|Query| Prom
    
    style GameAPIs fill:#e1f5ff
    style Bot fill:#e1f5ff
    style Collector fill:#fff4e6
    style Prom fill:#e8f5e9
    style Graf fill:#f3e5f5
    style Dashboard fill:#fff9c4
```

## Components

### 1. OpenTelemetry Collector

**Purpose**: Receives application metrics and exposes them to Prometheus.

**Container Configuration**:
```csharp
var otelCollector = builder.AddOpenTelemetryCollector("otelcollector")
    .WithConfig("../otelcollector/config.yaml")
    .WithEndpoint(targetPort: 9464, name: "prometheus");
```

**Exposed Ports**:
- `4317` - OTLP gRPC receiver (automatic)
- `4318` - OTLP HTTP receiver (automatic)
- `9464` - Prometheus metrics exporter (custom)
- `13233` - Health check endpoint

**Configuration File** (`otelcollector/config.yaml`):
```yaml
receivers:
  otlp:
    protocols:
      grpc:
        endpoint: 0.0.0.0:4317
      http:
        endpoint: 0.0.0.0:4318

processors:
  batch:

exporters:
  prometheus:
    endpoint: 0.0.0.0:9464
    const_labels:
      environment: development

service:
  pipelines:
    metrics:
      receivers: [otlp]
      processors: [batch]
      exporters: [prometheus]
```

The integration configures the collector health check separately.

### 2. Prometheus

**Purpose**: Scrapes and stores metrics from the OpenTelemetry Collector.

**Container Configuration**:
```csharp
var prometheus = builder.AddContainer("prometheus", "prom/prometheus")
    .WithBindMount("../prometheus", "/etc/prometheus", isReadOnly: true)
    .WithArgs("--web.enable-otlp-receiver", "--config.file=/etc/prometheus/prometheus.yml")
    .WithHttpEndpoint(targetPort: 9090, name: "http");
```

**Configuration File** (`prometheus/prometheus.yml`):
```yaml
global:
  scrape_interval: 1s

scrape_configs:
  - job_name: otelcollector
    static_configs:
      - targets: ['otelcollector:9464']
```

**Key Settings**:
- **Scrape Interval**: 1 second (fast refresh for development)
- **Target**: `otelcollector:9464/metrics`
- **Web UI**: `http://localhost:9090`

### 3. Grafana

**Purpose**: Visualizes metrics from Prometheus with dashboards.

**Container Configuration**:
```csharp
var grafana = builder.AddContainer("grafana", "grafana/grafana")
    .WithBindMount("../grafana/config", "/etc/grafana", isReadOnly: true)
    .WithBindMount("../grafana/dashboards", "/var/lib/grafana/dashboards", isReadOnly: true)
    .WithHttpEndpoint(targetPort: 3000, name: "http")
    .WithEnvironment("PROMETHEUS_ENDPOINT", prometheus.GetEndpoint("http"));
```

**Configuration File** (`grafana/config/grafana.ini`):
```ini
[auth.anonymous]
enabled = true
org_name = Main Org.
org_role = Admin
hide_version = false

[dashboards]
default_home_dashboard_path = /var/lib/grafana/dashboards/aspnetcore.json
min_refresh_interval = 1s
```

**Datasource Configuration** (`grafana/config/provisioning/datasources/default.yaml`):
```yaml
apiVersion: 1

datasources:
  - name: Prometheus
    type: prometheus
    access: proxy
    url: $PROMETHEUS_ENDPOINT
    uid: PBFA97CFB590B2093
```

**Dashboard Provisioning** (`grafana/config/provisioning/dashboards/default.yaml`):
```yaml
apiVersion: 1

providers:
  - name: Default
    folder: .NET
    type: file
    options:
      path: /var/lib/grafana/dashboards
```

### 4. Service Configuration (GameAPIs & Bot)

**Purpose**: Send logs, traces, and metrics directly to the dashboard, and a second metrics stream to the collector.

**AppHost Configuration**:
```csharp
gameApis.WithEnvironment(EnvVarNames.OtelCollectorMetricsEndpoint, otelCollector.GetEndpoint("http"))
    .WaitFor(grafana)
    .WaitFor(otelCollector);
```

Aspire supplies the dashboard's standard OTLP environment variables. Service defaults register signal-specific OTLP exporters for the dashboard and, when `OTEL_COLLECTOR_METRICS_ENDPOINT` is present, a separate HTTP/protobuf metrics exporter for the collector.

## Telemetry Flow

```mermaid
sequenceDiagram
    participant App as .NET Application<br/>(GameAPIs/Bot)
    participant SDK as OpenTelemetry SDK
    participant Coll as OTel Collector
    participant Dash as Aspire Dashboard
    participant Prom as Prometheus
    participant Graf as Grafana

    App->>SDK: Generate telemetry<br/>(traces, metrics, logs)
    SDK->>Dash: Send logs, traces, and metrics
    SDK->>Coll: Send metrics over OTLP HTTP
    Coll->>Coll: Process and expose metrics
    Prom->>Coll: Scrape metrics<br/>otelcollector:9464
    
    Graf->>Prom: Query metrics
    Prom-->>Graf: Return data
    Graf->>Graf: Render dashboards
```

## Configuration

### Environment Variables

**Services (GameAPIs & Bot)**:
| Variable | Value | Purpose |
|----------|-------|---------|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Aspire dashboard endpoint | Dashboard telemetry destination |
| `OTEL_COLLECTOR_METRICS_ENDPOINT` | Collector's proxied HTTP endpoint | Additional Prometheus metrics destination |
| `OTEL_SERVICE_NAME` | `gameapis` / `bot` | Service identifier |

### Network Architecture

```mermaid
graph LR
    subgraph "Localhost (Host)"
        A[GameAPIs<br/>Process]
        B[Bot<br/>Process]
        C[Aspire Dashboard]
    end
    
    subgraph "Docker Network (aspire-container-network)"
        D[otelcollector<br/>172.x.x.x]
        E[prometheus<br/>172.x.x.x]
        F[grafana<br/>172.x.x.x]
    end
    
    A -->|"OTLP"| C
    B -->|"OTLP"| C
    A -->|"localhost:XXXXX<br/>(Aspire Proxy)"| D
    B -->|"localhost:XXXXX<br/>(Aspire Proxy)"| D
    D <-->|"otelcollector:9464"| E
    E <-->|"prometheus:9090"| F
    
    style A fill:#e1f5ff
    style B fill:#e1f5ff
    style C fill:#fff9c4
    style D fill:#fff4e6
    style E fill:#e8f5e9
    style F fill:#f3e5f5
```

**Key Points**:
1. Host processes reach the collector through an Aspire-provided localhost proxy.
2. Host processes export dashboard telemetry directly to the dashboard.
3. Containers reach one another using container names (Docker DNS).

## Troubleshooting

### Issue 1: No Metrics in Aspire Dashboard or Prometheus

**Symptoms**:
- Console logs visible but no traces/metrics
- Prometheus returns "Empty query result"
- OTel Collector logs show no incoming data

**Diagnosis**: Check the service's `OTEL_EXPORTER_OTLP_ENDPOINT` and `OTEL_COLLECTOR_METRICS_ENDPOINT` environment variables in the dashboard. The first must point to the dashboard; the second must point to the collector's proxied HTTP endpoint. Generate API traffic and check both the dashboard and Prometheus.

### Issue 2: Collector Cannot Reach the Dashboard

A dashboard bound to localhost cannot be reached through `host.docker.internal`. Services export directly to the dashboard instead; the collector only handles the separate Prometheus metrics stream.

### Issue 3: Grafana Authentication Errors

**Symptoms**:
```
Failed to find organization" name="Codebreaker Org."
[org.notFound] failed to get org by name
```

**Cause**: Organization doesn't exist.

**Solution**:
```ini
# grafana/config/grafana.ini
[auth.anonymous]
enabled = true
org_name = Main Org.  # Use default organization
org_role = Admin
```

### Issue 4: Prometheus Not Scraping Collector

**Symptoms**:
- Prometheus shows target as "DOWN"
- No metrics in Prometheus UI

**Diagnosis**:
1. Check Prometheus targets: `http://localhost:9090/targets`
2. Verify collector metrics endpoint: `http://localhost:XXXXX/metrics` (find port in Aspire Dashboard)

**Solutions**:

| Problem | Fix |
|---------|-----|
| Target shows DOWN | Check network connectivity between containers |
| Wrong target URL | Verify `prometheus.yml` has correct target |
| Port not exposed | Add `.WithEndpoint(targetPort: 9464, name: "prometheus")` |

**prometheus.yml**:
```yaml
scrape_configs:
  - job_name: otelcollector
    static_configs:
      - targets: ['otelcollector:9464']  # Container name, not localhost
```

### Issue 5: Missing Collector Metrics

Verify that `OTEL_COLLECTOR_METRICS_ENDPOINT` is present in the service environment and that the collector is healthy. The collector exporter uses HTTP/protobuf and `/v1/metrics`.

### Issue 6: Grafana Can't Connect to Prometheus

**Symptoms**:
- Grafana datasource shows "Error"
- No data in dashboards

**Solution**:
```csharp
// Ensure Prometheus endpoint is passed correctly
var grafana = builder.AddContainer("grafana", "grafana/grafana")
    .WithEnvironment("PROMETHEUS_ENDPOINT", prometheus.GetEndpoint("http"));
```

**Datasource config** (`grafana/config/provisioning/datasources/default.yaml`):
```yaml
apiVersion: 1

datasources:
  - name: Prometheus
    type: prometheus
    access: proxy
    url: $PROMETHEUS_ENDPOINT  # Uses environment variable
    uid: PBFA97CFB590B2093
```

### Issue 7: Grafana Dashboards Show No Data

**Symptoms**:
- Grafana "Explore" shows data when querying directly
- Pre-configured ASP.NET Core dashboards show "No Data"
- Dashboard variables ($job, $instance) are empty or showing "(All)"

**Cause**: Dashboard template variables can't find metrics or datasource UID mismatch.

**Diagnosis Steps**:

1. **Check if metrics exist in Prometheus**:
   ```promql
   http_server_active_requests
   ```
   If this returns no data, the dashboard variables can't populate.

2. **Check datasource UID in dashboard JSON**:
   The dashboard may reference a hardcoded UID that doesn't match your Prometheus datasource.

3. **Check dashboard variables**:
   - Open Grafana ? Dashboard Settings ? Variables
   - Check if `$job` and `$instance` have values

**Solutions**:

**Solution A: Fix Datasource Configuration** (RECOMMENDED)
```yaml
# grafana/config/provisioning/datasources/default.yaml
apiVersion: 1

datasources:
  - name: Prometheus
    type: prometheus
    access: proxy
    url: $PROMETHEUS_ENDPOINT
    isDefault: true  # Make it the default datasource
    editable: true
    jsonData:
      httpMethod: POST
      timeInterval: 1s
```

**Solution B: Update Dashboard Variables**

The dashboards use these queries for variables:
- `$job`: `label_values(http_server_active_requests, job)`
- `$instance`: `label_values(http_server_active_requests{job=~"$job"}, instance)`

If `http_server_active_requests` doesn't exist, change the metric to one that does:

1. Find available metrics in Prometheus:
   ```promql
   {__name__=~"http_server.*"}
   ```

2. Update dashboard variable queries to use an existing metric:
   - Instead of: `label_values(http_server_active_requests, job)`
   - Use: `label_values(http_server_request_duration_seconds_count, job)`

**Solution C: Manually Set Dashboard Datasource**

1. Open Grafana dashboard
2. Click **Dashboard Settings** (gear icon)
3. Go to **JSON Model**
4. Search for all instances of `"uid": "PBFA97CFB590B2093"`
5. Replace with `"uid": "${DS_PROMETHEUS}"` or remove the UID property
6. Save dashboard

**Solution D: Generate Traffic First**

Some metrics only appear after there's been activity:
- `http_server_request_duration_seconds` - Only after HTTP requests
- `http_server_active_requests` - Only while requests are in flight
- `kestrel_active_connections` - Only when connections exist

**Steps to Fix**:
1. Generate traffic to your services (make API calls)
2. Wait 10-15 seconds for metrics to be scraped
3. Refresh the Grafana dashboard

**Solution E: Check Dashboard Time Range**

- Dashboards default to "Last 5 minutes"
- If your application hasn't been running that long, no data shows
- Change time range to "Last 15 minutes" or "Last 1 hour"

**Quick Fix Workflow**:
1. ? Verify metrics exist in Prometheus Explore
2. ? Check datasource is set to default in `default.yaml`
3. ? Restart Grafana container to pick up datasource changes
4. ? Generate traffic to your services
5. ? Wait 10-15 seconds
6. ? Refresh Grafana dashboard
7. ? Check dashboard time range is appropriate

## Verification Steps

### 1. Check OTel Collector Logs

Inspect the collector's console logs in the Aspire dashboard for receiver or exporter errors. It receives metrics only; logs and traces go directly to the dashboard.

### 2. Verify Service Configuration

Check Aspire Dashboard ? Resource ? Environment Variables:

```
OTEL_EXPORTER_OTLP_ENDPOINT = <dashboard endpoint>
OTEL_COLLECTOR_METRICS_ENDPOINT = <collector HTTP endpoint>
OTEL_SERVICE_NAME = gameapis
```

### 3. Test Prometheus

**Navigate to**: `http://localhost:9090`

**Query**:
```promql
http_server_request_duration_seconds_count
```

**Expected**: Multiple time series with labels such as `exported_job`, `http_route`, and `http_response_status_code`.

### 4. Test Grafana

**Navigate to**: `http://localhost:3000`

**Steps**:
1. Go to **Explore**
2. Select **Prometheus** datasource
3. Enter query: `rate(http_server_request_duration_seconds_count[1m])`
4. Click **Run query**

**Expected**: Graph showing request rate over time

### 5. Verify Aspire Dashboard

**Navigate to**: `https://localhost:15101` (check AppHost logs for URL)

**Check**:
- **Structured Logging**: ? Logs visible
- **Traces**: ? HTTP request traces, distributed tracing
- **Metrics**: ? Charts showing runtime, HTTP, and custom metrics

## Key Learnings

### 1. Network Topology Understanding

```mermaid
graph TB
    subgraph "Network Contexts"
        direction TB
        A["Host Process<br/>(GameAPIs)"]
        B["Container<br/>(OTel Collector)"]
        C["Host Service<br/>(Aspire Dashboard)"]
        D["Container<br/>(Prometheus)"]
        
        A -->|"localhost:XXXXX<br/>(Aspire Proxy)"| B
        A -->|"OTLP"| C
        B <-->|"Container Name<br/>(Docker DNS)"| D
    end
    
    style A fill:#e1f5ff
    style B fill:#fff4e6
    style C fill:#fff9c4
    style D fill:#e8f5e9
```

**Key Rules**:
1. **Host to collector**: Use the Aspire localhost proxy.
2. **Host to dashboard**: Use Aspire's dashboard OTLP endpoint.
3. **Container to container**: Use the container name (e.g., `otelcollector`).
4. Do not use container DNS names from host processes.

### 2. OpenTelemetry Protocol Selection

**Default Behavior**:
- OpenTelemetry SDK defaults to **gRPC** protocol
- gRPC uses port **4317**
- HTTP uses port **4318**

The additional collector metrics exporter explicitly uses HTTP/protobuf. The dashboard exporter uses Aspire's injected configuration.

### 3. Aspire Automatic Endpoint Configuration

Aspire supplies `OTEL_EXPORTER_OTLP_ENDPOINT` for project resources. Leave it pointing to the dashboard and use `OTEL_COLLECTOR_METRICS_ENDPOINT` for the additional metrics exporter.

### 5. Container Endpoint Exposure

**CommunityToolkit.Aspire.Hosting.OpenTelemetryCollector** automatically creates:
- `grpc` endpoint (port 4317)
- `http` endpoint (port 4318)

**Custom endpoints** must be explicitly added:
```csharp
.WithEndpoint(targetPort: 9464, name: "prometheus")
```

### 6. Prometheus Scraping

**Scrape config** must use:
- **Container name** (not localhost): `otelcollector:9464`
- **Correct port**: Port where Prometheus exporter is exposed
- **Network accessibility**: Both must be on same Docker network

### 7. Grafana Anonymous Auth

**Default org** in Grafana is `Main Org.` (not configurable by name creation).

**Solution**: Use the default:
```ini
[auth.anonymous]
org_name = Main Org.
```

### 8. Telemetry Generation

**Important**: Telemetry is **only sent when there's activity**.

**No traffic** = No telemetry = Empty dashboards

**Solution**: Generate traffic by:
- Making HTTP requests to services
- Using Swagger UI
- Running integration tests

## Metrics Available

### ASP.NET Core Metrics

| Metric | Description |
|--------|-------------|
| `http_server_request_duration_seconds` | HTTP request duration histogram |
| `http_server_active_requests` | Current active HTTP requests |
| `kestrel_active_connections` | Active Kestrel connections |
| `kestrel_connection_duration_seconds` | Connection duration |

### .NET Runtime Metrics

| Metric | Description |
|--------|-------------|
| `process_runtime_dotnet_gc_collections_count` | GC collection count |
| `process_runtime_dotnet_gc_heap_size_bytes` | GC heap size |
| `process_runtime_dotnet_thread_pool_thread_count` | Thread pool threads |
| `process_runtime_dotnet_assemblies_count` | Loaded assemblies |

### HTTP Client Metrics

| Metric | Description |
|--------|-------------|
| `http_client_request_duration_seconds` | Outbound HTTP request duration |
| `http_client_active_requests` | Active outbound requests |

### System.Net Metrics

| Metric | Description |
|--------|-------------|
| `dns_lookup_duration_seconds` | DNS lookup duration |

## Example Queries

### Prometheus Queries

**Request Rate**:
```promql
rate(http_server_request_duration_seconds_count[1m])
```

**Average Response Time**:
```promql
rate(http_server_request_duration_seconds_sum[1m]) 
/ 
rate(http_server_request_duration_seconds_count[1m])
```

**Requests by Status Code**:
```promql
http_server_request_duration_seconds_count{http_response_status_code="200"}
```

**GC Collection Rate**:
```promql
rate(process_runtime_dotnet_gc_collections_count[1m])
```

**Active Connections**:
```promql
kestrel_active_connections
```

## References

- [OpenTelemetry Collector Documentation](https://opentelemetry.io/docs/collector/)
- [Prometheus Documentation](https://prometheus.io/docs/)
- [Grafana Documentation](https://grafana.com/docs/)
- [.NET Aspire Telemetry](https://learn.microsoft.com/en-us/dotnet/aspire/fundamentals/telemetry)
- [OpenTelemetry .NET](https://opentelemetry.io/docs/languages/net/)
- [CommunityToolkit.Aspire.Hosting.OpenTelemetryCollector](https://github.com/CommunityToolkit/Aspire)

## Summary

This setup provides a complete observability stack for .NET Aspire applications:

? **Metrics** collected from ASP.NET Core, runtime, and HTTP clients  
? **Traces** for distributed tracing across services  
? **Logs** with structured logging support  
? **Multiple destinations**: Aspire Dashboard (dev) + Prometheus/Grafana (production-like)  
? **Flexible architecture**: Easy to swap components or add new destinations  

Services send telemetry directly to the dashboard and export a separate metrics stream to the collector.
