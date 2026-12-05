using Codebreaker.ServiceDefaults;
using static Codebreaker.ServiceDefaults.ServiceNames;

using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// open appsettings.json and appsettings.Development.json to set the DataStore value

CodebreakerSettings settings = new();
builder.Configuration.GetSection("CodebreakerSettings").Bind(settings);

// this is new in this chapter, using Azure App Configuration and Azure Key Vault
var appConfig = builder.AddAzureAppConfiguration("codebreakerconfig")
    .WithParameter("sku", "Standard");

var keyVault = builder.AddAzureKeyVault("codebreakervault");

var initAppConfig = builder.AddDotnetProject("initappconfig", "../Codebreaker.InitalizeAppConfig/Codebreaker.InitalizeAppConfig.csproj")
    .WithReference(appConfig)
    .WaitFor(appConfig);

builder.AddDotnetProject("configurationprototype", "../ConfigurationPrototype/ConfigurationPrototype.csproj")
    .WithReference(appConfig)
    .WithReference(keyVault)
    .WaitForCompletion(initAppConfig);

var gameApis = builder.AddDotnetProject(GamesAPIs, "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj")
    .WithHttpHealthCheck("/health")
    .WithEnvironment(EnvVarNames.DataStore, settings.DataStore.ToString())
    .WithExternalHttpEndpoints()
    .WithReference(appConfig)
    .WaitForCompletion(initAppConfig);

builder.AddDotnetProject(Bot, "../CodeBreaker.Bot/CodeBreaker.Bot.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(gameApis)
    .WithReference(appConfig)
    .WaitFor(gameApis)
    .WaitFor(appConfig)
    .WaitForCompletion(initAppConfig);

var ConfigureSqlServer = () => {
    var sqlDB = builder.AddSqlServer(SqlResourceName)
    .WithDataVolume(SqlDataVolume)
    .AddDatabase(SqlDatabaseResourceName, SqlDatabaseName);

    gameApis
        .WithReference(sqlDB)
        .WaitFor(sqlDB);
};

var ConfigureCosmos = () =>
{
    IResourceBuilder<AzureCosmosDBResource>? cosmos = null;

    if (settings.UseEmulator == EmulatorOption.PreferLocal)
    {
        // this requires to start the Azure Cosmos DB emulator running on your system
        // running the emulator, create a database named `codebreaker`, a container named `GamesV3` with a partition key `/PartitionKey`!
        // with the other options, this is created automatically with the app-model.

        var cosmosdb = builder.AddConnectionString(CosmosResourceName);

        gameApis
            .WithReference(cosmosdb)
            .WaitFor(cosmosdb);
    }
    else if (settings.UseEmulator == EmulatorOption.PreferDocker)
    {
#pragma warning disable ASPIRECOSMOSDB001 // Using the preview Cosmos DB Emulator in a container
        // Cosmos emulator running in a Docker container
        // https://learn.microsoft.com/en-us/azure/cosmos-db/emulator-linux
        cosmos = builder.AddAzureCosmosDB(CosmosResourceName)
            .RunAsPreviewEmulator(p =>
                p.WithDataExplorer()
                .WithDataVolume(CosmosDataVolume)
                .WithLifetime(ContainerLifetime.Session));
#pragma warning restore ASPIRECOSMOSDB001 
    }
    else
    {
        // Azure Cosmos DB
        cosmos = builder.AddAzureCosmosDB(CosmosResourceName);
    }

    if (settings.UseEmulator is not EmulatorOption.PreferLocal)
    {
        if (cosmos is null)
        {
            throw new InvalidOperationException("cosmos is null");
        }

        var cosmosDB = cosmos
            .AddCosmosDatabase(CosmosDatabaseName)
            .AddContainer(CosmosContainerName, CosmosPartitionKey);

        gameApis
            .WithReference(cosmosDB)
            .WaitFor(cosmosDB);
    }
};

var ConfigurePostgres = () =>
{
    var postgres = builder.AddPostgres(PostgresResourceName)
    .WithDataVolume(PostgresDataVolume)
    .WithPgAdmin(r =>
    {
        r.WithImageTag("latest");
        r.WithImagePullPolicy(ImagePullPolicy.Always);
        r.WithUrlForEndpoint("http", u => u.DisplayText = "PG Admin");
    })
    .AddDatabase(PostgresDatabaseName);

    gameApis
        .WithReference(postgres)
        .WaitFor(postgres);
};

switch (settings.DataStore)
{
    case DataStoreType.InMemory:
        // no action needed, in-memory is the default
        break;
    case DataStoreType.SqlServer:
        ConfigureSqlServer();
        break;
    case DataStoreType.Cosmos:
        ConfigureCosmos();
        break;
    case DataStoreType.Postgres:
        ConfigurePostgres();
        break;
    default:
        throw new NotSupportedException($"DataStore {settings.DataStore} is not supported.");
}

builder.Build().Run();
