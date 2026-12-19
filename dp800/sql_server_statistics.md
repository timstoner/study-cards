# SQL Server statistics and query plans

SQL Server statistics describe the distribution of values in table columns. The query optimizer uses them to estimate how many rows each part of a query will process. Those estimates help it choose a query plan.

Statistics are summaries of data, not a record of query execution times. Changing the data does not immediately rebuild every summary or replace every cached plan. Updated statistics can cause recompilation, but they do not guarantee a different plan.

This summary covers disk-based tables in SQL Server and Azure SQL Database. Examples use the AdventureWorks2025 database. Temporary tables, memory-optimized tables, and partitioned statistics have additional rules.

## 1. What a statistics object records

A statistics object is a stored summary for one or more columns. A table can have many statistics objects, with different columns, sampling rates, and update dates.

| Measurement          | What it records                                                                                         | How it helps                                                        |
| -------------------- | ------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------- |
| Row count            | Rows in the table when statistics were collected. For filtered statistics, rows in the selected subset. | Provides a starting size for row estimates.                         |
| Rows sampled         | Rows examined to build the summary.                                                                     | Indicates whether the summary used all rows or a sample.            |
| Histogram            | Value frequencies and ranges for the first statistics column.                                           | Helps estimate equality and range filters.                          |
| Density vector       | Duplicate frequency for column combinations, expressed as `1 / number of distinct combinations`.        | Helps estimate average matches and some combined filters or joins.  |
| Average key length   | Average bytes for the statistics key columns.                                                           | Provides information about the size of key values.                  |
| String summary       | Additional pattern information for supported character columns.                                         | Helps estimate some `LIKE` filters.                                 |
| Filter expression    | The condition that selects rows for filtered statistics.                                                | Identifies the subset that the summary describes.                   |
| Unfiltered row count | Rows in the whole table before applying a statistics filter.                                            | Distinguishes the subset size from the table size.                  |
| Last update time     | When the statistics summary was last collected.                                                         | Helps diagnose whether the summary predates important data changes. |

The optimizer uses distribution measurements to estimate rows. The update time and sample size also help you assess the summary. An old update date alone does not prove that statistics are inaccurate.

SQL Server separately tracks modifications since collection. For ordinary disk-based tables, `sys.dm_db_stats_properties.modification_counter` reports modifications to the leading statistics column. It does not measure how much query performance changed.

### Histograms: which values are common?

A histogram divides values into at most 200 steps. A step represents a boundary value and the range before it. It is not a complete count for every distinct value.

| Histogram field | Meaning |
| --- | --- |
| `RANGE_HI_KEY` | The upper boundary value for the step. |
| `EQ_ROWS` | Estimated rows equal to that boundary value. |
| `RANGE_ROWS` | Estimated rows inside the preceding range, excluding its boundaries. |
| `DISTINCT_RANGE_ROWS` | Estimated distinct values inside that range. |
| `AVG_RANGE_ROWS` | Average rows per distinct value inside that range. |

For an equality filter on a boundary value, `EQ_ROWS` provides a useful estimate. For a value inside a range, the optimizer can use the range average. For a range filter, it can combine information from several steps.

Suppose a histogram shows that one product category contains 10 rows and another contains 8,000. The optimizer can estimate different costs for those filters. It does not have to assume that every category contains the same number of products.

A sampled histogram contains estimates scaled to the table or filtered subset. Its row measurements can contain fractions. A histogram can also represent `NULL` values, which helps estimate filters such as `IS NULL`.

### Multicolumn statistics: which combinations are common?

For statistics on `(CustomerID, ProductID)`, SQL Server creates a histogram only for `CustomerID`. The density vector contains information for `(CustomerID)` and `(CustomerID, ProductID)`. It does not contain a separate histogram for `ProductID`.

If a combination has 1,000 distinct values, its density is approximately `1 / 1,000`, or `0.001`. Multiplying density by the relevant row count gives an average match estimate. Actual optimizer calculations also depend on the query and estimation model.

Multicolumn statistics help describe some relationships between columns. They do not record a detailed distribution for every combination. Column order matters because density entries describe prefixes, not every possible subset.

The `Density` field in the `DBCC SHOW_STATISTICS` header is a legacy field that the optimizer does not use. Do not confuse it with the useful `All density` values in the density vector.

## 2. When SQL Server creates statistics

| Event                                                 | What happens                                                                                                          |
| ----------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------- |
| Create a conventional rowstore index                  | SQL Server creates statistics for its key columns. The histogram describes the first key column.                      |
| Compile a query with `AUTO_CREATE_STATISTICS` enabled | The optimizer can create missing single-column statistics for filter columns when needed.                             |
| Run `CREATE STATISTICS`                               | You create a named summary without creating an index. It can cover one column, several columns, or a filtered subset. |
| Create a filtered index                               | Its statistics describe the rows included by the index filter.                                                        |

Statistics do not require an index. They describe values but do not provide a faster physical route to those values. Adding statistics and adding an index solve different problems.

Automatic statistics creation does not create statistics on every column in advance. It also does not automatically create multicolumn or filtered statistics. Automatically created column statistics commonly have names that start with `_WA`.

## 3. When statistics update

Inserts, updates, deletes, and merges can make the stored distribution inaccurate. SQL Server tracks modifications and uses thresholds to identify statistics that need an automatic update. It checks relevant statistics before compilation and before execution of a cached plan.

With `AUTO_UPDATE_STATISTICS` enabled, crossing the threshold makes an update eligible when a query needs those statistics. It is not a timer-based refresh after every few seconds. SQL Server does not rescan the table after every changed row.

For nonempty, disk-based permanent tables, let `n` be the row count at the last statistics collection:

| Database behavior | Modification threshold |
| --- | --- |
| `n <= 500` | 500 modifications. |
| `n > 500`, older threshold behavior | `500 + (0.20 * n)`. |
| `n > 500`, SQL Server 2016 or later with compatibility level 130 or higher | `MIN(500 + (0.20 * n), SQRT(1000 * n))`. |

For two million rows, the older formula gives 400,500 modifications. The dynamic formula gives approximately 44,721. Large tables can therefore qualify for updates well before 20 percent of their rows change.

These are eligibility rules, not guarantees about the exact instant of an update. Empty tables and temporary tables have special rules. Individual statistics settings, including `NORECOMPUTE`, can prevent automatic updates.

### Synchronous and asynchronous updates

With synchronous updates, the query waits for an eligible statistics update before compilation proceeds. This is the default when `AUTO_UPDATE_STATISTICS_ASYNC` is off. The waiting time can increase the response time of that query.

With asynchronous updates, the query can compile using the existing summary while a background request collects new statistics. Later compilations can use the new summary. Asynchronous updates do not make the first query use fresh statistics.

The asynchronous setting requires automatic statistics updates to be enabled. It changes update timing, not the meaning of the histogram.

### Manual updates

After a major data load or distribution change, you can update relevant statistics without waiting for the automatic threshold. Default collection can sample the data. `FULLSCAN` examines all rows.

An index rebuild generally refreshes the rebuilt rowstore index's statistics. It does not refresh every separate column statistics object on the table. An index reorganize does not refresh statistics.

## 4. How different measurements can change a plan

The optimizer estimates rows at each operator, not only the final result. An operator is one task in the plan, such as a scan, join, or sort. Row estimates feed the estimated costs of alternative plans.

| Change visible in fresh statistics                       | Possible estimate change                            | Possible plan effect                                             |
| -------------------------------------------------------- | --------------------------------------------------- | ---------------------------------------------------------------- |
| A filter value becomes much more common                  | More matching rows.                                 | A scan becomes cheaper than repeated seeks and lookups.          |
| A filter value becomes rare                              | Fewer matching rows.                                | An available index seek becomes more attractive.                 |
| A table grows substantially                              | More rows to process.                               | Different join order, join algorithm, or parallel execution.     |
| Distinct values or duplicate frequencies change          | Different average matches per value or combination. | Different join size and choice of join algorithm.                |
| New values extend beyond the old histogram range         | Fresh statistics describe the new range.            | Better estimates for recently inserted dates or increasing keys. |
| A filtered subset grows or changes distribution          | Different estimated size of that subset.            | Different access path for queries that match the filter.         |
| A better sample captures previously missed common values | Estimates better reflect uneven frequencies.        | A different access path, join, or memory grant.                  |

A memory grant is memory reserved for operations such as sorts and hash joins. Underestimates can cause spills, which move intermediate work to disk. Overestimates can reserve excessive memory and reduce capacity for concurrent queries.

Nested loops joins often suit small inputs with efficient lookups. Hash joins often suit larger inputs. These are tendencies, not rules: indexes, ordering, row width, and the full query also affect the choice.

### Example: a rare status becomes common

Suppose an orders table contains one million rows. Initially, 1,000 rows have `Status = 'Pending'`. A suitable nonclustered index exists, and the optimizer chooses a seek followed by lookups.

A data load increases pending orders to 700,000. The old summary still describes pending orders as rare. A cached plan can continue using the original strategy until relevant update and recompilation checks take effect.

After statistics update and the statement recompiles, the optimizer estimates many more matches. It can choose a scan because hundreds of thousands of lookups cost more. The changed frequency matters, not simply the presence of a new update timestamp.

## 5. What actually triggers reconsideration?

Separate these three events:

1. The table data changes.
2. SQL Server collects a new statistics summary.
3. A query compiles or recompiles using that summary.

Updating relevant statistics can invalidate dependent cached plans and cause recompilation. The optimizer then evaluates alternatives using the available information. It can still choose the same plan.

There is no general rule that a particular histogram change must produce a different plan. SQL Server does not compare two histograms and switch plans whenever a field crosses a fixed percentage. A new estimate must make another considered plan more attractive.

The plan can stay the same because the distribution changed little, no better index exists, or the current plan remains cheapest. Plan forcing or hints can also constrain the alternatives.

Conversely, a plan can change without a statistics update. Different parameter values at compilation, index changes, compatibility settings, and query text changes can affect optimization. A statistics update can coincide with a different compiled parameter value, so the new histogram is not always the sole cause.

## 6. Measurements that are not column statistics

The optimizer also uses available indexes, table and index metadata, constraints, query expressions, and parameter values known during compilation. Its cardinality estimation model controls how it combines these inputs. Cardinality means the estimated number of rows.

`SET STATISTICS IO` reports reads from query execution. `SET STATISTICS TIME` reports execution and compilation timing. Despite their names, these outputs are not the column distribution objects described here.

Query Store records plans and execution history. Actual execution plans report observed row counts. Features such as memory grant feedback can use execution feedback, but that feedback does not rewrite a column histogram.

## 7. Inspect statistics in AdventureWorks2025

Connect directly to the `adventureworks2025` database before running these examples. The inspection queries read metadata and do not modify application rows. You need permission to view the relevant statistics.

List statistics, their leading columns, and their collection details:

```sql
SELECT
    s.name AS statistics_name,
    c.name AS histogram_column,
    s.auto_created,
    s.user_created,
    s.no_recompute,
    s.filter_definition,
    p.last_updated,
    p.rows AS rows_at_collection,
    p.rows_sampled,
    p.steps,
    p.modification_counter
FROM sys.stats AS s
INNER JOIN sys.stats_columns AS sc
    ON sc.object_id = s.object_id
    AND sc.stats_id = s.stats_id
    AND sc.stats_column_id = 1
INNER JOIN sys.columns AS c
    ON c.object_id = sc.object_id
    AND c.column_id = sc.column_id
OUTER APPLY sys.dm_db_stats_properties(s.object_id, s.stats_id) AS p
WHERE s.object_id = OBJECT_ID(N'Production.Product')
ORDER BY s.name;
```

`rows_at_collection` is not a live `COUNT(*)`. A missing update date can mean that an empty table or empty filtered subset has no collected statistics data. Missing property rows can also reflect insufficient permissions.

Inspect a statistics object from the result above. Replace the placeholder with its actual name:

```sql
DBCC SHOW_STATISTICS
    (N'Production.Product', N'<statistics_name>')
    WITH STAT_HEADER, DENSITY_VECTOR, HISTOGRAM;
```

Inspect the database's automatic statistics settings:

```sql
SELECT
    name,
    compatibility_level,
    is_auto_create_stats_on,
    is_auto_update_stats_on,
    is_auto_update_stats_async_on
FROM sys.databases
WHERE database_id = DB_ID();
```

To update one chosen statistics object, use the following maintenance command. It requires `ALTER` permission and can consume I/O, CPU, and compilation resources. Run it only when an update is justified.

```sql
UPDATE STATISTICS Production.Product (<statistics_name>);

-- Alternative: examine all rows when sampling is demonstrably inadequate.
-- UPDATE STATISTICS Production.Product (<statistics_name>) WITH FULLSCAN;
```

The angle-bracket names are placeholders, not executable SQL identifiers. Do not run both update alternatives as a routine sequence.

## 8. Diagnose an estimate problem

Compare estimated and actual rows near the first major divergence in the actual execution plan. Account for repeated executions of an operator when comparing its counts. A downstream mismatch can be the result of an earlier bad estimate.

Inspect the statistics used during compilation, not just every statistic on the table. The plan XML can include `OptimizerStatsUsage` and `StatisticsInfo` entries with the relevant names and collection details. Compare those details with the current statistics.

Look for a meaningful distribution change, missing statistics, or inadequate sampling. A small modification count can still hide an important change to a rare value. A large count does not prove that the plan needs to change.

If fresh statistics do not fix the estimate, investigate correlated columns, unknown parameter values, expressions around filter columns, and the estimation model. A full scan still has the 200-step histogram limit and no multidimensional histogram. Do not clear the entire plan cache or update every statistic merely to force a different plan.

The useful mental model is: data distribution informs row estimates, row estimates inform costs, and costs influence plan choices. A statistics update gives the optimizer better information, not an instruction to choose a particular plan.

## Microsoft references

- [Statistics: components, creation, and automatic update thresholds](https://learn.microsoft.com/en-us/sql/relational-databases/statistics/statistics?view=sql-server-ver17)
- [DBCC SHOW_STATISTICS: header, density vector, and histogram fields](https://learn.microsoft.com/en-us/sql/t-sql/database-console-commands/dbcc-show-statistics-transact-sql?view=sql-server-ver17)
- [sys.dm_db_stats_properties: collection details and modification counters](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-db-stats-properties-transact-sql?view=sql-server-ver17)
- [UPDATE STATISTICS: sampling, FULLSCAN, and recompilation](https://learn.microsoft.com/en-us/sql/t-sql/statements/update-statistics-transact-sql?view=sql-server-ver17)
- [Cardinality estimation: how row estimates affect plan costs](https://learn.microsoft.com/en-us/sql/relational-databases/performance/cardinality-estimation-sql-server?view=sql-server-ver17)
