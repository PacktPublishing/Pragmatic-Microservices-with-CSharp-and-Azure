# Aspire 17 and .NET 11 Update Notes

This document describes the repository updates that align the remaining chapter samples with Aspire 17.0.1 and .NET 11.

## Scope

The existing Aspire 17 migrations in chapters 2, 3, 4, 5, and 11 were retained. Chapters 1, 6, 7, 8, 9, 10, 12, 13, 14, 15, and 16 were migrated in this update. An Aspire 17/.NET 11 note was added to every chapter README.

## Framework and package updates

- Remaining application, library, test, and AppHost projects target `net11.0`.
- The published chapter 10 analyzer retains its existing target matrix and adds `net11.0`; the backup chapter 9 client project remains unchanged.
- Available Aspire packages were aligned to `17.0.1`.
- `Aspire.Hosting.Keycloak` retains its preview version because no stable Aspire 17 package is available.
- `Aspire.MongoDB.Driver.v3` remains at `9.5.2`.
- Microsoft ASP.NET Core, Blazor, identity, SignalR, and EF Core SQLite packages used by the upgraded projects were aligned to 11.0.0.
- Approved projects now use the root central package versions instead of stale inline package versions.

## AppHost migration

- C# AppHosts use `Microsoft.NET.Sdk`, `Aspire.Hosting.AppHost`, and the CLI bundle instead of `Aspire.AppHost.Sdk`.
- `Aspire.Hosting.Dotnet` is used for path-based project registrations.
- Legacy `AddProject` calls were replaced with `AddDotnetProject` while retaining names, environment values, launch profiles, endpoints, references, waits, health checks, replicas, and publishing configuration.
- Explicit `ProjectResource` helper types were changed to `DotnetProjectResource`.
- Project references used only for generated legacy `Projects.*` metadata were removed. Application and service library references were retained.
- The secondary chapter 13/14 AppHosts now use external SQL password parameters and Aspire 17 `WithHttpEndpoint` argument names.
- The .NET 11 Games API client contract now includes `RevealGameAsync`, and the C# 14 `field` keyword collision in the chapter 9 Blazor client was renamed.

The chapter 14 AppHosts preserve their explicit HTTPS launch profile through `DotnetProjectResourceOptions.LaunchProfileName`. Chapter 6 retains the SQL migration project reference as an ordinary, build-only edge because its purpose is not represented in the AppHost model.

## Diagnostics and compatibility

Stable Aspire 17 `AddDotnetProject` registrations do not require `ASPIREDOTNETPROJECT001` suppressions. No `AddEFMigrations` calls are present, so `ASPIREPROJECTS001` suppression is not required. Existing narrow `ASPIRECOSMOSDB001` suppressions were retained around preview Cosmos DB emulator APIs.

The Dotnet project resource model changes coordinated build and IDE launch behavior. Watch-mode support remains separate from this migration; it must be evaluated independently when used.

## Validation

All 14 primary affected solutions restore and build successfully with the .NET 11.0.100 SDK. Of 26 upgraded projects outside those solution files, 24 build successfully.

Three independent chapter 9 sample blockers remain and are unrelated to the Aspire AppHost migration:

- `ch09/BlazorWASMAuth/BlazorWASMAuth.sln` has an `AuthenticationStateProvider` factory that returns an `HttpClient` instead of a provider.
- `ch09/BlazorServerTest/BlazorServerTest.csproj` contains no entry point.
- `ch09/Codebreaker.Console/Codebreaker.Console.csproj` calls a `DeleteGameAsync` method that the referenced client does not implement.

No legacy `AddProject`, `AddCSharpApp`, `Aspire.AppHost.Sdk`, or `IResourceBuilder<ProjectResource>` usage remains in the migrated chapter scope. All `AddDotnetProject` paths resolve to the intended project files.

The chapter 1 Aspire smoke test started in isolated mode. Its `webfrontend` and all three retained `apiservice` replicas became healthy, and the AppHost stopped cleanly.

Test execution results:

- Eleven migrated solution test runs passed. Direct chapter 7 and chapter 8 bot test runs passed 12 tests each.
- Chapter 10's 61 Microsoft Testing Platform unit/analyzer tests passed when its executable test projects were invoked directly; its seven integration tests also passed. Two Playwright tests failed because the configured external Azure Container Apps hostname no longer resolves.
- Chapter 15 and 16 bot test suites each passed 12 tests. Each Game APIs suite had 5 failures out of 17 involving existing serialization/exception assertions; these failures are recorded separately from the successful build and Aspire migration.

NuGet reported existing `System.Security.Cryptography.Pkcs` and `System.Security.Cryptography.Xml` vulnerability warnings while building the chapter 9 authentication sample. Local AppHost execution for the remaining chapters requires Docker and the external Azure/configuration dependencies selected by each sample.
