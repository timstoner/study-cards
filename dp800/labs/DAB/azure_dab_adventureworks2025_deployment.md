# Deploy an AdventureWorks2025 REST API and website to Azure

Use two Azure App Service apps: one runs Data API builder (DAB), and one serves the website. The browser calls DAB over HTTPS. DAB connects to your existing Azure SQL database through a managed identity, without a database password.

These PowerShell commands create a read-only demonstration. They do not recreate your database. They were not run against your subscription.

The companion `dab-config.json` instead exposes only `Production.Product`, with authenticated create, read, update, and delete access. It has no anonymous permissions. Follow the companion configuration section below before deploying that file.

```text
Browser -> Website App Service
Browser -> DAB App Service -> Azure SQL / adventureworks2025
```

## 1. Set names and create the hosting resources

Replace the placeholders. App names and registry names must be globally unique. These commands create two billable B1 plans and an Azure Container Registry.

Install Azure CLI before you start. Run the commands in the same PowerShell session so that the variables remain available.

```powershell
az login
az account set --subscription "<subscription-id>"

$Rg = "rg-adventureworks-web"
$Location = "eastus"

$ApiPlan = "plan-adventureworks-api"
$WebPlan = "plan-adventureworks-web"

$ApiApp = "<unique-dab-app-name>"
$WebApp = "<unique-website-app-name>"
$Acr = "<uniqueregistryname>"

$SqlRg = "<existing-sql-resource-group>"
$SqlServer = "<existing-sql-server-name>"
$Database = "adventureworks2025"

# Use a published DAB image version that matches your configuration.
$DabVersion = "2.0.9"
$ImageTag = "v1"

az group create --name $Rg --location $Location

az appservice plan create --resource-group $Rg --name $ApiPlan `
    --location $Location --sku B1 --is-linux

az appservice plan create --resource-group $Rg --name $WebPlan `
    --location $Location --sku B1 --is-linux

az acr create --resource-group $Rg --name $Acr `
    --location $Location --sku Basic --admin-enabled false

az webapp list-runtimes --os linux --output table

# If unavailable in your region, select a supported Node LTS runtime above.
az webapp create --resource-group $Rg --plan $WebPlan `
    --name $WebApp --runtime "NODE:24-lts"

$WebHost = az webapp show --resource-group $Rg --name $WebApp `
    --query defaultHostName --output tsv
$WebUrl = "https://$WebHost"

az webapp update --resource-group $Rg --name $WebApp --https-only true
az webapp config set --resource-group $Rg --name $WebApp --always-on true
```

For lower cost, both apps can share the same Linux plan. Use `$ApiPlan` when creating the website instead of creating `$WebPlan`.

Stop if an Azure CLI command fails. Resolve the error before you run the next step.

## 2. Prepare your DAB configuration

Create a dedicated directory containing your finished `dab-config.json`. Do not run the container build from your entire repository.

Your configuration needs this connection-string reference:

```json
"data-source": {
  "database-type": "mssql",
  "connection-string": "@env('DATABASE_CONNECTION_STRING')"
}
```

Merge these settings into your existing `runtime` section. Replace the origin with the value of `$WebUrl`, without a trailing slash.

```json
"runtime": {
  "rest": {
    "enabled": true,
    "path": "/api"
  },
  "host": {
    "mode": "production",
    "cors": {
      "origins": ["https://<actual-website-hostname>"],
      "allow-credentials": false
    }
  }
}
```

These fragments are not complete configuration files. Preserve your entity definitions and other required settings.

CORS controls browser access across domains. It does not authenticate users or prevent direct API requests.

For this demonstration, expose only selected sample tables with `anonymous` permissions limited to `read`. Do not expose confidential tables or grant `anonymous:*`.

## 3. Package the configuration and deploy DAB

Run these commands inside the directory containing `dab-config.json`.

The `/App` path below is inside the Linux container, not your Windows filesystem.

```powershell
@"
FROM mcr.microsoft.com/azure-databases/data-api-builder:$DabVersion
COPY dab-config.json /App/dab-config.json
"@ | Set-Content .\Dockerfile -Encoding ascii

# Limit the files uploaded to the remote build.
@'
*
!Dockerfile
!dab-config.json
'@ | Set-Content .\.dockerignore -Encoding ascii

# Build in Azure. Local Docker is not required.
az acr build --registry $Acr --image "adventureworks-dab:$ImageTag" `
    --file .\Dockerfile .

$AcrHost = az acr show --resource-group $Rg --name $Acr `
    --query loginServer --output tsv
$AcrId = az acr show --resource-group $Rg --name $Acr `
    --query id --output tsv

$Image = "$AcrHost/adventureworks-dab:$ImageTag"

az webapp create --resource-group $Rg --plan $ApiPlan `
    --name $ApiApp --container-image-name $Image

$PrincipalId = az webapp identity assign `
    --resource-group $Rg --name $ApiApp `
    --query principalId --output tsv

az role assignment create --assignee-object-id $PrincipalId `
    --assignee-principal-type ServicePrincipal `
    --role AcrPull --scope $AcrId

# Allow App Service to pull the private image using its identity.
'{"acrUseManagedIdentityCreds":true}' |
    Set-Content .\acr-settings.json -Encoding ascii

az webapp config set --resource-group $Rg --name $ApiApp `
    --generic-configurations "@.\acr-settings.json"

$SqlHost = az sql server show --resource-group $SqlRg `
    --name $SqlServer --query fullyQualifiedDomainName --output tsv

$ConnectionString = "Server=tcp:$SqlHost,1433;Initial Catalog=$Database;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;"

az webapp config appsettings set --resource-group $Rg --name $ApiApp `
    --settings "DATABASE_CONNECTION_STRING=$ConnectionString" `
    "ASPNETCORE_URLS=http://0.0.0.0:5000" "WEBSITES_PORT=5000"

az webapp update --resource-group $Rg --name $ApiApp --https-only true
az webapp config set --resource-group $Rg --name $ApiApp --always-on true

az webapp log config --resource-group $Rg --name $ApiApp `
    --docker-container-logging filesystem

$ApiHost = az webapp show --resource-group $Rg --name $ApiApp `
    --query defaultHostName --output tsv
$ApiUrl = "https://$ApiHost"
```

Your Azure account needs permission to build images in the registry and create the `AcrPull` role assignment.

The API cannot start successfully until the identity permissions and SQL networking in the next section are ready. Identity and role changes can take several minutes.

This example uses the classic App Service custom-container model. `WEBSITES_PORT` applies to that model. For a sidecar-enabled app, configure the main container's target port instead.

## 4. Allow DAB to connect to Azure SQL

### Database permissions

Your SQL server needs a Microsoft Entra administrator. Inspect the existing administrator without replacing it:

```powershell
az sql server ad-admin list --resource-group $SqlRg `
    --server-name $SqlServer --output table
```

Connect directly to `adventureworks2025` as that administrator. Run this SQL, replacing the identity name with `$ApiApp`:

```sql
CREATE USER [<unique-dab-app-name>] FROM EXTERNAL PROVIDER;

-- Example for one selected table.
GRANT SELECT ON OBJECT::[Production].[Product]
TO [<unique-dab-app-name>];
```

Repeat the grants for the objects in your DAB configuration. Azure resource roles do not replace these database permissions. Keep the identity out of `db_owner`.

### Network access

The following commands assume that your SQL server allows access through its public endpoint. They allow the API app's possible outbound IP addresses, not every Azure service.

```powershell
$OutboundIps = az webapp show --resource-group $Rg --name $ApiApp `
    --query possibleOutboundIpAddresses --output tsv

if ([string]::IsNullOrWhiteSpace($OutboundIps)) {
    throw "App Service did not return outbound IP addresses."
}

$Ips = $OutboundIps.Split(",") | Sort-Object -Unique

foreach ($Ip in $Ips) {
    $RuleName = "$ApiApp-$($Ip.Replace('.', '-'))"
    az sql server firewall-rule create --resource-group $SqlRg `
        --server $SqlServer --name $RuleName `
        --start-ip-address $Ip --end-ip-address $Ip
}

az webapp restart --resource-group $Rg --name $ApiApp
```

Revisit these rules after changing the plan or hosting resources because outbound addresses can change.

If SQL uses a private endpoint, use App Service virtual network integration and private DNS instead. Do not enable SQL public access just to run this example.

## 5. Create and deploy a minimal website

This website calls one DAB entity and displays its response. Replace `Product` with the REST entity path from your configuration.

Run this from your deployment working directory:

```powershell
New-Item -ItemType Directory -Path .\frontend -Force | Out-Null

@'
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");

const apiBaseUrl = process.env.API_BASE_URL;
const entityPath = process.env.API_ENTITY_PATH;

if (!apiBaseUrl || !entityPath) {
  throw new Error("API_BASE_URL and API_ENTITY_PATH are required.");
}

const html = fs.readFileSync(path.join(__dirname, "index.html"));

http.createServer((req, res) => {
  if (req.method !== "GET") {
    res.writeHead(405, { Allow: "GET" });
    return res.end("Method not allowed");
  }

  if (req.url === "/configuration") {
    res.writeHead(200, {
      "Content-Type": "application/json",
      "Cache-Control": "no-store"
    });
    return res.end(JSON.stringify({ apiBaseUrl, entityPath }));
  }

  if (req.url !== "/") {
    res.writeHead(404);
    return res.end("Not found");
  }

  res.writeHead(200, { "Content-Type": "text/html; charset=utf-8" });
  res.end(html);
}).listen(process.env.PORT || 8080, "0.0.0.0");
'@ | Set-Content .\frontend\server.js -Encoding utf8

@'
<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>AdventureWorks</title>
<h1>AdventureWorks</h1>
<button id="load">Load records</button>
<pre id="output" aria-live="polite">Select Load records.</pre>
<script>
const output = document.querySelector("#output");
const button = document.querySelector("#load");

button.addEventListener("click", async () => {
  button.disabled = true;
  output.textContent = "Loading...";

  try {
    const configurationResponse = await fetch("/configuration");
    if (!configurationResponse.ok) {
      throw new Error(`Configuration HTTP ${configurationResponse.status}`);
    }

    const configuration = await configurationResponse.json();
    const url = new URL(
      `${configuration.apiBaseUrl}/api/${configuration.entityPath}`
    );
    url.searchParams.set("$first", "20");

    const response = await fetch(url);
    if (!response.ok) {
      const detail = await response.text();
      throw new Error(`API HTTP ${response.status}: ${detail}`);
    }

    const data = await response.json();
    output.textContent = JSON.stringify(data, null, 2);
  } catch (error) {
    output.textContent = error.message;
  } finally {
    button.disabled = false;
  }
});
</script>
</html>
'@ | Set-Content .\frontend\index.html -Encoding utf8

az webapp config appsettings set --resource-group $Rg --name $WebApp `
    --settings "API_BASE_URL=$ApiUrl" "API_ENTITY_PATH=Product"

az webapp config set --resource-group $Rg --name $WebApp `
    --startup-file "node server.js"

# Put the files directly at the ZIP root.
tar.exe -a -c -f .\frontend.zip -C .\frontend server.js index.html

az webapp deploy --resource-group $Rg --name $WebApp `
    --src-path .\frontend.zip --type zip
```

The ZIP command requires Windows `tar.exe`.

The website sends only the API address to the browser. Never put the SQL connection string or database credentials in frontend code.

## 6. Confirm the connection

Run these commands after both deployments finish:

```powershell
# Replace Product if your configured REST path differs.
Invoke-RestMethod "$ApiUrl/api/Product?`$first=1"

# Confirm that DAB returns the exact allowed browser origin.
$Response = Invoke-WebRequest "$ApiUrl/api/Product?`$first=1" `
    -Headers @{ Origin = $WebUrl }
$Response.Headers["Access-Control-Allow-Origin"]

Start-Process $WebUrl

# If the API fails:
az webapp log tail --resource-group $Rg --name $ApiApp
```

A successful direct API request does not prove browser access works. Open the website and select `Load records` to test both the frontend and CORS.

## 7. Deploy changes to the DAB configuration

When your DAB configuration changes, rebuild with a new image tag and update the API. Run the build from the directory containing `Dockerfile` and `dab-config.json`.

```powershell
$ImageTag = "v2"

az acr build --registry $Acr --image "adventureworks-dab:$ImageTag" `
    --file .\Dockerfile .

az webapp config container set --resource-group $Rg --name $ApiApp `
    --container-image-name "$AcrHost/adventureworks-dab:$ImageTag" `
    --container-registry-url "https://$AcrHost"

az webapp restart --resource-group $Rg --name $ApiApp
```

Repeat the connection steps after the update. If you add database objects, grant the identity access to those objects before the update.

## Authentication before production

This example permits public reads of whichever entities have `anonymous:read`. For restricted data, configure Microsoft Entra authentication on the API and change DAB permissions to authenticated roles. Make the frontend acquire and send an API access token.

Protecting only the website does not protect the API. Do not treat a CORS origin list as an access-control policy.

If you use App Service authentication, configure DAB's authentication provider as `AppService` only after App Service authentication is enabled.

## Use the companion Product configuration

The companion `dab-config.json` targets DAB 2.0.9 and exposes `/api/Product`. It validates Microsoft Entra access tokens directly with the `EntraID` provider. GraphQL and MCP are disabled.

Create a single-tenant app registration for the API. Expose a delegated scope, such as `api://<api-client-id>/Endpoint.Access`, and configure the API registration to issue v2 access tokens. Register your website as a separate browser client with its HTTPS redirect URI. Grant that client permission to the API scope and complete consent.

Set these additional app settings after section 3. Use the API registration's client ID, not the website's client ID, as the audience. For v2 access tokens, the `aud` claim contains the API client ID, not its `api://` scope prefix.

```powershell
$TenantId = "<microsoft-entra-tenant-id>"
$ApiClientId = "<api-app-registration-client-id>"

az webapp config appsettings set --resource-group $Rg --name $ApiApp `
    --settings "DAB_WEB_ORIGIN=$WebUrl" `
    "DAB_AUTH_AUDIENCE=$ApiClientId" `
    "DAB_AUTH_ISSUER=https://login.microsoftonline.com/$TenantId/v2.0"
```

Keep `DATABASE_CONNECTION_STRING` from section 3. The web origin must include `https://` and must not end with a slash.

Grant the DAB managed identity these database permissions in `adventureworks2025`. Run this after creating the user in section 4:

```sql
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[Production].[Product]
TO [<unique-dab-app-name>];
```

Database constraints still apply. Omit the identity column `ProductID` when creating a product. Required columns without defaults must appear in the request. Foreign keys require existing related records, even though those related tables are not exposed by this API.

Every caller with a valid API-scoped token receives these Product permissions. This configuration does not distinguish readers from writers. Use custom app roles if you need that distinction.

The minimal website in section 5 does not sign users in. It must acquire an API access token with Microsoft Authentication Library (MSAL) and send `Authorization: Bearer <access-token>` with each DAB request. Do not send an ID token. Without an access token, the anonymous requests in sections 5 and 6 fail.

For a manual read test, acquire an API access token through an authorized client. Keep the token in a local session variable rather than in a committed file:

```powershell
# Set this variable to a token acquired for your API, not Azure Resource Manager.
$AccessToken = "<api-access-token>"

Invoke-RestMethod "$ApiUrl/api/Product?`$first=1" `
    -Headers @{ Authorization = "Bearer $AccessToken" }
```

Copy `dab-config.json` into the dedicated container build directory before running section 3 or section 7. The configuration uses only environment-variable references and contains no credentials.

## Microsoft references

- [DAB container packaging](https://learn.microsoft.com/azure/data-api-builder/tutorial-deploy-container-app-cli)
- [App Service container configuration and managed identity](https://learn.microsoft.com/azure/app-service/configure-custom-container)
- [DAB CORS configuration](https://learn.microsoft.com/azure/data-api-builder/configuration/runtime#cors-host-runtime)
- [DAB App Service authentication](https://learn.microsoft.com/azure/data-api-builder/concept/security/authenticate-easy-auth)
- [DAB deployment to App Service](https://learn.microsoft.com/azure/data-api-builder/deployment/azure-app-service)
- [DAB Microsoft Entra authentication](https://learn.microsoft.com/azure/data-api-builder/concept/security/authenticate-entra)
- [Microsoft Entra access token claims](https://learn.microsoft.com/entra/identity-platform/access-token-claims-reference)
