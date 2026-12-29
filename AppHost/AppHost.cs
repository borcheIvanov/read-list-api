using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddDotnetProject("api", "../Api/Api.csproj");

// Set by the launch profile: "dev" uses the emulator, "prod" uses the cloud account from the Api
// project's user secrets. Defaults to the emulator so the cloud is only used when asked for.
if (builder.Configuration.GetValue("UseCosmosEmulator", true))
{
    var cosmos = builder.AddAzureCosmosDB("cosmos-emulator")
        .RunAsEmulator(emulator => emulator
            .WithDataExplorer()
            .WithDataVolume("read-list-api-cosmos"));

    api.WithReference(cosmos).WaitFor(cosmos);
}

builder.Build().Run();
