# Accelerated Database Recovery

## What is ADR?

Accelerated Database Recovery (ADR) is a SQL Database Engine feature that
speeds up transaction rollback and database recovery. Microsoft calls it
Accelerated Database Recovery, not Accelerated Data Recovery.

A transaction is a group of database changes treated as one unit. A rollback
undoes its uncommitted changes. Database recovery restores a consistent
database state after an interruption, such as a server restart.

ADR is especially useful when a database has long-running transactions.
It helps the database become available sooner after an interruption and
reduces the wait when a large transaction is rolled back.

## Why use it?

Without ADR, undoing a large transaction can require extensive work with the
transaction log. Recovery after a crash can also take longer when a large
transaction was still active. The transaction log records changes needed for
recovery.

Long-running transactions can also delay log truncation. Log truncation makes
inactive portions of the log available for reuse. It does not necessarily
reduce the physical size of the log file.

ADR changes how the engine tracks versions and performs recovery:

- Rollback of versioned changes can complete much faster.
- Recovery time is less dependent on the size of active transactions.
- Log truncation can occur sooner, even when a transaction remains active.

Actual timings and log reuse depend on the workload and other conditions.
ADR does not guarantee a fixed recovery time or prevent all log growth.

## Example

Assume a transaction updates many orders but does not commit. The server
then restarts unexpectedly.

Without ADR, the engine must undo the incomplete transaction during recovery.
Large transactions can make that work slow.

With ADR, the engine marks the incomplete transaction as aborted. It uses
stored row versions and its recovery mechanisms to make the aborted changes
invisible. Cleanup of obsolete versions continues in the background. The
database can become available without waiting for the same lengthy physical
undo process.

The committed work remains committed. ADR does not make the incomplete
transaction's changes valid.

## How ADR works

ADR uses four main components:

| Component | Purpose |
|---|---|
| Persistent version store (PVS) | Stores row versions in the database. |
| Logical revert | Uses row versions to undo aborted transactions. |
| SLOG | Tracks log records for operations that are not versioned. |
| Cleaner | Removes obsolete row versions in the background. |

A row version is an earlier representation of a changed row. The PVS stores
versions in the database, either on data pages or in a separate system table.
The engine uses these versions to support ADR recovery and rollback.

Logical revert tracks aborted transactions and performs version-based undo.
The SLOG is a secondary log stream for nonversioned operations. It is kept in
memory and persisted at checkpoints. A checkpoint records a recovery point.
The cleaner removes versions that are no longer needed.

ADR still uses the transaction log and the recovery phases called analysis,
redo, and undo. It changes how the engine performs this work. It does not
replace logging or remove the need for backups.

## ADR and row-versioned reads

ADR and snapshot-based isolation both use row versions, but they solve
different problems:

| Feature | Main purpose |
|---|---|
| ADR | Speed up recovery and rollback. |
| `SNAPSHOT` isolation | Give a transaction a consistent view of committed data. |
| Read committed snapshot isolation (RCSI) | Give each `READ COMMITTED` statement a consistent committed view. |

Enabling ADR does not by itself select `SNAPSHOT` isolation or turn on RCSI.
Applications still use the applicable isolation level and database settings.
With ADR enabled, versions used by snapshot-based isolation are kept in the
database's PVS.

## ADR and optimized locking

Optimized locking reduces the number and duration of certain locks used by
data changes. It requires ADR. For lock after qualification, a component of
optimized locking, RCSI must also be enabled.

ADR and optimized locking are separate features. ADR being enabled does not
mean optimized locking is available or enabled on every platform.

## Availability

| Platform | ADR availability |
|---|---|
| SQL Server 2019 and later | Available per database. Off by default. |
| Azure SQL Database | Always enabled. |
| Azure SQL Managed Instance | Always enabled. |
| SQL database in Microsoft Fabric | Always enabled. |

SQL Server 2025 also supports enabling ADR in `tempdb`. That change requires
a Database Engine restart.

## Check whether ADR is enabled

Connect to the database and run this read-only query:

```sql
SELECT
    name,
    is_accelerated_database_recovery_on
FROM sys.databases
WHERE name = DB_NAME();
```

`1` means ADR is enabled. `0` means it is disabled. The column is available
starting with SQL Server 2019 and on supported Azure SQL platforms.

On SQL Server, enabling or disabling ADR for a user database requires an
exclusive database lock. Plan that change with a database administrator.
Active sessions can delay the change, and new sessions can wait behind it.

## Storage and monitoring

ADR needs space for row versions in the database. Long transactions can
delay version cleanup and increase PVS usage. Write-heavy workloads can also
increase version storage and transaction log activity.

On supported SQL Server versions, this read-only query shows the PVS size for
the current database. Access to the management view requires appropriate
permissions.

```sql
SELECT
    DB_NAME(database_id) AS database_name,
    persistent_version_store_size_kb
FROM sys.dm_tran_persistent_version_store_stats
WHERE database_id = DB_ID();
```

ADR can help log reuse, but other factors can still prevent truncation. For
example, replication or change data capture can require log records to remain
available. Monitor both database storage and log usage.

## What ADR does not replace

ADR is not a backup or a point-in-time restore feature. It cannot replace a
backup strategy for data loss, accidental deletion, or other disasters.
It also does not replace transaction error handling or make long transactions
free of resource costs.

## DP-800 review

For slow rollback or slow recovery after a restart, consider ADR. For lock
memory and concurrent writes, consider optimized locking. For consistent reads
without normal shared data locks, consider snapshot-based isolation.

## Microsoft Learn sources

- [Accelerated Database Recovery concepts](https://learn.microsoft.com/en-us/sql/relational-databases/accelerated-database-recovery-concepts)
- [Manage Accelerated Database Recovery](https://learn.microsoft.com/en-us/sql/relational-databases/accelerated-database-recovery-management)
- [Optimized locking](https://learn.microsoft.com/en-us/sql/relational-databases/performance/optimized-locking)
- [Transaction locking and row versioning guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide)
