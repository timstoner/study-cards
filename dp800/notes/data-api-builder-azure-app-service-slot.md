# Data API builder in an Azure App Service slot

## Goal

This guide deploys Data API builder (DAB) to a Linux Azure App Service
deployment slot. DAB exposes a read-only REST endpoint for one existing
Azure SQL Database table. Microsoft Entra ID authenticates the API caller.

The guide does not enable anonymous access to the table. It grants the
`sample_reader` API role to a chosen user. Azure SQL sees the slot's managed
identity, not the identity of the API caller.

This is a sample, not a production security design. Review the table,
columns, network access, and assigned users before deployment.

For pull request checks and automatic deployment of the SQL project and DAB
package, see [AdventureWorks2025 GitHub deployment](adventureworks2025-github-deployment.md).

## How the pieces fit together

```text
Signed-in user
    |
    | Entra access token and sample_reader role
    v
App Service slot running DAB
    |
    | Slot's system-assigned managed identity
    v
Azure SQL Database
```

An access token is a credential issued for a specific API. DAB validates the
token and checks its role. A managed identity is an Azure-managed identity
that lets the slot connect to Azure SQL without a SQL password.

The API registration and the slot identity are different identities. Giving
the slot database access does not give API callers access. Assigning an API
role does not give callers direct database access.

## Before you start

You need:

- An existing Azure SQL Database in the same Entra tenant as the slot.
- A non-sensitive sample table with a primary key.
- Permission to create or configure a Linux App Service and a deployment
  slot. Standard, Premium, and Isolated plans support slots. Check current
  pricing and slot limits before creating or scaling a plan.
- Permission to register an Entra application and assign its app roles.
- An Entra administrator for Azure SQL, or another Entra user with permission
  to create database users and grant access.
- Azure CLI, PowerShell, and the .NET 8 SDK or later on your Windows computer.

If you already have a compatible Linux App Service, use its existing slot or
create a new one. Do not deploy this package to an app or slot that contains
work you need. The deployment replaces the slot's application content.

Record these values:

| Value | Example or description |
|---|---|
| Azure subscription | The subscription that contains the App Service |
| Resource group | The group that contains the App Service |
| Web app name and slot name | An existing app and a slot such as `staging` |
| SQL server and database | `your-server.database.windows.net` and the database name |
| Sample table | A schema and table name such as `dbo.SampleProducts` |
| Entra tenant ID | The directory ID for the API registration and SQL |

Use your actual database object names. This guide does not create or alter
the sample table.

## Create or select the slot

1. In the Azure portal, open the Linux App Service.
2. Under **Deployment slots**, open the intended slot. If it does not exist,
   select **Add** and create it.
3. If you create the slot, avoid cloning unrelated production configuration.
4. On the slot page, record its HTTPS URL.
5. On the slot's configuration page, select a supported .NET runtime that
   can run .NET 8 applications.
6. Enable HTTPS only for the app. Review the slot's access restrictions.

If you need a new app, create a Linux App Service with a .NET runtime and a
slot-capable plan first. Use a dedicated test app and review the plan cost.
The [App Service slot guide](https://learn.microsoft.com/en-us/azure/app-service/deploy-staging-slots)
describes the portal steps.

A slot has its own live hostname. Zero production traffic to the slot does
not make its hostname private. For a restricted lab, apply an inbound access
restriction to the slot before deployment.

## Enable the slot identity

In the slot, open **Settings** > **Identity**. Turn on the
**System assigned** identity and save it. Record the principal ID.

Managed identity configuration belongs to the slot. The production app and
the slot do not automatically share the same system-assigned identity.
Find the slot identity in Microsoft Entra ID by its principal ID and record
its exact display name. You need that name when you create the database user.

## Allow the slot to reach Azure SQL

Choose a network path that matches the SQL server configuration:

- For a public SQL endpoint, allow the slot's outbound IP addresses in the
  Azure SQL server firewall. Find them on the slot's **Properties** page.
  Add your workstation IP separately if you need to connect as an
  administrator.
- For a private SQL endpoint, configure App Service virtual network
  integration, routing, and private DNS for the SQL hostname.

Outbound addresses can change. Premium V4 does not provide a stable list.
Use a suitable virtual network and NAT gateway when you need stable public
outbound addresses. Do not assume that allowing all Azure services restricts
access to your app.

Network access and authentication are separate. A permitted IP address
does not grant a SQL login or table permission. DAB also needs outbound HTTPS
access to the Entra endpoints used to validate tokens.

## Grant the slot access to the table

In the Azure portal, make sure that the SQL logical server has a Microsoft
Entra administrator. Connect directly to the target database in SSMS or
Azure Data Studio using an authorized Entra account.

Replace the placeholders with the actual slot identity display name, schema,
and table. Run these statements in the target database:

```sql
CREATE USER [<slot-identity-display-name>] FROM EXTERNAL PROVIDER;

GRANT SELECT ON OBJECT::[<schema>].[<table>]
TO [<slot-identity-display-name>];
```

The example grants read access to one table. It does not grant writes or
`db_datareader` access to every table. The DAB identity needs access to the
table metadata as well as its data.

If the identity already has a database user, inspect its existing grants
instead of creating it again. If identity lookup fails, allow time for Entra
replication and check the principal ID and display name. If names are
duplicated or directory lookup permissions are missing, resolve those issues
with the tenant administrator before retrying.

## Register the API

1. In the Microsoft Entra admin center, open **App registrations**.
2. Register a new single-tenant application for the DAB API.
3. Leave the API registration's redirect URI blank.
4. Record the application (client) ID and directory (tenant) ID.
5. Under **Expose an API**, set the Application ID URI to `api://<api-client-id>`.
6. Add and enable a delegated scope named `Endpoint.Access`.
7. In the manifest, set `accessTokenAcceptedVersion` to `2` and save.

The client requests `api://<api-client-id>/Endpoint.Access`. The scope
allows a client to request a delegated token. The DAB configuration below
uses the `sample_reader` role to authorize table reads.

For version 2 access tokens, the `aud` claim is the API client ID GUID. The
issuer is `https://login.microsoftonline.com/<tenant-id>/v2.0`. The DAB Entra
guide also shows an Application ID URI as an audience. This guide follows the
version 2 claim format in the Microsoft access-token reference.

## Assign the reader role

1. In the API registration, open **App roles** and create a role.
2. Set its display name to `Sample Reader`.
3. Set allowed member types to **Users/Groups**.
4. Set its value to `sample_reader` and enable the role.
5. Open **Enterprise applications** and select the API application.
6. Under **Users and groups**, assign your test user to `Sample Reader`.

The role value is case-sensitive for this example. Creating a role alone
does not assign it to a user. The client must send
`X-MS-API-ROLE: sample_reader`, and DAB checks that the token contains that
role.

Do not grant `anonymous` or the general `authenticated` role access to this
entity. A valid token without the assigned role must not read the table.
The sample role controls access to the whole exposed table. It does not
filter individual rows or enforce a specific delegated scope.

## Prepare the deployment folder

Create a new, empty working folder on your Windows computer. Open PowerShell
in that folder. Do not use a folder that contains an existing DAB
configuration or deployment package.

This guide pins DAB `2.0.9`, the version used in Microsoft's App Service
example. Use the same version for the tool and the runtime payload. Review
the version's security and support status before a real deployment.

```powershell
dotnet --version
az --version
dotnet new tool-manifest
dotnet tool install Microsoft.DataApiBuilder --version 2.0.9
dotnet tool restore
dotnet tool run dab --version
```

The .NET SDK restores the tool on your computer. App Service runs the
packaged runtime. It does not restore the tool at startup.

## Create the DAB configuration

Replace the placeholders in this PowerShell block. Use the SQL server name
without `.database.windows.net` and the exact `schema.table` name of the
approved table.

```powershell
$tenantId = '<tenant-id>'
$apiId = '<api-client-id-guid>'
$sqlServer = '<sql-server-name>'
$database = '<database-name>'
$table = '<schema>.<table>'

$connection = "Server=tcp:$sqlServer.database.windows.net,1433;Initial Catalog=$database;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;"
$issuer = "https://login.microsoftonline.com/$tenantId/v2.0"

dotnet tool run dab init --database-type mssql --connection-string $connection --host-mode Production --auth.provider EntraID --auth.audience $apiId --auth.issuer $issuer --rest.enabled true --graphql.enabled false --mcp.enabled false

dotnet tool run dab auto-config sample-tables --patterns.include $table --patterns.name '{schema}_{object}' --template.rest.enabled true --template.graphql.enabled false --template.mcp.dml-tools false --permissions 'sample_reader:read'
```

`dab init` overwrites `dab-config.json` if it already exists. The connection
string contains no password. It uses the slot's system-assigned identity, so
it does not include `User ID`.

The exact table pattern lets DAB discover the entity at startup without a
separate entity definition. For example, `dbo.SampleProducts` becomes
`dbo_SampleProducts`. Confirm the actual name in the DAB startup logs.
Patterns use SQL `LIKE` rules. If a schema or table name contains `_`, `%`,
or `[`, escape those characters in the pattern. For example, use `[_]` for
a literal underscore. Compare the discovered objects with the intended table.

Open `dab-config.json` and review it before deployment. Make sure that:

- The provider is `EntraID` and the issuer and audience are correct.
- REST is enabled, while GraphQL and MCP are disabled.
- The only included table is the approved table.
- The only permission for that table is `sample_reader:read`.
- No existing entity or automatic pattern grants `anonymous` access.

The read permission exposes the table's columns by default. Choose a table
that contains only data the assigned users can read. Use field restrictions
or an appropriately designed view for finer control.

Do not use a broad pattern such as `dbo.%` without reviewing every matching
table. DAB evaluates patterns again at startup. New matching tables can
become available after a restart if the database identity can read them.

`dab validate` and `dab auto-config-simulate` need a database connection. The
managed identity in this configuration exists on the slot, not on your
computer. Local validation with this connection string cannot prove that the
slot identity works.

## Package the runtime

Create `startup.sh` in the working folder with these contents:

```sh
#!/bin/sh
set -eu
exec dotnet ./dab/Microsoft.DataApiBuilder.dll start --config ./dab-config.json
```

Save `startup.sh` with LF line endings in VS Code. The App Service host runs
Linux and cannot reliably run a script saved with Windows CRLF line endings.

Run this PowerShell block in the same working folder. It creates a new `app`
folder and copies the runtime restored by the pinned tool:

```powershell
$dabVersion = '2.0.9'
$globalPackages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
$dabPayload = Join-Path $globalPackages "microsoft.dataapibuilder\$dabVersion\tools\net8.0\any"
$appDirectory = Join-Path (Get-Location) 'app'

if (Test-Path $appDirectory) { throw 'The app folder already exists. Use a new working folder.' }
if (Test-Path '.\deploy.zip') { throw 'deploy.zip already exists. Use a new working folder.' }
if (-not (Test-Path (Join-Path $dabPayload 'Microsoft.DataApiBuilder.dll'))) {
    throw 'The pinned DAB runtime payload was not found. Restore the tool first.'
}

New-Item -ItemType Directory -Path (Join-Path $appDirectory 'dab') | Out-Null
Copy-Item '.\dab-config.json', '.\startup.sh' -Destination $appDirectory
Copy-Item (Join-Path $dabPayload '*') -Destination (Join-Path $appDirectory 'dab') -Recurse
tar.exe -a -c -f deploy.zip -C $appDirectory dab-config.json startup.sh dab
if ($LASTEXITCODE -ne 0) { throw 'ZIP creation failed.' }
tar.exe -tf deploy.zip
```

The ZIP root must contain `dab-config.json`, `startup.sh`, and `dab`. The
archive must use forward slashes inside ZIP entry names. Microsoft recommends
`tar.exe` on Windows because `Compress-Archive` can create incompatible
entry separators.

## Configure and deploy the slot

The slot needs an app setting for its internal listening address. This is a
host setting, not a SQL credential. The connection string remains in the
DAB configuration and contains no secret.

Replace the placeholders and run these commands in PowerShell:

```powershell
$subscription = '<subscription-id>'
$resourceGroup = '<resource-group>'
$app = '<app-name>'
$slot = '<slot-name>'

az login --tenant $tenantId
az account set --subscription $subscription
az webapp show --resource-group $resourceGroup --name $app --slot $slot --query '{name:name,host:defaultHostName}' --output table

az webapp config appsettings set --resource-group $resourceGroup --name $app --slot $slot --slot-settings 'ASPNETCORE_URLS=http://0.0.0.0:8080'
az webapp config set --resource-group $resourceGroup --name $app --slot $slot --startup-file 'sh startup.sh' --always-on true
az webapp log config --resource-group $resourceGroup --name $app --slot $slot --application-logging filesystem --docker-container-logging filesystem --level information
```

Make sure that the displayed app and hostname are the intended slot before
deployment. The following command replaces content in that slot. It does
not deploy to or swap the production slot.

```powershell
az webapp deploy --resource-group $resourceGroup --name $app --slot $slot --src-path '.\deploy.zip' --type zip --clean true --restart false --timeout 600000
if ($LASTEXITCODE -ne 0) { throw 'Deployment failed. Review deployment history before retrying.' }
az webapp restart --resource-group $resourceGroup --name $app --slot $slot
```

This sample uses DAB's `EntraID` provider for bearer-token validation. It
does not require the separate App Service authentication feature. Do not
switch DAB to the `AppService` provider unless App Service authentication is
configured to provide trusted identity headers.

## Authorize Azure CLI as a test client

In the API registration, open **Expose an API**. Under **Authorized client
applications**, add the Azure CLI client ID:

```text
04b07795-8ddb-461a-bbee-02f9e1bf7b46
```

Select the `Endpoint.Access` scope and save. Your tenant's policy can require
administrator consent. This authorizes a client to request the scope. It
does not assign the `sample_reader` role to the signed-in user.

## Test access

Wait for the slot to start. Get its actual hostname and set the endpoint
using the entity name that DAB discovered:

```powershell
$hostName = az webapp show --resource-group $resourceGroup --name $app --slot $slot --query defaultHostName --output tsv
if ($LASTEXITCODE -ne 0 -or -not $hostName) { throw 'Could not find the slot hostname.' }
$base = "https://$hostName"
$entity = '<schema>_<table>'
$url = "$base/api/$entity"
```

First request the entity without a token:

```powershell
curl.exe --silent --output NUL --write-out 'HTTP %{http_code}\n' "$url"
```

The response must not be a successful data response. A `401` or `403` is
expected. If you receive table data, stop and remove the exposure before
continuing.

Request a token for the API as the user assigned to `Sample Reader`:

```powershell
az login --tenant $tenantId
$scope = "api://$apiId/Endpoint.Access"
$token = az account get-access-token --tenant $tenantId --scope $scope --query accessToken --output tsv
if ($LASTEXITCODE -ne 0 -or -not $token) { throw 'Token request failed.' }

$headers = @{
    Authorization = "Bearer $token"
    'X-MS-API-ROLE' = 'sample_reader'
}
Invoke-RestMethod -Uri $url -Headers $headers
```

The response contains a `value` array of rows if the table contains data.
Test a request with the role header omitted. It must not return table data
because this example grants no `authenticated` permission. A user without
the assigned role must also be denied when requesting `sample_reader`.

Use a fresh access token for the API, not an ID token or a Microsoft Graph
token. Do not paste the token into source files, logs, or external websites.
When finished, remove it from the PowerShell session:

```powershell
Remove-Variable token, headers -ErrorAction SilentlyContinue
```

These tests cover the entity endpoint. The app root and diagnostic endpoints
can have different behavior. Use App Service access restrictions or an
appropriate gateway if every route must be inaccessible without extra
protection.

## Troubleshooting

| Symptom | What to inspect |
|---|---|
| `401` with a token | Check the token's issuer, audience, expiration, and signature. Request a v2 access token for this API. |
| `403` with a token | Assign `sample_reader`, acquire a new token, and send the matching role header. Review DAB permissions. |
| `404` | Check the slot hostname, `/api` path, discovered entity name, table pattern, and DAB startup logs. |
| SQL login or permission error | Check the slot identity, database user, table grant, and target database. |
| SQL timeout | Check the SQL firewall, slot outbound addresses, virtual network route, and DNS. |
| `503` or startup failure | Check the runtime payload, LF line endings, startup command, listening address, and slot logs. |

Download or inspect logs for the slot, not the production app. Do not put
tokens in log output. The root response can show DAB status and version.
In production mode, `/health` can return `403` even when DAB is running.

## Before a slot swap

This guide does not perform a swap. A swap can change the production app.
Review production and slot configuration, network access, and authorization
before you use one.

System-assigned identities belong to their slots. Make sure that the
production identity has only the required SQL permissions. Recheck
slot-specific settings and database targets. If the connection string is
packaged in `dab-config.json`, that file moves with the deployed content.
Use separate deployment artifacts or a reviewed slot-specific configuration
strategy when the slots target different databases.

## Sources

- [Deploy DAB to Azure App Service](https://learn.microsoft.com/en-us/azure/data-api-builder/deployment/azure-app-service)
- [Configure DAB with Microsoft Entra ID](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/security/authenticate-entra)
- [DAB authorization overview](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/security/authorization-overview)
- [DAB automatic configuration](https://learn.microsoft.com/en-us/azure/data-api-builder/concept/config/auto-config)
- [Set up App Service deployment slots](https://learn.microsoft.com/en-us/azure/app-service/deploy-staging-slots)
- [Managed identities in App Service](https://learn.microsoft.com/en-us/azure/app-service/overview-managed-identity)
- [App Service outbound IP addresses](https://learn.microsoft.com/en-us/azure/app-service/overview-inbound-outbound-ips)
- [Microsoft Entra access-token claims](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference)
- [Authorize Azure CLI as a client application](https://learn.microsoft.com/en-us/azure/azure-sovereign-clouds/private/foundry-local/how-to-configure-authentication#step-4-authorize-azure-cli)
