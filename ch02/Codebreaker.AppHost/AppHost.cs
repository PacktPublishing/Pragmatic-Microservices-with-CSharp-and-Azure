var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("gameapis", "../Codebreaker.GameAPIs/Codebreaker.GameAPIs.csproj");

builder.Build().Run();
