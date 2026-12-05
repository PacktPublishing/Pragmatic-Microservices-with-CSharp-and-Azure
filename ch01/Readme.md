# Chapter 1 - Introduction to .NET Aspire and Microservices

## Technical Requirements

The code in this chapter uses Aspire 17 and the .NET 11 SDK. Aspire AppHost projects use `Microsoft.NET.Sdk` with the Aspire hosting packages; no Aspire workload or legacy AppHost SDK is required.

Use the .NET 11 SDK with Visual Studio, Visual Studio Code, or JetBrains Rider,
as well as Docker Desktop and a Microsoft Azure subscription. Information about the installation is explained in this chapter.

The code for this chapter can be found in this GitHub repository: https://github.com/PacktPublishing/Pragmatic-Microservices-With-CSharp-and-Azure.

In the ch01 folder, you’ll see the projects with the result of this chapter. You’ll see these folders:

- Aspire – this folder contains four projects created with a .NET Aspire template to run a .NET Aspire project including one service and a Web application.
- Azure – this folder contains the same four projects from the previous folder, enhanced by using an Azure resource.

See [Installation](../installation.md) on how to install Visual Studio, Docker Desktop...

See [Run in local dev environment](../RunDevEnvironment.md) to run the solution locally deploying Azure resources.

## Aspire 17 and .NET 11 update

This chapter is updated for .NET Aspire 17.0.1 and .NET 11. AppHost projects use Microsoft.NET.Sdk, the Aspire hosting packages, and path-based AddDotnetProject registrations where project resources are configured.
