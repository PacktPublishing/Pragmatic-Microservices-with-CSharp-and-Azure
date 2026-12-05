var builder = DistributedApplication.CreateBuilder(args);

string dataStore = builder.Configuration["DataStore"] ?? "InMemory";

string startupMode = Environment.GetEnvironmentVariable("STARTUP_MODE") ?? "Azure";
bool useAzureADB2C = startupMode == "Azure";

var cosmos = builder.AddAzureCosmosDB("codebreakercosmos")
    .AddCosmosDatabase("codebreaker");

var gameAPIs = builder.AddDotnetProject("gameapis", "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj")
  .WithReference(cosmos)
  .WithEnvironment("DataStore", dataStore);

var bot = builder.AddDotnetProject("bot", "../CodeBreaker.Bot/CodeBreaker.Bot.csproj")
  .WithReference(gameAPIs);

if (startupMode == "OnPremises")
{
    var usersDbName = "usersdb";
    var mySqlPassword = builder.AddParameter("mysql-password", secret: true);

    var usersDb = builder.AddMySql("mysql", password: mySqlPassword)
        .WithEnvironment("MYSQL_DATABASE", usersDbName)
        .WithDataVolume()
        .WithPhpMyAdmin()
        .AddDatabase(usersDbName);

    var gateway = builder.AddDotnetProject("gateway-identities", "../Codebreaker.ApiGateway.Identities/Codebreaker.ApiGateway.Identities/Codebreaker.ApiGateway.Identities.csproj")
        .WithReference(gameAPIs)
        .WithReference(bot)
        .WithReference(usersDb)
        .WithExternalHttpEndpoints();

    var identityEndpoint = gateway.GetEndpoint("Https");

    var webApp = builder.AddDotnetProject("webapp", "../WebAppAuth/WebAppAuth.csproj")
        .WithReference(gateway)
        .WithEnvironment("USEAADB2C", useAzureADB2C.ToString())
        .WithEnvironment("Identity__Url", identityEndpoint);

    // Wire up the callback urls (self referencing)
    webApp.WithEnvironment("CallBackUrl", webApp.GetEndpoint("Https"));
}
else
{
    var gateway = builder.AddDotnetProject("gateway", "../Codebreaker.ApiGateway/Codebreaker.ApiGateway.csproj")
        .WithReference(gameAPIs)
        .WithReference(bot)
        .WithExternalHttpEndpoints();

    var webApp = builder.AddDotnetProject("webapp", "../WebAppAuth/WebAppAuth.csproj")
        .WithReference(gateway)
        .WithEnvironment("USEAADB2C", useAzureADB2C.ToString());
}

builder.Build().Run();
