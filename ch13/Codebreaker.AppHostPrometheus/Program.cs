var builder = DistributedApplication.CreateBuilder(args);

string dataStore = builder.Configuration["DataStore"] ?? "InMemory";

var sqlPassword = builder.AddParameter("SqlPassword", secret: true);

var sqlServer = builder.AddSqlServer("sql", sqlPassword)
    .WithVolume("volume.codebreaker.sql", "/var/opt/mssql")
    .AddDatabase("CodebreakerSql");

var prometheus = builder.AddContainer("prometheus", "prom/prometheus")
       .WithBindMount("../prometheus", "/etc/prometheus")
       .WithHttpEndpoint(targetPort: 9090, port: 9090);

var grafana = builder.AddContainer("grafana", "grafana/grafana")
                     .WithBindMount("../grafana/config", "/etc/grafana")
                     .WithBindMount("../grafana/dashboards", "/var/lib/grafana/dashboards")
                     .WithHttpEndpoint(targetPort: 3000, port: 3000, name: "grafana-http");

var redis = builder.AddRedis("redis");

var live = builder.AddDotnetProject("live", "../Codebreaker.Live/Codebreaker.Live.csproj");


var gameAPIs = builder.AddDotnetProject("gameapis", "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj")
    .WithReference(live)
    .WithReference(sqlServer)
    .WithReference(redis)
    .WithEnvironment("DataStore", dataStore)
    .WithEnvironment("GRAFANA_URL", grafana.GetEndpoint("grafana-http"))
    .WithReplicas(1);

builder.AddDotnetProject("sqlmigration", "../Codebreaker.SqlServerMigration/Codebreaker.SqlServerMigration.csproj")
    .WithReference(sqlServer);

builder.AddDotnetProject("blazor", "../CodeBreaker.Blazor.Host/CodeBreaker.Blazor.Host.csproj")
    .WithReference(gameAPIs);

builder.AddDotnetProject("bot", "../CodeBreaker.Bot/CodeBreaker.Bot.csproj")
    .WithReference(gameAPIs);

builder.Build().Run();
