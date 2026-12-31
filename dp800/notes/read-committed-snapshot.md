# Read committed snapshot

## What it does

Read committed snapshot isolation (RCSI) changes how `READ COMMITTED` reads
data. It uses row versions instead of shared data locks for ordinary reads.
A row version is an earlier representation of a changed row.

Each statement sees a consistent view of committed data from the start of
that statement. It does not read another transaction's uncommitted changes.
The same transaction also sees its own changes.

RCSI is a database option, not a separate session isolation level. When
`READ_COMMITTED_SNAPSHOT` is `ON`, a session that uses `READ COMMITTED`
normally uses row-versioned reads.

## Why use it?

Without RCSI, a `READ COMMITTED` reader normally uses shared data locks.
The reader can wait for a writer to commit or roll back. A writer can also
wait for a reader's shared lock.

With RCSI, an ordinary reader can read an earlier committed row version while
another transaction changes the row. This reduces reader-writer blocking.
It does not eliminate all blocking or all locks.

## How a read works

The database engine keeps row versions when they are needed. When a
`READ COMMITTED` statement starts, it establishes a view of committed data
for that statement. The engine uses the current row or an appropriate earlier
version to provide that view.

Consider this example. Order 42 has a committed status of `Pending`.

| Step | Transaction A | Transaction B under RCSI |
|---|---|---|
| 1 | Changes the status to `Shipped` but does not commit. | |
| 2 | Remains open. | Starts a `SELECT` and sees `Pending`. |
| 3 | Commits the change. | |
| 4 | | Starts another `SELECT` and sees `Shipped`. |

At step 2, the reader does not see the uncommitted `Shipped` value. It uses
the committed version instead. If transaction A rolls back instead of
committing, a later read sees `Pending`.

The second `SELECT` can see `Shipped` even if both reads belong to the same
explicit transaction. Each statement gets a new view. A long-running
statement does not switch to a newer committed view halfway through its read.

## What RCSI does not guarantee

RCSI prevents a dirty read, which is a read of another transaction's
uncommitted data. It does not guarantee that two statements in the same
transaction return the same results.

A nonrepeatable read occurs when a later statement sees a changed row.
A phantom occurs when a later statement sees a different set of matching
rows. Both can occur under RCSI when another transaction commits between the
statements.

RCSI does not make an application-level read-then-write sequence safe by
itself. Two sessions can read the same value and then make conflicting
decisions. Use an appropriate transaction design, concurrency check, or
locking strategy for the business rule.

## RCSI compared with other isolation choices

| Behavior | Locking `READ COMMITTED` | RCSI | `SNAPSHOT` isolation |
|---|---|---|---|
| Database option | `READ_COMMITTED_SNAPSHOT OFF` | `READ_COMMITTED_SNAPSHOT ON` | `ALLOW_SNAPSHOT_ISOLATION ON` |
| Session isolation level | `READ COMMITTED` | `READ COMMITTED` | `SNAPSHOT` |
| Ordinary read method | Shared data locks | Row versions | Row versions |
| Committed view | Locks protect data while it is read. | Start of each statement | Start of the transaction |
| Can two reads in one transaction see another transaction's intervening commit? | Yes | Yes | No |

For `SNAPSHOT`, the relevant transaction start is when the transaction first
accesses data, not necessarily when `BEGIN TRANSACTION` runs. Both RCSI and
`SNAPSHOT` can read their own transaction's changes.

`SNAPSHOT` can raise an update conflict if another transaction changed a row
after the snapshot began. Do not treat this as the same behavior as an
ordinary RCSI read. Handle errors and retries according to the application
and isolation level.

## Locks still matter

RCSI changes ordinary reads. Writes still need protection, and competing
writers can block each other. Schema stability locks used by queries can also
conflict with schema changes. Deadlocks remain possible.

Locking details for writes depend on whether optimized locking is enabled.
Without optimized locking, row or key locks used for changes are normally
held until the transaction ends. With optimized locking, the engine can
release those locks earlier and protect the transaction with a transaction
ID lock. RCSI does not itself enable optimized locking.

A table hint can change the behavior of a specific read. For example,
`READCOMMITTEDLOCK` requests shared locking instead of row versioning for a
table read under `READ COMMITTED`. Use hints only when the transaction design
requires them.

## Where versions are stored

The version store keeps row versions until the engine no longer needs them.
For a database without Accelerated Database Recovery (ADR), row versions
used by RCSI are normally stored in `tempdb`.

When ADR is enabled, these versions are stored in the persistent version
store (PVS) in the user database. ADR and RCSI use versions for different
purposes. ADR speeds up recovery and rollback. RCSI provides a committed
view for each statement. Enabling one does not automatically enable the
other.

Versioning uses storage and processing resources. Long-running transactions
can delay cleanup of old versions and increase storage use. Monitor `tempdb`
or PVS space as appropriate for the database.

## Inspect the database configuration

Connect to the target database and run this read-only query:

```sql
SELECT
    name,
    is_read_committed_snapshot_on,
    snapshot_isolation_state_desc
FROM sys.databases
WHERE database_id = DB_ID();
```

`is_read_committed_snapshot_on` is `1` when RCSI is enabled.
`snapshot_isolation_state_desc` describes the separate `SNAPSHOT` isolation
option. The query reports database configuration, not the current session's
isolation level.

RCSI is off by default for SQL Server databases. It is on by default for
Azure SQL Database and SQL database in Microsoft Fabric. Always inspect the
actual database configuration because an administrator can change it.

## Enable RCSI

Changing RCSI affects `READ COMMITTED` behavior for the database. Review
application assumptions and test the change before applying it to a shared
database. The account needs permission to alter the database.

When you change `READ_COMMITTED_SNAPSHOT`, no other connection can remain
open in the target database until the command completes. Plan a maintenance
window. The database does not need to be in single-user mode.

For a SQL Server database named `LabDatabase`, an administrator can run:

```sql
ALTER DATABASE [LabDatabase]
SET READ_COMMITTED_SNAPSHOT ON;
```

To turn it off, an administrator can use `OFF` in place of `ON`. This
changes future `READ COMMITTED` reads back to locking behavior. Do not force
other sessions to disconnect without an approved maintenance plan.

The session can explicitly select `READ COMMITTED`:

```sql
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
```

This session command does not enable RCSI. The database option determines
whether `READ COMMITTED` uses row versioning for ordinary reads.

## Sources

- [Transaction locking and row versioning guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide)
- [SET TRANSACTION ISOLATION LEVEL](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-transaction-isolation-level-transact-sql)
- [Accelerated database recovery](https://learn.microsoft.com/en-us/sql/relational-databases/accelerated-database-recovery-concepts)
- [Optimized locking](https://learn.microsoft.com/en-us/sql/relational-databases/performance/optimized-locking)
