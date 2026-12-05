var builder = DistributedApplication.CreateBuilder(args);

var apiService = builder.AddDotnetProject("apiservice", "../AspireSample.ApiService/AspireSample.ApiService.csproj")
    .WithReplicas(3)
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("webfrontend", "../AspireSample.Web/AspireSample.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
