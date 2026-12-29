# read-list-api

## Run locally

You need the .NET 11 SDK and, for the `dev` profile, a running Docker (or Podman). The first build
downloads the matching Aspire CLI from NuGet.

Start the `AppHost` project with one of its two launch profiles, from your IDE or the command line:

| Profile | Database |
| --- | --- |
| `dev` | Cosmos DB emulator in a container that Aspire starts. No key needed. Data is kept in the `read-list-api-cosmos` Docker volume. |
| `prod` | The real cloud Cosmos DB account, read from your user secrets. Changes affect live data. |

```sh
dotnet run --project AppHost --launch-profile dev
dotnet run --project AppHost --launch-profile prod
```

The API is served at https://localhost:7089/swagger, and the Aspire dashboard opens at
https://localhost:17000.

Before using `prod`, store the account once. The secrets belong to the `Api` project and stay outside
the repository:

```sh
dotnet user-secrets set "CosmosDb:Account" "https://<account>.documents.azure.com:443/" --project Api
dotnet user-secrets set "CosmosDb:Key" "<key>" --project Api
```

To start the emulator with an empty database, stop the AppHost and run
`docker volume rm read-list-api-cosmos`.
