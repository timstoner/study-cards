# Secure, optimize, and deploy database solutions

This cheat sheet combines the four topic folders into one study reference. The examples use placeholder names. Product support, permissions, and defaults vary by SQL platform and version.

- [Data security and compliance](#data-security-and-compliance)
- [Database performance](#database-performance)
- [SQL database projects and CI/CD](#sql-database-projects-and-cicd)
- [Azure integration](#azure-integration)
- [Command-line reference](#command-line-reference)

## Data security and compliance

Source notes: [Implement data security and compliance with SQL](<Implement data security and compliance with SQL>).

### Choose a protection method

| Method | What it protects | Important limit |
| --- | --- | --- |
| TLS | Data in transit between client and server | Does not replace encryption at rest. |
| Transparent Data Encryption (TDE) | Database files and backups at rest | Authorized database queries can return plaintext. |
| Always Encrypted | Selected columns, including from the database engine | Requires a compatible client and access to keys outside the database. Secure enclaves support additional operations. |
| Column-level encryption | Selected values encrypted with SQL cryptographic functions | The database engine handles encryption and decryption. Key access and application queries need design. |
| Dynamic data masking | Result values shown to users without `UNMASK` | It is not encryption or a complete security boundary. |
| Row-level security (RLS) | Rows that a principal can read or change | A filter predicate alone does not block all unauthorized inserts. |
| Permissions and roles | Actions on schemas, objects, and other securables | Grant only the access that each role needs. |
| Auditing | Records selected database events | It detects activity. It does not prevent it. |

Always Encrypted normally keeps plaintext in the client. A secure enclave can process plaintext inside a protected region of the database engine. See [Always Encrypted](https://learn.microsoft.com/en-us/sql/relational-databases/security/encryption/always-encrypted-database-engine) and [TDE](https://learn.microsoft.com/en-us/sql/relational-databases/security/encryption/transparent-data-encryption).

### Dynamic data masking

Masking changes query results, not stored data. A user also needs `SELECT` to read a column. Grant `UNMASK` only when access to the original value is required.

| Mask | Example function | Result |
| --- | --- | --- |
| Default | `default()` | A type-specific value, such as `xxxx` for a string or `0` for a number. |
| Email | `email()` | The first letter and a fixed masked email suffix. |
| Random | `random(1, 100)` | A random numeric value in the given range. |
| Partial | `partial(2,"XXXX",2)` | Keeps a prefix and suffix with custom padding between them. |
| Date and time | `datetime("Y")` | Masks the specified date or time component, where supported. |

The following example assumes that `dbo.Customers.Email` and the `SupportRole` database role already exist:

```sql
ALTER TABLE dbo.Customers
ALTER COLUMN Email ADD MASKED WITH (FUNCTION = 'email()');

GRANT SELECT ON OBJECT::dbo.Customers TO SupportRole;
-- Grant only when the role must see the original value.
GRANT UNMASK TO SupportRole;
REVOKE UNMASK FROM SupportRole;

ALTER TABLE dbo.Customers
ALTER COLUMN Email DROP MASKED;
```

See [Dynamic data masking](https://learn.microsoft.com/en-us/sql/relational-databases/security/dynamic-data-masking).

### Row-level security and permissions

| Control | Effect |
| --- | --- |
| Filter predicate | Hides rows from `SELECT`, `UPDATE`, and `DELETE`. |
| Block predicate | Rejects an unauthorized write at the selected operation stage. |
| `GRANT` | Gives a permission. |
| `DENY` | Explicitly denies a permission. |
| `REVOKE` | Removes an explicit grant or denial. It does not guarantee denial when another grant applies. |

For tenant isolation, bind a schema-bound inline table-valued predicate function to a security policy. Use filter and block predicates where the application must restrict reads and writes. If the predicate uses `SESSION_CONTEXT`, the trusted application must set and protect the tenant context. Do not let an untrusted caller choose another tenant's identity.

The next example assumes that the schema, table, column, and user exist. It creates the `OrderReaders` role:

```sql
CREATE ROLE OrderReaders;
GRANT SELECT ON OBJECT::Sales.Orders TO OrderReaders;
ALTER ROLE OrderReaders ADD MEMBER [app-user];

SELECT * FROM sys.security_policies;
SELECT * FROM sys.security_predicates;
SELECT * FROM fn_my_permissions('Sales.Orders', 'OBJECT');
```

For Microsoft Entra authentication, create the database principal with `CREATE USER [identity-name] FROM EXTERNAL PROVIDER;`, then grant the required permissions. A managed identity avoids an application-managed password. See [Row-level security](https://learn.microsoft.com/en-us/sql/relational-databases/security/row-level-security) and [Database Engine permissions](https://learn.microsoft.com/en-us/sql/relational-databases/security/permissions-database-engine).

### Audit and endpoint security

| Need | Choice |
| --- | --- |
| Retain Azure SQL audit records | Azure Storage, with access and retention controls. |
| Search and alert on audit records | Log Analytics workspace and Azure Monitor. |
| Stream audit records | Event Hubs. |
| Call an AI endpoint | Use managed identity where supported, limit endpoint permissions, and monitor calls. |
| Expose REST, GraphQL, or MCP | Authenticate callers, authorize each entity and action, and restrict network access. |

For SQL Server Audit, create a server audit, enable it, and attach a server or database audit specification. Azure SQL auditing configuration differs from SQL Server. See [SQL Server Audit](https://learn.microsoft.com/en-us/sql/relational-databases/security/auditing/sql-server-audit-database-engine) and [Azure SQL auditing](https://learn.microsoft.com/en-us/azure/azure-sql/database/auditing-overview).

## Database performance

Source notes: [Optimize database performance](<Optimize database performance>).

### Azure SQL Database choices

| Choice              | Use when                                               | Tradeoff                                                 |
| ------------------- | ------------------------------------------------------ | -------------------------------------------------------- |
| DTU model           | A bundled resource measure is enough for the workload. | CPU, memory, and I/O are not selected separately.        |
| vCore model         | You need more control over compute and service tier.   | Size the resources for the observed workload.            |
| General Purpose     | General workloads need a cost-oriented tier.           | Remote storage has different latency from local storage. |
| Business Critical   | Low latency and high I/O performance matter.           | Higher cost than a comparable General Purpose choice.    |
| Hyperscale          | Large databases and flexible scaling matter.           | Review feature support and pricing for the workload.     |
| Provisioned compute | Demand is steady or predictable.                       | Compute runs continuously.                               |
| Serverless compute  | Demand varies and the workload fits serverless limits. | Review auto-pause eligibility and restart latency.       |

Service tiers, limits, and hardware differ by platform and region. See [Azure SQL Database purchasing models](https://learn.microsoft.com/en-us/azure/azure-sql/database/purchasing-models).

### Isolation and concurrency

A dirty read sees uncommitted changes. A nonrepeatable read sees a changed row on a later read. A phantom is a new row that matches a repeated query.

| Isolation mode | Dirty reads | Nonrepeatable reads | Phantoms | Read behavior |
| --- | --- | --- | --- | --- |
| `READ UNCOMMITTED` | Possible | Possible | Possible | Can read uncommitted changes. |
| `READ COMMITTED`, locking | No | Possible | Possible | Uses shared locks for reads. |
| `READ COMMITTED` with RCSI | No | Possible across statements | Possible across statements | Reads a committed version from the start of each statement. |
| `REPEATABLE READ` | No | No for rows read | Possible | Holds read locks until the transaction ends. |
| `SERIALIZABLE` | No | No | No | Uses range locks and can reduce concurrency. |
| `SNAPSHOT` | No | No | No | Reads a transaction-level version. Writes can encounter update conflicts. |

RCSI means `READ_COMMITTED_SNAPSHOT`. It changes how `READ COMMITTED` reads work. `SNAPSHOT` is a separate isolation level and requires `ALLOW_SNAPSHOT_ISOLATION`. Row versioning reduces ordinary reader-writer blocking, but writes and schema locks can still block. Snapshot isolation does not make every business rule serializable.

```sql
-- Run in a test database first. Database options affect other sessions.
ALTER DATABASE [ExampleDb] SET ALLOW_SNAPSHOT_ISOLATION ON;
SET TRANSACTION ISOLATION LEVEL SNAPSHOT;
BEGIN TRANSACTION;
SELECT OrderID, Status FROM dbo.Orders WHERE OrderID = 1;
COMMIT TRANSACTION;
```

Changing `READ_COMMITTED_SNAPSHOT` requires no other open connections in the database while the change completes. See [SET TRANSACTION ISOLATION LEVEL](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-transaction-isolation-level-transact-sql).

### Plans, Query Store, and waits

| Tool or signal            | Use                                                                                                        |
| ------------------------- | ---------------------------------------------------------------------------------------------------------- |
| Actual execution plan     | Compare estimated and actual rows. Look for spills, expensive lookups, and scans that read excessive rows. |
| `SET STATISTICS IO ON`    | Measure logical and physical reads for a query.                                                            |
| `SET STATISTICS TIME ON`  | Measure CPU and elapsed time.                                                                              |
| `sys.dm_exec_query_stats` | Inspect aggregate statistics for cached plans. Cache eviction removes this history.                        |
| Query Store               | Compare persisted query text, plans, runtime statistics, and supported wait statistics over time.          |
| Query Performance Insight | View top queries and resource trends for Azure SQL Database. It depends on Query Store.                    |
| Missing-index DMVs        | Find candidates. Review existing indexes, write cost, and workload before adding one.                      |

Test a change against representative parameters and data. A scan is not always wrong, and estimated operator costs are not measured elapsed time.

```sql
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
-- Run the query to investigate here.
SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;

SELECT actual_state_desc, desired_state_desc, current_storage_size_mb
FROM sys.database_query_store_options;

-- Use query and plan IDs from this database's Query Store.
EXEC sys.sp_query_store_force_plan @query_id = 42, @plan_id = 17;
EXEC sys.sp_query_store_unforce_plan @query_id = 42, @plan_id = 17;
```

Plan forcing is a temporary response to a regression. Monitor its effect and investigate the cause. See [Query Store](https://learn.microsoft.com/en-us/sql/relational-databases/performance/monitoring-performance-by-using-the-query-store).

### Blocking and deadlocks

Blocking occurs when one session waits for another session's lock. A deadlock is a cycle of waits. SQL Server selects a victim and rolls back its transaction.

```sql
SELECT session_id, blocking_session_id, wait_type, wait_time, wait_resource
FROM sys.dm_exec_requests
WHERE blocking_session_id <> 0;
```

This query lists blocked requests, not every head blocker. A negative blocking-session ID has a special meaning, not a session ID. Follow positive IDs to find the head blocker and its open transaction.

Keep transactions short, index access paths, and access objects in a consistent order. Capture a deadlock graph with Extended Events. Retry error `1205` at the transaction boundary with a bounded delay, when the operation is safe to retry. Do not terminate a session without assessing rollback and business impact. See [Deadlocks guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-deadlocks-guide).

## SQL database projects and CI/CD

Source notes: [Implement CI/CD by using SQL database projects](<Implement CICD by using SQL database projects>).

A database project declares the desired schema. A build produces a `.dacpac`, a deployment package that contains the database model. CI/CD means continuous integration and continuous delivery or deployment.

| Item | Purpose |
| --- | --- |
| `.sqlproj` | Sets the target platform and project build configuration. |
| `.dacpac` | Carries the built database model to deployment. |
| Predeployment script | Runs before the schema deployment plan. |
| Post-deployment script | Runs after the schema deployment plan, for example to maintain reference data. |
| Publish profile | Stores reusable deployment properties. Keep secrets elsewhere. |
| Schema comparison | Shows differences between a project, package, or live database. |
| Schema drift | A live database differs from its expected schema. Investigate before deployment. |

Make reference-data scripts safe to run again. Test them with existing and missing data. Review deletes, constraints, and locking before deployment. Use SQLCMD `:r` includes in a predeployment or post-deployment script to combine related files.

The deployment plan is calculated before the predeployment script runs. Schema changes in that script can invalidate the plan. See [Predeployment and post-deployment scripts](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/concepts/pre-post-deployment-scripts?view=sql-server-ver17).

| Pipeline stage | Action |
| --- | --- |
| Source control | Use a feature branch, pull request, and review. Resolve conflicts in object definitions. |
| Build | Build the project for its target platform and retain the `.dacpac`. |
| Test | Run unit and integration tests against an isolated test database. Include negative permission and constraint tests. |
| Preview | Compare the package with the target. Review the generated script or report for data loss and drift. |
| Deploy | Promote the same approved artifact through environments. Use scoped identity and environment approvals. |
| Observe | Run smoke tests and monitor the deployment. Prepare a recovery plan because a schema rollback can lose data. |

See [SQL database projects](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/sql-database-projects) and [SqlPackage](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage).

SDK-style SQL projects that contain SQLCLR objects require .NET Framework for the build. The cross-platform .NET build guidance does not apply to those projects. See [Original projects and SDK-style projects](https://learn.microsoft.com/en-us/sql/tools/sql-database-projects/sql-database-projects?view=sql-server-ver17#original-projects-vs-sdk-style-projects).

Azure sign-in does not grant SQL database permissions. Grant the deployment identity the required database permissions separately.

## Azure integration

Source notes: [Integrate SQL solutions with Azure services](<Integrate SQL solutions with Azure services>).

### Data API builder

Data API builder (DAB) exposes selected database objects as APIs. A configuration file defines the data source, runtime, entities, and permissions.

| Item | Use |
| --- | --- |
| Table entity | Expose permitted read or write operations for a table. |
| View entity | Expose a view. Supply key fields and grant only intended actions. |
| Stored procedure entity | Expose an approved operation with `execute` permission. |
| REST | Resource paths and HTTP methods. |
| GraphQL | Client-selected fields and configured relationships. |
| MCP | A protocol that exposes configured tools to compatible AI clients. Availability depends on DAB version. |
| Hosting | Host DAB in Azure Container Apps or App Service. |

Use environment variables for connection strings. Configure authentication and entity permissions separately. Restrict fields, actions, origins, and network access. Do not use anonymous access for sensitive data. Caching can return stale data until its configured lifetime expires.

Static Web Apps Database Connections retired November 30, 2025. Do not use that retired feature to host a new DAB integration. See [Static Web Apps database connections](https://learn.microsoft.com/en-us/azure/static-web-apps/database-overview).

### Change capture

| Method | Captures | Typical use | Important limit |
| --- | --- | --- | --- |
| Change Data Capture (CDC) | Change records and column values in change tables. | Historical changes and downstream synchronization. | Retention and supported features vary by platform. |
| Change Tracking | Keys and change metadata, not historical row values. | Lightweight synchronization and Azure Functions SQL triggers. | Poll and read current data before retention removes metadata. |
| Change Event Streaming (CES) | Change events sent to Event Hubs or Fabric Eventstream. | Near-real-time downstream processing. | Preview feature. Cannot coexist with CDC in the same database. |

The Azure Functions SQL trigger polls Change Tracking and can combine multiple changes to one row. It is not a full event history. CDC is also retention-limited and is not a substitute for a complete audit policy.

```sql
-- Run against ExampleDb. Enable Change Tracking on a table with a primary key.
ALTER DATABASE [ExampleDb]
SET CHANGE_TRACKING = ON (CHANGE_RETENTION = 2 DAYS, AUTO_CLEANUP = ON);

ALTER TABLE dbo.Orders ENABLE CHANGE_TRACKING;

-- CDC is a separate feature. Enable it at both database and table level.
EXEC sys.sp_cdc_enable_db;
EXEC sys.sp_cdc_enable_table
    @source_schema = N'dbo',
    @source_name = N'Orders',
    @role_name = NULL;
```

The CDC example does not restrict change-table access with a gating role. Choose a role and permissions that fit the application.

For CES, use the current `change_event_stream` procedures in the product documentation. The older `event_stream` procedures are deprecated.

The new objects require SQL Server 2025 CU8 or later on Windows. Azure SQL Managed Instance requires the SQL Server 2025 or Always-up-to-date update policy. Azure SQL Database and Fabric SQL database also support CES. Change Tracking can coexist with CES. See [Azure SQL trigger](https://learn.microsoft.com/en-us/azure/azure-functions/functions-bindings-azure-sql-trigger) and [Configure change event streaming](https://learn.microsoft.com/en-us/sql/relational-databases/track-changes/change-event-streaming/configure?view=sql-server-ver17).

### Monitoring

| Signal | Question |
| --- | --- |
| Azure Monitor metrics | Is CPU, data I/O, storage, or connection usage near a limit? |
| Log Analytics | What do database, audit, and application logs show? |
| Application Insights | Which API requests or dependencies are slow or failing? |
| Distributed traces | Which request connects the API call to its dependencies? |
| Alerts | Did an error rate, latency, or resource metric cross its threshold? |

Set alerts against workload baselines. Protect logs because they can contain sensitive data. Use Query Store to investigate the SQL behind a slow request.

## Command-line reference

The examples use PowerShell on a workstation or pipeline agent. Install the relevant tools first. Replace example paths, names, and connection information for your environment. Do not put passwords in command history or source control.

### Git and SQL project

| Command | Purpose |
| --- | --- |
| `git status --short` | List local changes. |
| `git switch -c feature/add-column` | Create and switch to a feature branch. |
| `git diff` | Review unstaged changes. |
| `git add .` | Stage changes in the current directory and below. Review first. |
| `git commit -m "Add column"` | Commit staged changes. |
| `git push -u origin feature/add-column` | Push the branch and set its upstream. |
| `dotnet build .\MyDatabaseProject.sqlproj` | Build an SDK-style project and produce a `.dacpac`. |
| `dacpacverify .\before.dacpac .\after.dacpac` | Compare two packages, including deployment scripts and SQLCMD variables. |

`dotnet new sqlproj -n MyDatabaseProject` creates a project when the SQL project template is installed. See [Build a database project](https://learn.microsoft.com/en-us/sql/tools/visual-studio-code-extensions/sql-database-projects/build-database-project-from-command-line).

### SqlPackage

Set `$targetConnection` to a connection string that uses an appropriate secure authentication method. Set `$dacpac` to the artifact produced by the build. The target database must be reachable and the identity must have the needed permissions.

```powershell
$dacpac = '.\bin\Debug\MyDatabaseProject.dacpac'
$targetConnection = 'Server=example.database.windows.net;Database=ExampleDb;Authentication=Active Directory Default'

# Preview the changes without applying them.
sqlpackage /Action:Script "/SourceFile:$dacpac" "/TargetConnectionString:$targetConnection" /OutputPath:deploy.sql
sqlpackage /Action:DeployReport "/SourceFile:$dacpac" "/TargetConnectionString:$targetConnection" /OutputPath:deploy-report.xml

# Publish changes after review and approval.
sqlpackage /Action:Publish "/SourceFile:$dacpac" "/TargetConnectionString:$targetConnection"
```

| Action | Purpose |
| --- | --- |
| `Extract` | Create a `.dacpac` from a live database. |
| `Script` | Generate a deployment script without applying it. |
| `DeployReport` | Generate an XML report of proposed deployment changes. |
| `Publish` | Apply the deployment plan to the target database. |
| `DriftReport` | Report changes since a database was last registered as a data-tier application. |
| `Export` / `Import` | Export a `.bacpac` with schema and data, or import it into a new database. |

Review the generated script again if the target or deployment properties change. A publish can alter data or remove objects, depending on the plan and properties. See [SqlPackage deployment actions](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage#deployments).

### Data API builder CLI

These commands use a local development configuration. The database and `dbo.Products` table must already exist. Set the `DATABASE_CONNECTION_STRING` environment variable separately, and do not commit its value.

```powershell
dab init --database-type mssql --connection-string "@env('DATABASE_CONNECTION_STRING')" --host-mode development
dab add Product --source dbo.Products --permissions "anonymous:read"
dab start
```

The example grants anonymous read access and is only for non-sensitive local test data. `dab init` overwrites an existing target configuration file. Before production, configure an authentication provider and least-privilege entity permissions. See [dab init](https://learn.microsoft.com/en-us/azure/data-api-builder/command-line/dab-init) and [dab add](https://learn.microsoft.com/en-us/azure/data-api-builder/command-line/dab-add).

### Azure CLI

Sign in to the intended Azure account and select the subscription before you manage resources. The following commands show the purpose of each command group. Use `--help` to see the required arguments for the installed CLI and extensions.

| Command | Purpose |
| --- | --- |
| `az login` | Sign in interactively. Use a supported workload identity in automation. |
| `az account show` | Show the active subscription. |
| `az account set --subscription "<subscription-id>"` | Select the subscription for later commands. |
| `az containerapp create --help` | Review arguments for creating a Container Apps deployment. |
| `az webapp create --help` | Review arguments for creating an App Service web app. |
| `az webapp config appsettings set --help` | Review arguments for setting App Service configuration. |
| `az monitor metrics alert create --help` | Review arguments for creating a metric alert. |

Use Key Vault references or managed identity for secrets. Do not pass secret values in commands that can be retained in shell history or deployment logs.
