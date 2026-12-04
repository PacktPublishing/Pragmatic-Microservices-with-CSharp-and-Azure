using System.Reflection;

var builder = WebApplication.CreateBuilder(args);
var isGeneratingOpenApi = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

if (isGeneratingOpenApi)
{
    builder.Configuration["DataStore"] = "InMemory";
}

builder.AddServiceDefaults();

// Swagger/EndpointDocumentation
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
if (!isGeneratingOpenApi)
{
    // Keep Swashbuckle's document provider unloaded during build-time OpenAPI generation.
    AddSwagger(builder.Services);
}

// Application Services

builder.AddApplicationServices();

var app = builder.Build();

app.MapDefaultEndpoints();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v3/swagger.json", "v3");
});

if (!isGeneratingOpenApi)
{
    await app.CreateOrUpdateDatabaseAsync();
}

app.MapGameEndpoints();

app.Run();

static void AddSwagger(IServiceCollection services)
{
    services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v3", new OpenApiInfo
        {
            Version = "v3",
            Title = "Codebreaker Games API",
            Description = "An ASP.NET Core minimal API to play Codebreaker games",
            TermsOfService = new Uri("https://www.cninnovation.com/terms"),
            Contact = new OpenApiContact
            {
                Name = "Christian Nagel",
                Url = new Uri("https://csharp.christiannagel.com")
            },
            License = new OpenApiLicense
            {
                Name = "License API Usage",
                Url = new Uri("https://www.cninnovation.com/apiusage")
            }
        });
    });
}
