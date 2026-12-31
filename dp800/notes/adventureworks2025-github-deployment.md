# AdventureWorks2025 GitHub deployment

## Goal

This lab uses one GitHub repository for an AdventureWorks2025 SQL database
project and a Data API builder (DAB) configuration. A pull request builds
the database project and checks the DAB configuration. After a merge to
`main`, GitHub Actions builds again, publishes the DACPAC to Azure SQL
Database, and deploys DAB to an App Service slot.

A DACPAC is a package that describes a database schema. SqlPackage compares
that schema with the target database and applies changes. The example
deploys to a lab database, not production.

Complete the [DAB slot setup](data-api-builder-azure-app-service-slot.md)
first. It configures Entra authentication for API users and managed identity
access from the slot to Azure SQL.

## Important safety limits

The workflow publishes both components after any change to the SQL project,
the DAB folder, or the workflow itself. A DAB-only change also runs the
DACPAC publish. SQL pre-deployment and post-deployment scripts can run again
even when the schema did not change.

The publish properties below do not guarantee that data is safe. Schema
changes, scripts, and target drift can still cause damage. Use a disposable
database, inspect the deployment script, and confirm a tested backup before
enabling automatic deployment. Do not merge another lab change until the
previous deployment finishes.

The SQL and DAB deployments are not one transaction. If SQL succeeds and DAB
fails, the database remains changed. Design schema changes so that the old
and new API configurations both work during deployment.

## Existing project and Azure compatibility

This repository already contains:

```text
dp800\labs\AdventureWorks2025\AdventureWorks2025.sqlproj
```

The project uses `Microsoft.Build.Sql` version `2.3.0`. Its current target is
SQL Server 2025, not Azure SQL Database. A build for Azure SQL Database
currently fails because `Storage\test.sql` adds a filegroup, which Azure SQL
Database does not support.

Before enabling the workflow, review that file and the rest of the extracted
schema. Remove or exclude SQL Server-only objects from the Azure build only
after deciding how to manage them. Resolve any further build errors. Do not
force an incompatible DACPAC into Azure SQL.

The workflow overrides the build target to Azure SQL Database without
changing the project's SQL Server target:

```powershell
dotnet build '.\dp800\labs\AdventureWorks2025\AdventureWorks2025.sqlproj' --configuration Release /p:DSP=Microsoft.Data.Tools.Schema.Sql.SqlAzureV12DatabaseSchemaProvider
```

The build must succeed before a deployment can run. A SQL project contains
object definitions. Review the project against the target database before
the first publish. An extracted schema is not automatically a safe
deployment baseline, and a DACPAC is not a data backup.

If you need to create a different project from a database, use the SQL
Database Projects extension or [SqlPackage Extract](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage-extract).
Extract the schema into a new folder. Review users, permissions, scripts,
and database-specific objects before adding the project to Git.

## Prepare the DAB files

Create this folder in the same repository:

```text
dp800\labs\DAB\azure-slot\
    dab-config.json
    startup.sh
```

Copy the reviewed, passwordless Entra configuration from the slot lab to
`dab-config.json`. Use the intended Azure SQL server and database in its
managed identity connection string. Do not copy a SQL password, token, or
local Windows connection string into Git.

The existing `dp800\labs\DAB\dab-config.json` and its container deployment
guide are separate from this code-based slot example. Do not assume that
their permissions or hosting configuration match this lab.

Use the slot lab's `startup.sh`:

```sh
#!/bin/sh
set -eu
exec dotnet ./dab/Microsoft.DataApiBuilder.dll start --config ./dab-config.json
```

Save it with LF line endings. The workflow packages DAB `2.0.9` with these
files. It deploys the complete ZIP package, not only the configuration file.

## Create the GitHub environment

In the repository, open **Settings** > **Environments** and create
`azure-lab`. Restrict its deployment branches to `main`. Configure required
reviewers if you want a manual approval before each deployment. Without
required reviewers, a successful merge deploys automatically.

Under the environment, add these secrets:

| Secret | Value |
|---|---|
| `AZURE_CLIENT_ID` | Client ID of the GitHub deployment app registration |
| `AZURE_TENANT_ID` | Entra tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |

Add these environment variables:

| Variable | Value |
|---|---|
| `SQL_SERVER` | Azure SQL server name without `.database.windows.net` |
| `SQL_DATABASE` | Existing lab database name |
| `APP_RESOURCE_GROUP` | Resource group that contains the App Service |
| `APP_NAME` | App Service name |
| `APP_SLOT` | Existing slot name |

These are GitHub environment settings. They do not put a SQL password in the
repository or DAB configuration.

## Let GitHub sign in to Azure

Create a separate single-tenant Entra app registration and service principal
for deployment. Do not reuse the API registration or the slot identity.
Add a federated credential for GitHub Actions that trusts this repository
and the `azure-lab` environment. Use the audience
`api://AzureADTokenExchange`.

The credential subject must match the subject emitted by your repository.
For repositories with the older name-based format, the environment subject
is `repo:<owner>/<repository>:environment:azure-lab`. Newer repositories can
use an immutable subject that includes owner and repository IDs. Follow the
[GitHub OIDC guide](https://docs.github.com/en/actions/how-tos/secure-your-work/security-harden-deployments/oidc-in-azure)
for the format that applies to your repository.

Grant the deployment identity Azure permissions to deploy and restart the
specific App Service slot. A suitable scoped role is `Website Contributor`.
Prefer a custom role when you need narrower permissions. This Azure role does
not grant access inside Azure SQL.

Connect to the lab database with an authorized Entra administrator. Replace
the placeholder with the deployment app's exact service principal name:

```sql
CREATE USER [<github-deployment-app-name>] FROM EXTERNAL PROVIDER;
ALTER ROLE [db_owner] ADD MEMBER [<github-deployment-app-name>];
```

Microsoft documents `db_owner` as the required permission for SqlPackage
publish to an existing database. It is powerful. Grant it only on a
disposable lab database, and restrict who can change and run the workflow.
The slot's separate identity still needs its own table `SELECT` grant.

## Plan runner network access

The deployment runner must reach Azure SQL and the App Service deployment
endpoint. GitHub-hosted runner IP addresses can change. They cannot reach an
Azure SQL private endpoint without an appropriate network connection.

Use a secured runner with a controlled network path when the database uses a
private endpoint. Do not run untrusted pull request code on a persistent
self-hosted runner. An isolated ephemeral runner is safer. The sample below
uses GitHub-hosted Windows runners, so its SQL network path must be
configured separately.

Do not enable broad Azure SQL access or create firewall rules automatically
without reviewing the exposure. If the deployment endpoint has access
restrictions or a private endpoint, the runner must also reach it.

## Review the first database deployment

Before enabling automatic deployment, build the Azure-targeted project and
use SqlPackage's `Script` action against the actual lab target. Authenticate
with an approved Entra identity and use the same publish properties shown in
the workflow. Review the generated SQL, including pre-deployment and
post-deployment scripts, database users, and changes to existing objects.

`DropObjectsNotInSource=False` does not prevent every destructive change.
`BlockOnPossibleDataLoss=True` does not detect every possible data loss.
`ScriptDatabaseOptions=False` avoids changing database options through the
model, but does not stop scripts from changing them.

The review is a point-in-time comparison. The target database can change
before the workflow publishes. Use a separate approval and deployment-plan
review process for databases that are not disposable labs.

## Add the workflow

After the Azure-targeted build and first deployment review succeed, create
`.github\workflows\adventureworks-lab.yml` in the repository. This example
uses GitHub-hosted Windows runners and pins actions to commit IDs.

```yaml
name: AdventureWorks lab

on:
  pull_request:
    branches: [main]
  push:
    branches: [main]
    paths:
      - 'dp800/labs/AdventureWorks2025/**'
      - 'dp800/labs/DAB/azure-slot/**'
      - '.github/workflows/adventureworks-lab.yml'

permissions:
  contents: read

jobs:
  build:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@11d5960a326750d5838078e36cf38b85af677262
      - uses: actions/setup-dotnet@67a3573c9a986a3f9c594539f4ab511d57bb3ce9
        with:
          dotnet-version: |
            8.0.x
            10.0.x

      - name: Build Azure SQL DACPAC
        shell: pwsh
        run: |
          $ErrorActionPreference = 'Stop'
          dotnet build 'dp800\labs\AdventureWorks2025\AdventureWorks2025.sqlproj' --configuration Release --output "$env:RUNNER_TEMP\dacpac" /p:DSP=Microsoft.Data.Tools.Schema.Sql.SqlAzureV12DatabaseSchemaProvider
          if ($LASTEXITCODE -ne 0) { throw 'SQL build failed.' }
          if (-not (Test-Path "$env:RUNNER_TEMP\dacpac\AdventureWorks2025.dacpac")) { throw 'DACPAC not found.' }

      - name: Check DAB configuration
        shell: pwsh
        run: |
          $ErrorActionPreference = 'Stop'
          $dir = 'dp800\labs\DAB\azure-slot'
          $cfg = Get-Content -Raw "$dir\dab-config.json" | ConvertFrom-Json
          $runtime = $cfg.runtime
          $auth = $runtime.host.authentication
          if ($auth.provider -notin @('EntraID', 'AzureAD')) { throw 'Entra provider required.' }
          if (-not $auth.jwt.audience -or -not $auth.jwt.issuer) { throw 'JWT audience and issuer required.' }
          if ($runtime.host.mode -ne 'production') { throw 'Production mode required.' }
          if ($runtime.rest.enabled -ne $true -or $runtime.graphql.enabled -ne $false -or $runtime.mcp.enabled -ne $false) { throw 'Only REST must be enabled.' }
          $connection = $cfg.'data-source'.'connection-string'
          if ($connection -notmatch 'Authentication\s*=\s*Active Directory Managed Identity') { throw 'Managed identity required.' }
          if ($connection -match '(?i)(^|;)\s*(password|pwd)\s*=') { throw 'Password found in connection string.' }
          $targets = @($cfg.entities.PSObject.Properties.Value) + @($cfg.autoentities.PSObject.Properties.Value)
          $targets = @($targets | Where-Object { $null -ne $_ })
          if ($targets.Count -eq 0) { throw 'No entities or automatic patterns found.' }
          foreach ($target in $targets) {
            if (-not $target.permissions) { throw 'Entity permissions are missing.' }
            foreach ($permission in $target.permissions) {
              if ($permission.role -ne 'sample_reader') { throw 'Unexpected entity role.' }
              if (-not $permission.actions) { throw 'Entity actions are missing.' }
              foreach ($action in $permission.actions) {
                $name = if ($action -is [string]) { $action } else { $action.action }
                if ($name -ne 'read') { throw 'Only read permission is allowed.' }
              }
            }
          }
          $bytes = [System.IO.File]::ReadAllBytes((Resolve-Path "$dir\startup.sh"))
          if ($bytes -contains 13) { throw 'startup.sh must use LF line endings.' }

      - name: Package DAB
        shell: pwsh
        run: |
          $ErrorActionPreference = 'Stop'
          dotnet tool install Microsoft.DataApiBuilder --tool-path "$env:RUNNER_TEMP\dab-tool" --version 2.0.9
          if ($LASTEXITCODE -ne 0) { throw 'DAB installation failed.' }
          $packages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
          $payload = Join-Path $packages 'microsoft.dataapibuilder\2.0.9\tools\net8.0\any'
          if (-not (Test-Path (Join-Path $payload 'Microsoft.DataApiBuilder.dll'))) { throw 'DAB payload missing.' }
          $app = "$env:RUNNER_TEMP\dab-app"
          New-Item -ItemType Directory -Path "$app\dab" -Force | Out-Null
          Copy-Item 'dp800\labs\DAB\azure-slot\dab-config.json', 'dp800\labs\DAB\azure-slot\startup.sh' -Destination $app
          Copy-Item (Join-Path $payload '*') -Destination "$app\dab" -Recurse
          tar.exe -a -c -f "$env:RUNNER_TEMP\dab.zip" -C $app dab-config.json startup.sh dab
          if ($LASTEXITCODE -ne 0) { throw 'DAB ZIP creation failed.' }
          tar.exe -tf "$env:RUNNER_TEMP\dab.zip"
          if ($LASTEXITCODE -ne 0) { throw 'DAB ZIP inspection failed.' }

      - uses: actions/upload-artifact@ea165f8d65b6e75b540449e92b4886f43607fa02
        with:
          name: lab-packages
          path: |
            ${{ runner.temp }}\dacpac\AdventureWorks2025.dacpac
            ${{ runner.temp }}\dab.zip
          if-no-files-found: error
          retention-days: 7

  deploy:
    if: github.event_name == 'push' && github.ref == 'refs/heads/main'
    needs: build
    runs-on: windows-latest
    environment: azure-lab
    concurrency:
      group: adventureworks-lab-deploy
      queue: max
    permissions:
      contents: read
      id-token: write
    steps:
      - uses: actions/download-artifact@d3f86a106a0bac45b974a628896c90dbdf5c8093
        with:
          name: lab-packages
          path: packages
      - uses: actions/setup-dotnet@67a3573c9a986a3f9c594539f4ab511d57bb3ce9
        with:
          dotnet-version: 10.0.x
      - uses: azure/login@814a0cba87cc67bdd2c5cb469183f1dbdad0e045
        with:
          client-id: ${{ secrets.AZURE_CLIENT_ID }}
          tenant-id: ${{ secrets.AZURE_TENANT_ID }}
          subscription-id: ${{ secrets.AZURE_SUBSCRIPTION_ID }}
      - name: Publish DACPAC
        shell: pwsh
        env:
          SQL_SERVER: ${{ vars.SQL_SERVER }}
          SQL_DATABASE: ${{ vars.SQL_DATABASE }}
        run: |
          $ErrorActionPreference = 'Stop'
          if (-not $env:SQL_SERVER -or -not $env:SQL_DATABASE) { throw 'SQL environment variables are missing.' }
          dotnet tool install Microsoft.SqlPackage --tool-path "$env:RUNNER_TEMP\sqlpackage" --version 170.6.60
          if ($LASTEXITCODE -ne 0) { throw 'SqlPackage installation failed.' }
          $connection = "Server=tcp:$($env:SQL_SERVER).database.windows.net,1433;Initial Catalog=$($env:SQL_DATABASE);Authentication=Active Directory Default;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
          & "$env:RUNNER_TEMP\sqlpackage\sqlpackage.exe" /Action:Publish "/SourceFile:packages\dacpac\AdventureWorks2025.dacpac" "/TargetConnectionString:$connection" /p:DropObjectsNotInSource=False /p:BlockOnPossibleDataLoss=True /p:ScriptDatabaseOptions=False /p:AllowIncompatiblePlatform=False
          if ($LASTEXITCODE -ne 0) { throw 'DACPAC publish failed.' }
      - name: Deploy DAB to slot
        shell: pwsh
        env:
          APP_RESOURCE_GROUP: ${{ vars.APP_RESOURCE_GROUP }}
          APP_NAME: ${{ vars.APP_NAME }}
          APP_SLOT: ${{ vars.APP_SLOT }}
        run: |
          $ErrorActionPreference = 'Stop'
          if (-not $env:APP_RESOURCE_GROUP -or -not $env:APP_NAME -or -not $env:APP_SLOT) { throw 'App Service environment variables are missing.' }
          az webapp deploy --resource-group $env:APP_RESOURCE_GROUP --name $env:APP_NAME --slot $env:APP_SLOT --src-path 'packages\dab.zip' --type zip --clean true --restart false --timeout 600000
          if ($LASTEXITCODE -ne 0) { throw 'DAB deployment failed.' }
          az webapp restart --resource-group $env:APP_RESOURCE_GROUP --name $env:APP_NAME --slot $env:APP_SLOT
          if ($LASTEXITCODE -ne 0) { throw 'Slot restart failed.' }
```

The build job uploads both packages from the same commit. The deploy job
downloads those packages from the same workflow run. A failed SQL publish
stops the DAB deployment.

`Active Directory Default` uses the Azure CLI sign-in from `azure/login` on
the runner. It is separate from the DAB slot's managed identity. The
connection string contains no password.

GitHub queues deployment jobs, but queue order is not a guarantee of merge
order. Wait for one deployment to finish before merging another lab change.
Keep the environment protected so that only trusted changes can deploy.

## What the pull request checks

The SQL build checks syntax and object references for the Azure SQL target.
The DAB step checks JSON parsing and the selected authentication and
permission rules. It does not validate the full DAB schema, connect to SQL,
or prove that the configured entities and columns exist.

The PR job has no Azure deployment login. Fork pull requests do not receive
the deployment environment's secrets. Review changes to the workflow and
configuration as code. Require the `build` check and a pull request review
in the `main` branch protection rules.

For stronger validation, add an isolated test database and run DAB validation
and API integration tests against it. Do not give an untrusted pull request
access to the lab database, deployment identity, or persistent runner.

## Make and verify a change

1. Create a branch.
2. Edit the existing SQL object definition in the SQL project.
3. If the API needs a change, edit the reviewed DAB configuration.
4. Open a pull request to `main` and review the build results and diff.
5. After review, merge the pull request.
6. In GitHub Actions, make sure that the deployment job succeeds.
7. Test the slot with the authenticated and unauthenticated requests in the
   slot lab. Inspect the database change with an authorized SQL connection.

This workflow deploys to the slot. It does not swap the slot into
production. A successful deployment job alone does not prove that the API
works or that unauthenticated access is denied.

## Sources

- [SQL database projects](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/sql-database-projects)
- [SQL project target platforms](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/concepts/target-platform)
- [SqlPackage Publish](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage-publish)
- [SqlPackage Script](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage-script)
- [Deploy DAB to Azure App Service](https://learn.microsoft.com/en-us/azure/data-api-builder/deployment/azure-app-service)
- [Azure login with GitHub OpenID Connect](https://learn.microsoft.com/en-us/azure/developer/github/connect-from-azure-openid-connect)
- [GitHub Actions environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)
- [GitHub Actions concurrency](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/control-workflow-concurrency)
