# DP-800 Mock Exam 01

This unofficial exam contains 40 original questions. It covers only the two skill areas below.

| Skill area | Questions |
| --- | ---: |
| Design and develop database solutions | 20 |
| Secure, optimize, and deploy database solutions | 20 |

The [Microsoft study guide](https://learn.microsoft.com/en-us/credentials/certifications/resources/study-guides/dp-800) displays the English outline effective January 14, 2027. Its change log lists no changes in either area tested here. Microsoft gives both areas the same weight range. This mock splits them evenly because it leaves out the third area.

Review and change any answer before you submit. Each question earns one point only if your answer is complete and correct. A multi-select answer must include every correct choice and no extras. Skipped and incorrect answers earn zero points. This is a practice score, not a Microsoft exam score.

Submit your answers in chat. Use `number:letter` for one choice, `number:letter,letter` for two, or `number:skip`. Separate answers with semicolons or new lines. Omitted questions count as unanswered. The answer key stays out of this file.

## Design and develop database solutions

### Case study: Harbor Freight Desk (questions 1–7)

Harbor Freight Desk runs SQL Server 2022 at database compatibility level 160. It stores shipments, supplier records, and scan events. The warehouse team also queries a separate reporting database on the same SQL Server version. Use the requirements in each question independently.

### 1

The team wants SQL Server to keep old versions of shipment rows automatically after updates and deletes. Dispatchers need to see the status, carrier, and destination as they were at a specific UTC time. They must be able to query the current shipment table by name without writing a history join.

Select one answer.

- A. Enable Change Tracking and pass the requested time to `CHANGETABLE`.
- B. Make the table system-versioned and query it with `FOR SYSTEM_TIME AS OF`.
- C. Enable change data capture and query the current table with a time filter.
- D. Add a `rowversion` column and keep the latest value for each shipment.

### 2

Suppliers have `PartnerId`, `ExternalCode`, and `IsActive` columns. All three are non-nullable. A partner can reuse a code after it deactivates the old row. It cannot have two active rows with the same code. Different partners can use the same code.

Select one answer.

- A. Add a `UNIQUE` constraint on `(PartnerId, ExternalCode, IsActive)`.
- B. Create a unique filtered index on `ExternalCode` where `IsActive = 1`.
- C. Create a nonunique filtered index on `(PartnerId, ExternalCode)` where `IsActive = 1`.
- D. Create a unique filtered index on `(PartnerId, ExternalCode)` where `IsActive = 1`.

### 3

An inspection table must store a whole-number score from 0 through 10. Clients must provide a score. The team wants a column definition and a declarative range rule, with no default or trigger.

Which two elements meet the requirements together? Select two answers.

- A. Define `Score` as `tinyint NOT NULL`.
- B. Define `Score` as `tinyint NULL`.
- C. Add `CHECK (Score BETWEEN 0 AND 10)`.
- D. Add `CHECK (Score BETWEEN 1 AND 10)`.
- E. Add `DEFAULT (0)` so omitted scores become zero.

### 4

Two tables hold inbound and outbound shipments. A new shipment in either table must draw a reference number from the same series. Tables must remain separate, and gaps are acceptable. The application cannot allocate the numbers itself.

Select one answer.

- A. Use one noncycling sequence and set both column defaults to use `NEXT VALUE FOR` that sequence.
- B. Use two identity columns with the same seed and increment, one in each table.
- C. Use one sequence per table with the same start value and increment.
- D. Use `ROW_NUMBER()` in a view that combines the two tables.

### 5

A 600-million-row fact table receives large nightly batches. Most queries scan wide date ranges but aggregate only a few columns. The fact table does not need point lookups. The team wants column-based storage as the table's primary layout.

Select one answer.

- A. Define a clustered rowstore index on the most frequently scanned date.
- B. Keep a clustered rowstore index and add a covering nonclustered rowstore index.
- C. Define a clustered columnstore index on the fact table.
- D. Keep a heap and add a nonclustered columnstore index for the report columns.

### 6

Each scan event stores valid JSON in `Payload nvarchar(max)`. The tracking code at `$.trackingCode` is at most 32 characters. The team can change the lookup query, but it cannot change the payload type or duplicate the value in application code. It needs a conventional index on the extracted value.

Which two actions meet the requirements? Select two answers.

- A. Create a clustered index directly on the `Payload` column.
- B. Add a computed column that casts `JSON_VALUE(Payload, '$.trackingCode')` to `nvarchar(32)`.
- C. Create a SQL Server JSON index directly on `Payload` without changing the table's data type.
- D. Create a nonclustered index on the computed column and filter on that column.
- E. Put the expression in an ordinary view and add a nonclustered index to the view without any other changes.

### 7

The team partitions scan events by a `date` column. The partition boundaries include `'20270101'` and `'20270201'`. A row dated January 1 must land with the rest of January, and February 1 must land in the next partition.

Select one answer.

- A. Use `RANGE LEFT` and keep the first day of each month as the boundary.
- B. Use `RANGE RIGHT` and keep the first day of each month as the boundary.
- C. Use `RANGE RIGHT` and move each boundary to the last day of the previous month.
- D. Use `RANGE LEFT` and sort the partitioned index in descending date order.

### 8

On SQL Server 2022, a reporting team needs a reusable SQL object that accepts a warehouse ID. Callers must be able to join its result to a table in the same `SELECT`. The implementation must return a single query without filling a return table variable.

Select one answer.

- A. Create a stored procedure that accepts the warehouse ID and emits a result set.
- B. Create a multi-statement table-valued function that inserts rows into a return table variable.
- C. Create a view whose definition accepts the warehouse ID as a parameter.
- D. Create an inline table-valued function with the warehouse ID as a parameter.

### 9

An `AFTER INSERT` trigger updates `OrderHeader.Total` when rows enter `OrderLine`. Both columns used for totals are non-nullable. One `INSERT` can add several lines for one order or add lines for several orders. The trigger must add the new amounts and leave unrelated orders alone.

Select one answer.

- A. Group `inserted` by `OrderId`, sum the line amounts, and update matching order headers.
- B. Read one order ID and amount from `inserted` into scalar variables and update that order header.
- C. Join headers directly to `inserted` by `OrderId` and add a single joined line amount in the `SET` clause.
- D. Sum all amounts in `inserted` once and add that amount to every affected order header.

### 10

A legacy report uses `SELECT AccountId, DisplayName FROM reporting.vAccounts`. A migration moves these values into differently named columns in two tables. The report must keep the same query. It must not get direct permissions on the new tables. The view and tables have the same owner.

Select one answer.

- A. Point a synonym at one of the new tables and keep the original column names in the report.
- B. Replace the view with a stored procedure that joins both tables.
- C. Alter the view to join the tables and return the original column names.
- D. Grant the report role `SELECT` on both tables and remove the view.

### 11

An existing T-SQL caller must capture a `bigint` batch ID from a stored procedure into its local variable. The ID can exceed the `int` range. The procedure must not return a result set.

Which two changes are required? Select two answers.

- A. Declare `@BatchId bigint OUTPUT` in the procedure.
- B. Return the batch ID with the procedure's `RETURN` statement.
- C. Use `SELECT @BatchId` as the last statement in the procedure.
- D. Pass the caller's `bigint` variable to `EXEC` without `OUTPUT`.
- E. Pass the caller's `bigint` variable to `EXEC` with `OUTPUT`.

### 12

`Delivery` has a unique `DeliveryId`, a `RouteId`, and a non-nullable `DeliveredAt`. A report needs one latest row per route. On a timestamp tie, it must choose the larger `DeliveryId`.

Select one answer.

- A. Use `RANK() OVER (PARTITION BY RouteId ORDER BY DeliveredAt DESC)` and keep rank 1.
- B. Use `ROW_NUMBER() OVER (PARTITION BY RouteId ORDER BY DeliveredAt DESC, DeliveryId DESC)` and keep row 1.
- C. Use `ROW_NUMBER() OVER (ORDER BY DeliveredAt DESC, DeliveryId DESC)` and keep row 1.
- D. Use `ROW_NUMBER() OVER (PARTITION BY RouteId ORDER BY DeliveryId DESC, DeliveredAt DESC)` and keep row 1.

### 13

`Sale` has `StoreId`, `SaleDate`, `SaleId`, and `Amount`. `SaleId` is unique. The report needs a running total for each store. Process earlier dates first. Process same-day sales in ascending `SaleId` order, and show each sale's subtotal immediately after that sale.

Select one answer.

- A. `SUM(Amount) OVER (PARTITION BY StoreId ORDER BY SaleDate)`
- B. `SUM(Amount) OVER (PARTITION BY StoreId, SaleDate ORDER BY SaleId ROWS UNBOUNDED PRECEDING)`
- C. `SUM(Amount) OVER (ORDER BY SaleDate, SaleId ROWS UNBOUNDED PRECEDING)`
- D. `SUM(Amount) OVER (PARTITION BY StoreId ORDER BY SaleDate, SaleId ROWS UNBOUNDED PRECEDING)`

### 14

In SQL Server 2022 at compatibility level 160, `@payload` contains `{"lines":[{"sku":"K17","qty":2},{"sku":"T04","qty":5}]}`. A load needs one row per line with columns named `Sku` and `Quantity`, typed as `nvarchar(20)` and `int`. It must handle arrays of any length.

Select one answer.

- A. Use `OPENJSON(@payload, '$.lines') WITH (Sku nvarchar(20) '$.sku', Quantity int '$.qty')`.
- B. Use `OPENJSON(@payload) WITH (Sku nvarchar(20) '$.sku', Quantity int '$.qty')`.
- C. Use `JSON_VALUE` against `$.lines[0].sku` and `$.lines[0].qty`.
- D. Use `OPENJSON(@payload, '$.lines')` without a schema and insert its default columns directly.

### 15

`Customer.CustomerId` is non-null and unique. `Invoice.CustomerId` allows `NULL` for unmatched imports. The billing team wants customers who have no invoice with `Status = 'Open'`. An open invoice with a null customer ID must not affect the results.

Select one answer.

- A. Filter customers with `CustomerId NOT IN` the customer IDs from open invoices, without excluding null IDs.
- B. Join customers to invoices and retain rows whose invoice status is not `Open`.
- C. Use a correlated `NOT EXISTS` subquery that matches the customer ID and filters invoices to `Status = 'Open'`.
- D. Use a correlated `NOT EXISTS` subquery that matches the customer ID but does not filter invoice status.

### 16

A SQL Server stored procedure starts its own transaction. Its `CATCH` block finds that `XACT_STATE()` is `-1`. The procedure must leave no open transaction and must let the caller handle the original error.

Which two actions meet the requirements? Select two answers.

- A. Commit the transaction before returning control.
- B. Roll back the entire transaction.
- C. Roll back only to a savepoint and leave the outer transaction open.
- D. Use `THROW;` in the `CATCH` block.
- E. Return `0` to indicate that the procedure handled the error.

### 17

`Staff(EmployeeId, ManagerId)` holds an acyclic reporting hierarchy. The report must list a selected employee and everyone below that employee, at any depth. The recursive common table expression names its result `Org`.

Select one answer.

- A. Start with the selected employee, then join on `child.EmployeeId = Org.ManagerId`.
- B. Start with the selected employee, then add rows where `child.ManagerId = Org.EmployeeId`.
- C. Start with direct reports, then add rows where `child.ManagerId = Org.EmployeeId`.
- D. Start with all employees, then add rows where `child.ManagerId = Org.EmployeeId`.

### 18

A team uses GitHub Copilot in VS Code. It wants schema qualification and formatting rules to apply automatically to Copilot work across one SQL repository. Developers must not have to invoke a prompt or configure their own machines.

Select one answer.

- A. Save the rules as a reusable `.prompt.md` file and ask developers to invoke it for each task.
- B. Set SQL formatter preferences in each developer's VS Code user settings.
- C. Put the rules in a `.editorconfig` file and rely on the SQL formatter to pass them to Copilot.
- D. Commit the rules to `.github/copilot-instructions.md` at the repository root.

### 19

A developer wants Copilot to review a query. Company policy prohibits using production row samples or database credentials as assistant context. The query behavior can be reproduced without production data.

Which two actions respect the policy? Select two answers.

- A. Reproduce the issue against a sanitized development schema with synthetic rows.
- B. Paste production rows into the prompt after removing only the table name.
- C. Keep live connection strings out of the prompt and attached files.
- D. Connect Copilot to production with a read-only account to retrieve row samples.
- E. Attach a production environment file but ask Copilot to ignore its password.

### 20

In SQL Server 2022, a valid JSON document stores `{"shipping":{"method":"rail","days":3}}`. An export process needs the entire `shipping` object as one JSON value, without splitting it into columns.

Select one answer.

- A. Use `JSON_VALUE(Payload, '$.shipping')`.
- B. Use `JSON_QUERY(Payload, '$.shipping.method')`.
- C. Use `JSON_QUERY(Payload, '$.shipping')`.
- D. Use `JSON_VALUE(Payload, '$.shipping.method')`.

## Secure, optimize, and deploy database solutions

### Case study: Northline Repairs (questions 21–25)

Northline Repairs uses Azure SQL Database. Each tenant has a database identity associated with its tenant ID. A web app runs in Azure App Service. Northline uses Azure Monitor and Log Analytics for investigations. Treat each question as a separate requirement.

### 21

Tenants must see only their own rows in `dbo.Ticket`. An `INSERT` with a different tenant's ID must fail. An `UPDATE` that changes a row's tenant ID to another tenant must also fail.

Which two changes meet these requirements? Select two answers.

- A. Define only `BEFORE UPDATE` and `BEFORE DELETE` block predicates.
- B. Add a row-level security filter predicate based on the caller's tenant ID.
- C. Grant `SELECT` at the schema level and rely on the application to add its tenant filter.
- D. Add `AFTER INSERT` and `AFTER UPDATE` block predicates based on the caller's tenant ID.
- E. Apply a dynamic data mask to `TenantId`.

### 22

Support analysts and supervisors already have `SELECT` on `dbo.Customer`. The `Phone` column is dynamically masked. The `TaxId` column is also masked and must remain so for supervisors. Supervisors must see real phone numbers without gaining broader access.

Select one answer.

- A. Grant `UNMASK` on `dbo.Customer(Phone)` to the supervisor role.
- B. Grant `UNMASK` on the entire `dbo.Customer` table to the supervisor role.
- C. Grant `CONTROL` on `dbo.Customer` to the supervisor role.
- D. Grant `SELECT` on `dbo.Customer(Phone)` to the supervisor role and make no other permission changes.

### 23

An operator role must run `ops.usp_CloseTicket` but no other procedure in the `ops` schema. Grant only the permissions needed to run it. The procedure uses static SQL and shares an owner with its tables. The role has only the permissions needed to connect.

Select one answer.

- A. Grant the role `EXECUTE` on the `ops` schema.
- B. Add the role to `db_datawriter` and let it update the tables directly.
- C. Grant the role `EXECUTE` on `OBJECT::ops.usp_CloseTicket`.
- D. Grant the role `CONTROL` on `OBJECT::ops.usp_CloseTicket`.

### 24

The Northline .NET app uses `Microsoft.Data.SqlClient`. The team enables Microsoft Entra authentication for Azure SQL Database and wants the app to connect without a password. It must use the identity tied to the App Service instance's lifecycle.

Which two actions configure the app's identity and its database access? Select two answers.

- A. Enable the App Service's system-assigned managed identity.
- B. Grant Azure Reader on the SQL logical server and rely on it for database permissions.
- C. Use the developer's interactive sign-in session as the App Service credential.
- D. Create a contained database user for the managed identity and grant the required database permissions.
- E. Store a SQL username and password in App Service settings.

### 25

Investigators must review selected database actions as audit events in the team's existing Azure Monitor Logs queries. They do not need application request timings or query plan history for this task.

Select one answer.

- A. Send App Service request traces to Application Insights.
- B. Configure Azure SQL auditing to send the required events to the Log Analytics workspace.
- C. Enable Query Store and export the execution plan for each affected query.
- D. Configure Azure SQL auditing to write only to a storage account with no path into Azure Monitor Logs.

### 26

A SQL Server 2022 query regressed after a plan change. Query Store contains the current plan and an earlier plan with better runtime statistics under a similar workload. The team wants a reversible temporary fix without changing application SQL.

Select one answer.

- A. Clear the entire plan cache and assume the next compilation will restore the earlier plan.
- B. Force the current plan from Query Store so it stops changing.
- C. Apply a plan guide in the application repository without deploying it to the database.
- D. Force the earlier plan in Query Store and monitor its performance.

### 27

A SQL Server 2022 application runs plain `READ COMMITTED` queries with no table hints. It must reduce data-lock blocking between readers and writers without allowing dirty reads. Each statement should see committed data as of that statement's start. The application cannot change its isolation statements.

Select one answer.

- A. Switch the queries to `READ UNCOMMITTED`.
- B. Enable only `ALLOW_SNAPSHOT_ISOLATION` and leave all sessions at `READ COMMITTED`.
- C. Enable `READ_COMMITTED_SNAPSHOT` and keep the sessions at `READ COMMITTED`.
- D. Switch the sessions to `SERIALIZABLE`.

### 28

A query is slow only for one parameter value. In a safe test database, an engineer needs to compare estimated rows with rows processed by each plan operator for that exact execution.

Select one answer.

- A. Execute the query with the actual execution plan enabled.
- B. Display the estimated execution plan without executing the query.
- C. Enable `SET STATISTICS IO ON` and use only the table read counts.
- D. Review only the time an earlier run spent in each Query Store interval.

### 29

Two SQL Server transactions update the same tables in opposite order. The application receives error 1205. The failed operation can be safely retried from the beginning. The team wants both safe recovery now and fewer occurrences later.

Which two actions meet those goals? Select two answers.

- A. Retry only the last statement inside the original transaction.
- B. Retry the full unit of work in a new transaction, with a bounded retry delay.
- C. Increase the lock timeout and treat it as the cause of the cycle.
- D. Set one transaction to high deadlock priority and omit handling for error 1205.
- E. Update the shared tables in the same order in both transactions.

### 30

A blocking snapshot shows request 87 waiting on session 66, and request 66 waiting on session 51. Session 51 is sleeping with an open transaction. The on-call engineer wants to find the cause before ending any sessions.

Select one answer.

- A. Investigate request 87 first because it appears at the end of the wait chain.
- B. Investigate session 66 as the head blocker because request 87 names it as the blocker.
- C. Remove session 51 from consideration because it has no active request.
- D. Investigate session 51's transaction and last submitted batch as the head blocker.

### 31

A team maintains an SDK-style SQL Database Project in Git. Pull requests must validate the schema without deploying anything. The release pipeline must deploy the same built database package that passed review.

Select one answer.

- A. Extract a new `.dacpac` from development after the pull request merges.
- B. Build the project in CI and publish the resulting `.dacpac` as a pipeline artifact.
- C. Use a database backup from staging as the artifact for each pull request.
- D. Run Publish against production during pull-request checks and keep the log as the artifact.

### 32

A SQL Database Project deploys to SQL Server 2022. A developer tests locally on SQL Server 2025 and accidentally uses a feature that exists only there. The team wants project builds to reject unsupported model features before release.

Select one answer.

- A. Keep the project targeted at SQL Server 2025 and set only the test database's compatibility level to 160.
- B. Keep the SQL Server 2025 project target and allow incompatible platforms during publish.
- C. Set the project target platform to SQL Server 2022 and build it in CI.
- D. Set the project target platform to Azure SQL Database and deploy the same package to SQL Server 2022.

### 33

A release adds `ref.DeliveryStatus` and seeds a fixed set of codes. The database project can be published more than once. Existing codes must not be duplicated, and the script must work on a blank database after the new table exists.

Which two choices meet the requirements? Select two answers.

- A. Include the seed script in post-deployment.
- B. Include the seed script in pre-deployment.
- C. Insert only reference codes that are missing, based on their key.
- D. Insert the complete code list unconditionally during every publish.
- E. Put the seed data only in the CI log for operators to copy.

### 34

A SQL Database Project release produces a `.dacpac`. A reviewer wants an XML list of changes that publishing that package would make to staging. The review must not apply any changes, and staging has no registered drift baseline.

Select one answer.

- A. Run SqlPackage `DriftReport`.
- B. Run SqlPackage `Script` and treat the emitted T-SQL as the requested XML report.
- C. Run SqlPackage `Publish` and inspect the resulting deployment log.
- D. Run SqlPackage `DeployReport` against the staging database.

### 35

A GitHub Actions release runs on a GitHub-hosted runner. It must sign in to Azure without storing a client secret or certificate. The team already assigned the required Azure permissions to its Microsoft Entra application.

Which two actions support this sign-in? Select two answers.

- A. Create an Entra application client secret and place it in an environment secret.
- B. Configure a federated identity credential that trusts the approved GitHub repository and deployment environment.
- C. Grant the job `id-token: write` and use Azure Login with OpenID Connect.
- D. Grant `contents: write` and use `GITHUB_TOKEN` as the Azure credential.
- E. Use the Microsoft Entra application's object ID as the only credential without configuring federation.

### 36

Two SDK-style SQL projects define different parts of the same target database. `Shipping.sqlproj` defines a view over a table defined in `Common.sqlproj`. `Shipping` must resolve the table at build time without copying its definition.

Select one answer.

- A. Add a same-database project reference from `Shipping` to `Common`.
- B. Copy the `CREATE TABLE` statement into `Shipping` and exclude it from the build.
- C. Put the view in a post-deployment script to avoid validating it as a model object.
- D. Add a database reference from `Common` to `Shipping` and leave `Shipping` unchanged.

### 37

Data API builder exposes a SQL table as the `ServiceTicket` entity. The app already authenticates callers. Only callers with the `SupportAgent` role should read tickets through the API. No caller should write through that entity. Which permission configuration meets these requirements?

Select one answer.

- A. Grant the built-in `authenticated` role `read` on `ServiceTicket`.
- B. Grant the built-in `anonymous` role `read` and require `SupportAgent` only in the app UI.
- C. Grant `SupportAgent` only the `read` action and grant no other roles access to the entity.
- D. Grant `SupportAgent` all actions and rely on the app to send only `GET` requests.

### 38

A REST client requests the first 25 records from a Data API builder endpoint. The response includes a `nextLink`. The client must continue through the records without guessing the token format. The endpoint and sort order stay the same.

Select one answer.

- A. Add `$skip=25` to the initial request and increment the number for each page.
- B. Follow the returned `nextLink` for each next page and stop when it is absent.
- C. Increment the last entity key by one and construct a new `$after` token.
- D. Raise `$first` by 25 on each request and start from the first record every time.

### 39

On SQL Server 2022 Standard, an integration reads individual updates to a product price table. It needs the values before and after each update, not just the current value or an indication that the row changed. The team wants to read retained changes from a built-in change feed without adding triggers.

Select one answer.

- A. Enable Change Tracking and join changed keys to the current product table.
- B. Add a `rowversion` column and poll for new values.
- C. Schedule a query that compares the current table to a nightly copy.
- D. Enable change data capture and read all captured changes with update old values.

### 40

A function that runs on Azure Functions must react to row inserts, updates, and deletes in an Azure SQL Database table. The team uses the Azure SQL trigger binding. It must prepare the database without adding a custom database trigger.

Which two actions provide the change source for the binding? Select two answers.

- A. Enable Change Tracking on the database.
- B. Enable change data capture on the table.
- C. Turn on Query Store for the database.
- D. Enable Change Tracking on the monitored table.
- E. Add a `rowversion` column and remove the primary key.
