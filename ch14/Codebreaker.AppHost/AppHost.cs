

var builder = DistributedApplication.CreateBuilder(args);


string dataStore = builder.Configuration["DataStore"] ?? "InMemory";

builder.AddAzureProvisioning();

var logs = builder.AddAzureLogAnalyticsWorkspace("logs");
var insights = builder.AddAzureApplicationInsights("insights", logs);
var signalR = builder.AddAzureSignalR("signalr");

var redis = builder.AddRedis("redis")
    .WithRedisCommander()
    .PublishAsContainer();

var cosmos = builder.AddAzureCosmosDB("codebreakercosmos")
    .AddCosmosDatabase("codebreaker");

var live = builder.AddDotnetProject("live", "../Codebreaker.Live/Codebreaker.Live.csproj", options =>
{
    options.LaunchProfileName = "https";
})
    .WithExternalHttpEndpoints()
    .WithReference(insights)
    .WithReference(signalR);

var gameAPIs = builder.AddDotnetProject("gameapis", "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj", options =>
{
    options.LaunchProfileName = "https";
})
    .WithExternalHttpEndpoints()
    .WithReference(cosmos)
    .WithReference(redis)
    .WithReference(insights)
    .WithReference(live)
    .WithEnvironment("DataStore", dataStore);

builder.AddDotnetProject("bot", "../CodeBreaker.Bot/CodeBreaker.Bot.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(insights)
    .WithReference(gameAPIs);

builder.Build().Run();
