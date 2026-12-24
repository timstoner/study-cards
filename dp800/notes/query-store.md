# Query Store

## What is Query Store?

Query Store is a database feature that keeps a history of query performance.
It helps you find slow queries and understand changes in their performance
over time.

A query is a request to read or change data. An execution plan is the
Database Engine's strategy for running that request. The engine can select
different plans for the same query as data, indexes, or statistics change.

Query Store is useful when a query was fast yesterday but is slow today. You
can compare its earlier performance and plans with its recent history.

## What it stores

Query Store captures information for each database:

| Information | Examples |
|---|---|
| Query text and identity | The SQL statement and a query ID. |
| Execution plans | One or more recorded plans for a query. |
| Runtime statistics | Execution count, duration, CPU time, and reads. |
| Wait statistics | Categories of resources for which queries waited, when supported and enabled. |

Wait statistics can show, for example, that a query spent time waiting for a
lock or for data to be read. They help identify where to investigate. They do
not by themselves prove the cause of the delay.

Query Store captures plans for data operations such as `SELECT`, `INSERT`,
`UPDATE`, and `DELETE`. It does not collect plans for data definition
statements such as `CREATE INDEX`, though it can capture their underlying
data operations. Capture settings and other limitations affect which queries
appear.

## How the history is recorded

Query Store groups runtime statistics into time intervals. It stores
aggregates, such as execution counts and average duration for a plan. The
data is written asynchronously, and recent data can include both in-memory
and persisted statistics.

Query Store is not a complete record of every execution or every parameter
value. Its capture, retention, storage, and operating settings affect the
history that remains available. Query text can contain sensitive literals,
so limit access to the data.

## Why use it?

Query Store can help you:

- Find queries that use the most CPU, time, or reads.
- Compare a query's plans and performance across time intervals.
- Find a performance regression, which is a change for the worse.
- Investigate query wait categories.
- Evaluate whether a tuning change improved the workload.

For example, a query previously used plan A and completed quickly. Later, the
engine chose plan B, and execution time increased. Query Store can show both
plans and their recorded performance, if they were captured and retained.
The comparison helps you decide whether the plan change is involved.

## Plan forcing and Query Store hints

Plan forcing asks the engine to use a recorded plan for a query. It can help
mitigate a regression without changing application SQL. Forcing is not a
guarantee that the plan will be applied or remain the best choice. Monitor
performance and forcing failures.

Query Store hints apply supported query hints without changing the query
text. Hints influence plan selection or execution. They are separate from
forcing a recorded plan.

Query Store hints are available in SQL Server 2022 and later and supported
Azure SQL services. Use them carefully, after investigating the query,
indexes, statistics, and other possible causes.

## Query Store and the plan cache

The plan cache holds plans for reuse. Cached plans can be removed, such as
when the engine needs memory.

Query Store keeps historical query, plan, and performance data in the
database, subject to capture and retention settings. It can retain multiple
plans for a query and is designed for historical analysis. It is not a
replacement for the plan cache.

## Availability and defaults

Query Store is available in SQL Server 2016 and later, Azure SQL Database,
Azure SQL Managed Instance, and SQL database in Microsoft Fabric.

For new SQL Server databases, it is enabled by default starting with SQL
Server 2022. New Azure SQL Database and Azure SQL Managed Instance databases
also have it enabled by default. Existing databases can have different
settings, so inspect the database you use.

Query-level wait statistics are available starting with SQL Server 2017 and
in Azure SQL Database. Their availability also depends on configuration.

## Check Query Store settings

Connect to the database you want to inspect. Run this read-only query:

```sql
SELECT
    actual_state_desc,
    desired_state_desc,
    readonly_reason,
    current_storage_size_mb,
    max_storage_size_mb,
    query_capture_mode_desc
FROM sys.database_query_store_options;
```

`desired_state_desc` is the requested state. `actual_state_desc` is the state
in effect. For example, Query Store can become read-only when it reaches its
storage limit. In read-only mode, existing history remains available, but new
data is not collected.

## Inspect recent recorded activity

Connect to the target database and run this read-only query:

```sql
SELECT TOP (20)
    q.query_id,
    p.plan_id,
    rs.last_execution_time,
    rs.execution_type_desc,
    rs.count_executions,
    rs.avg_duration / 1000.0 AS avg_duration_ms,
    qt.query_sql_text
FROM sys.query_store_query AS q
JOIN sys.query_store_query_text AS qt
    ON q.query_text_id = qt.query_text_id
JOIN sys.query_store_plan AS p
    ON q.query_id = p.query_id
JOIN sys.query_store_runtime_stats AS rs
    ON p.plan_id = rs.plan_id
ORDER BY rs.last_execution_time DESC;
```

Each row shows recorded statistics for a plan and execution type within an
interval. Duration is stored in microseconds and converted to milliseconds
in this example. The current interval can have multiple rows for the same
plan and execution type, so this output is not a complete per-plan total.
Access requires the appropriate permissions. An empty result can mean that
Query Store is off, has not captured activity, or has removed older data.

## DP-800 investigation queries

The following queries are read-only. Connect to the database you want to
inspect. They require Query Store data and the appropriate database
permissions.

The time-filtered examples include whole Query Store intervals that overlap
the last 24 hours. An interval can begin before that window. Results are not
an exact per-execution record of those 24 hours.

### Find queries with high total CPU time

Use this query to find plans that consumed the most recorded CPU time. It
includes successful executions only. CPU and duration values are converted
from microseconds to milliseconds.

```sql
SELECT TOP (10)
    q.query_id,
    p.plan_id,
    SUM(rs.count_executions) AS executions,
    SUM(rs.avg_cpu_time * rs.count_executions) / 1000.0 AS total_cpu_ms,
    SUM(rs.avg_duration * rs.count_executions)
        / NULLIF(SUM(rs.count_executions), 0) / 1000.0 AS avg_duration_ms,
    qt.query_sql_text
FROM sys.query_store_runtime_stats AS rs
JOIN sys.query_store_runtime_stats_interval AS rsi
    ON rs.runtime_stats_interval_id = rsi.runtime_stats_interval_id
JOIN sys.query_store_plan AS p
    ON rs.plan_id = p.plan_id
JOIN sys.query_store_query AS q
    ON p.query_id = q.query_id
JOIN sys.query_store_query_text AS qt
    ON q.query_text_id = qt.query_text_id
WHERE rsi.end_time > DATEADD(HOUR, -24, SYSUTCDATETIME())
    AND rs.execution_type = 0
GROUP BY q.query_id, p.plan_id, qt.query_sql_text
ORDER BY total_cpu_ms DESC;
```

The average duration is weighted by execution count. A frequently executed
query can have high total CPU use even when each execution is fast. The
current interval can contain multiple rows, so the query sums them.

### Find queries with multiple plans

Use this query to find queries with more than one retained plan:

```sql
SELECT TOP (20)
    q.query_id,
    COUNT(*) AS plan_count,
    qt.query_sql_text
FROM sys.query_store_query AS q
JOIN sys.query_store_query_text AS qt
    ON q.query_text_id = qt.query_text_id
JOIN sys.query_store_plan AS p
    ON q.query_id = p.query_id
GROUP BY q.query_id, qt.query_sql_text
HAVING COUNT(*) > 1
ORDER BY plan_count DESC, q.query_id;
```

Multiple plans are not necessarily a problem. Compare their execution times,
execution counts, and time intervals before concluding that a plan
regression occurred.

### Inspect plans for one query

Replace `123` with a query ID from the previous results:

```sql
DECLARE @query_id bigint = 123;

SELECT
    p.plan_id,
    p.last_execution_time,
    p.is_forced_plan,
    p.force_failure_count,
    p.last_force_failure_reason_desc,
    p.query_plan
FROM sys.query_store_plan AS p
WHERE p.query_id = @query_id
ORDER BY p.last_execution_time DESC;
```

`query_plan` contains the plan as XML text. A nonzero `force_failure_count`
shows that forcing failed during one or more recompilations. Review the
failure reason and measured performance before changing a forced plan.

### Find queries with high waits

Use this query to find recorded waits by plan and wait category. It includes
successful executions only. Query Store wait statistics require SQL Server
2017 or later or a supported Azure SQL service, with wait capture enabled.

```sql
SELECT TOP (10)
    p.query_id,
    ws.plan_id,
    ws.wait_category_desc,
    SUM(ws.total_query_wait_time_ms) AS total_wait_ms,
    qt.query_sql_text
FROM sys.query_store_wait_stats AS ws
JOIN sys.query_store_runtime_stats_interval AS rsi
    ON ws.runtime_stats_interval_id = rsi.runtime_stats_interval_id
JOIN sys.query_store_plan AS p
    ON ws.plan_id = p.plan_id
JOIN sys.query_store_query AS q
    ON p.query_id = q.query_id
JOIN sys.query_store_query_text AS qt
    ON q.query_text_id = qt.query_text_id
WHERE rsi.end_time > DATEADD(HOUR, -24, SYSUTCDATETIME())
    AND ws.execution_type = 0
GROUP BY p.query_id, ws.plan_id, ws.wait_category_desc, qt.query_sql_text
ORDER BY total_wait_ms DESC;
```

Lock waits can point to blocking. Buffer IO waits can point to time spent
waiting for data pages. Use other evidence to identify the cause.

## Important reports

In SQL Server Management Studio (SSMS), expand the target database and then
expand Query Store. Choose a report based on the investigation:

| Report | When to use it |
|---|---|
| Regressed Queries | Find queries whose performance worsened and compare plans. |
| Top Resource Consuming Queries | Rank queries by CPU, duration, reads, or another metric. |
| Query Wait Statistics | Find wait categories and the queries contributing to them. |
| Queries With High Variation | Find queries whose performance varies between executions. |
| Queries With Forced Plans | Review plans that were forced. |
| Overall Resource Consumption | Inspect workload resource usage over time. |
| Tracked Queries | Follow the recorded behavior of a selected query over time. |

Select an appropriate time range and metric in the report. Report availability
depends on the product, configuration, and SSMS version. In Azure SQL
Database, Query Performance Insight is another way to review resource usage.

## DP-800 review

Use Query Store to investigate historical query performance and plan
changes. Use the plan cache for reusable cached plans. Use Query Store plan
forcing or hints only after reviewing their effect and applicability.

## Microsoft Learn sources

- [Monitor performance by using Query Store](https://learn.microsoft.com/en-us/sql/relational-databases/performance/monitoring-performance-by-using-the-query-store)
- [Best practices for Query Store](https://learn.microsoft.com/en-us/sql/relational-databases/performance/best-practice-with-the-query-store)
- [Query Store hints](https://learn.microsoft.com/en-us/sql/relational-databases/performance/query-store-hints)
- [Query Store runtime statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-runtime-stats-transact-sql)
- [Tune performance with Query Store](https://learn.microsoft.com/en-us/sql/relational-databases/performance/tune-performance-with-the-query-store)
- [Query Store wait statistics](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-wait-stats-transact-sql)
- [Query Store plans](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-query-store-plan-transact-sql)
