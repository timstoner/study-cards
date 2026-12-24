# Data API builder: Windows authentication and automatic entities

Data API builder (DAB) creates API endpoints for database objects. An API
endpoint is an address that an application can call to work with data.

This note uses DAB 2.0 or later on Windows. DAB connects to SQL Server with
Windows authentication. API callers sign in with Microsoft Entra ID.
No environment variables are used.

## Can DAB discover entities?

Yes. DAB 2.0 supports `autoentities` for SQL Server data sources. You define
patterns, and DAB discovers matching tables when it starts. You do not need a
separate `dab add` command for each table.

The configuration stores the patterns, not a permanent list of generated
entities. DAB evaluates the patterns again at each startup. A new matching
table can become available through the API after a restart.

The DAB 2.0 release notes describe automatic discovery for SQL Server tables.
Do not assume that views or stored procedures are included. Views can require
explicit key fields, and procedures require separate permissions.

## Two separate identities

Windows authentication controls the connection from DAB to SQL Server. SQL
Server sees the Windows identity running the DAB process, not the API caller.
That is normally your account in an interactive terminal. For a Windows
service, it is the service account.

Microsoft Entra ID authenticates callers to the API. DAB validates the
caller's access token and checks the configured API permissions. The database
connection does not automatically use the caller's identity.

## Before you start

- Install .NET 8 or later and DAB 2.0 or later.
- Use a SQL Server database that the DAB process can reach.
- Give the DAB Windows identity access only to the intended tables.
- Use a test database and tables with primary keys.
- Use a dedicated test schema with no sensitive data.
- Prepare an Entra tenant and permission to register an API application.

Automatic discovery can expose every column of each matched table. The
`authenticated` role in this example allows any caller with an accepted token
for this API to read those tables. It does not restrict access to a particular
user or filter rows.

## Install DAB

In PowerShell, install the current DAB tool:

```powershell
dotnet tool install --global Microsoft.DataApiBuilder
```

If DAB is already installed, update it with:

```powershell
dotnet tool update --global Microsoft.DataApiBuilder
```

Check the version and commands:

```powershell
dab --version
dab auto-config --help
dab auto-config-simulate --help
```

If PowerShell cannot find `dab`, open a new terminal and make sure that the
.NET global tools directory is on the path.

## Register the API in Microsoft Entra ID

1. In the Microsoft Entra admin center, register a single-tenant application
   for the API.
2. Record its application (client) ID and directory (tenant) ID.
3. Under **Expose an API**, set an Application ID URI such as `api://<app-id>`.
4. Add and enable a delegated scope named `Endpoint.Access`.
5. In the manifest, set `accessTokenAcceptedVersion` to `2`.
6. Configure a client application to request that scope. Obtain the required
   user or administrator consent.

The scope is `api://<app-id>/Endpoint.Access` when you use the default URI.
The client must request an access token for this API, not an ID token or a
token for Microsoft Graph. See the [Entra configuration guide](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/security/authenticate-entra)
for registration and client authorization details.

For a version 2 access token, the expected `aud` claim is normally the API
application's client ID, a GUID. The expected `iss` claim is
`https://login.microsoftonline.com/<tenant-id>/v2.0`. Configure DAB for the
actual intended audience and issuer of your API.

Microsoft's DAB Entra guide also shows `api://<app-id>` as an audience.
Microsoft's access-token claims reference states that a v2 token's `aud` is
the API client ID. The example below follows the claims reference for v2
tokens. If validation fails, compare the token's claims with the intended API
registration. Never send tokens to an untrusted site for inspection.

## Create an authenticated configuration

In PowerShell, select a working directory for the new configuration.
`dab init` overwrites its target file. This example uses
`dab-config.secure.json` to avoid changing an existing `dab-config.json`.
Make sure that the target file does not already contain work you need.

Replace the server, database, app ID, and tenant ID placeholders. Run:

```powershell
dab init --config .\dab-config.secure.json --database-type mssql --host-mode Production --auth.provider EntraID --auth.audience '<api-client-id-guid>' --auth.issuer 'https://login.microsoftonline.com/<tenant-id>/v2.0' --connection-string 'Server=tcp:sql.example.com,1433;Database=YourDatabase;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;' --rest.enabled true --graphql.enabled false --mcp.enabled false
```

DAB writes the connection string directly to the configuration file.
`Integrated Security=True` uses Windows authentication without a SQL password.
The server certificate must be trusted and its name must match the server
name. Configure a trusted certificate instead of disabling validation.

If you already have a connection string, use its server, database, and
required non-secret options. Remove SQL credentials and conflicting
authentication options. Do not put passwords in the configuration or
command history.

## Discover tables

The example below matches tables in a dedicated `api` schema. Replace
`api.%` with the approved schema and naming pattern for your test database.
`%` is a SQL `LIKE` wildcard.

```powershell
dab auto-config approved-tables --config .\dab-config.secure.json --patterns.include 'api.%' --patterns.name '{schema}_{object}' --template.rest.enabled true --template.graphql.enabled false --template.mcp.dml-tools false --permissions 'authenticated:read'
```

The command writes an `autoentities` definition to the configuration. It does
not create individual entity blocks. A table named `api.Products` becomes
the entity `api_Products`. The example grants read access only.

Do not use a broad pattern such as `%.%` without reviewing every matching
table and column. New matching tables can be exposed after a later restart.
Use a dedicated schema and restrict the SQL Server identity's permissions.
For stricter access, configure suitable custom roles, fields, and row policies.

## Preview and review

Run the simulation before starting the API:

```powershell
dab auto-config-simulate --config .\dab-config.secure.json
```

The simulation connects to SQL Server and lists matching objects and entity
names. It does not change the configuration. `dab auto-config` in the previous
step already changed the file.

Review the matched tables and their columns. Change the patterns if the list
contains any table that callers must not read. Check the configuration for
old explicit `entities` with `anonymous` permissions. Explicit entities can
take precedence over an auto-generated entity with the same name.

## Start and test

Start DAB from the working directory:

```powershell
dab start --config .\dab-config.secure.json
```

Read the `Now listening on` address in the output. First request a discovered
entity without a token. The request must not return table data. Then acquire
an access token for the API's delegated scope using your authorized client.

For example, if Azure CLI is installed and authorized to request the scope,
run the following in a second PowerShell window. Replace both placeholders:

```powershell
az login --tenant '<tenant-id>'
$token = az account get-access-token --tenant '<tenant-id>' --scope 'api://<app-id>/Endpoint.Access' --query accessToken --output tsv
if ($LASTEXITCODE -ne 0 -or -not $token) { throw 'Token request failed.' }
```

The scope uses the API's Application ID URI. Your tenant's consent policy
can require an administrator to authorize Azure CLI as a client first.
The [Entra configuration guide](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/security/authenticate-entra)
explains client authorization.

Use the token only with the intended DAB endpoint. In another PowerShell
window, if you obtained the token from another client, paste it at the masked
prompt. Skip this prompt if you already assigned `$token` with Azure CLI:

```powershell
$secureToken = Read-Host 'API access token' -AsSecureString
$token = [System.Net.NetworkCredential]::new('', $secureToken).Password
```

Replace the URL with the local address reported by DAB and the entity name
shown by the simulation:

```powershell
$headers = @{ Authorization = "Bearer $token" }
Invoke-RestMethod 'http://localhost:5000/api/api_Products' -Headers $headers
Remove-Variable token, headers
```

The HTTP example is for an isolated local test only. Use HTTPS with a trusted
certificate for network access. The token exists in process memory until
removed or the process ends. If you used the masked prompt, also remove
`$secureToken`. Do not paste tokens into source files or logs.
Stop DAB with `Ctrl+C` when the test is complete.

If the token is rejected, check its intended audience, issuer, expiration, and
signature. If access is forbidden, review the entity permissions. Also check
the SQL Server identity, table names, certificate, and database permissions.

## Before production

Use HTTPS and network controls. Restrict which callers, tables, columns, and
rows can be accessed. `authenticated:read` alone is not a user-specific access
policy. Review new matching tables before each deployment or restart.

Azure SQL Database does not use ordinary SQL Server Windows integrated
authentication. Choose a supported Microsoft Entra database authentication
method for that service.

## Microsoft Learn sources

- [Auto configuration concepts](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/config/auto-config)
- [DAB 2.0 release notes](https://learn.microsoft.com/en-us/azure/data-api-builder/whats-new/version-2-0)
- [Configure automatic entities](https://learn.microsoft.com/en-us/azure/data-api-builder/command-line/dab-auto-config)
- [Preview automatic entities](https://learn.microsoft.com/en-us/azure/data-api-builder/command-line/dab-auto-config-simulate)
- [Configure Microsoft Entra ID authentication](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/security/authenticate-entra)
- [Access token claims reference](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference)
- [Initialize a configuration](https://learn.microsoft.com/en-us/azure/data-api-builder/command-line/dab-init)
- [Connection strings for Microsoft.Data.SqlClient](https://learn.microsoft.com/en-us/sql/connect/ado-net/connection-strings)
