# SQL Database Locking Primer

## What a lock does

A lock controls concurrent access to database data. The SQL Database Engine
uses locks to protect transaction integrity and isolation.

A transaction makes changes as one unit:

- `COMMIT` keeps the changes.
- `ROLLBACK` removes the changes.
- The isolation level controls what other transactions can read.

Locking is mainly about this tradeoff:

- More isolation can reduce incorrect reads.
- More isolation can increase waits and blocking.
- Better concurrency can reduce waits but requires more careful isolation design.

## Transactions

Every statement runs as a transaction in autocommit mode unless the connection
uses an explicit transaction.

```sql
BEGIN TRANSACTION;

UPDATE dbo.Orders
SET Status = 'Shipped'
WHERE OrderID = 42;

-- COMMIT keeps the update:
COMMIT TRANSACTION;

-- ROLLBACK restores the data instead:
-- ROLLBACK TRANSACTION;
```

Keep transactions short. Do not wait for user input or perform unrelated work
while a transaction is open.

## Lock modes

Common lock modes include:

| Mode | Use | Main effect |
|---|---|---|
| `S` shared | Reads | Stops conflicting data changes |
| `U` update | Read before a possible update | Prevents a common update conflict |
| `X` exclusive | Insert, update, or delete | Prevents most other access |
| `IS`, `IU`, `IX` | Intent locks | Communicate that a session holds locks at a lower level |
| `Sch-S` | Schema stability | Keeps a schema object stable while code uses it |
| `Sch-M` | Schema change | Blocks use of the schema object while it changes |

The mode names describe locks on resources such as rows, pages, tables, and
other objects. `IX` means intent-exclusive. It does not mean that every row
is already exclusively locked.

## Lock granularity

The Engine may lock:

- A row or key
- A page
- An extent
- A table
- A database or another resource

Fine-grained locks allow more concurrency. Coarse-grained locks use less memory
and management work. The Engine can escalate locks when lock use becomes
expensive.

Lock escalation changes many fine-grained locks into a larger lock, usually
at the table level. It can increase blocking for other transactions.

## Where locks are stored

The Database Engine tracks active locks in lock manager structures in memory.
The lock manager records the resource, lock mode, owner, and request status.
A resource can be a row, an index key, a page, a table, or a transaction.

The lock is not normally a column in the application table. The transaction log
records changes for recovery. It is not the live list of granted locks.
`sys.dm_tran_locks` shows the current lock manager state, not a history.
Its rows appear and disappear as lock requests are granted or released.

With optimized locking, a changed row also carries an internal transaction ID
(TID), which identifies the transaction that last modified it. The TID is
stored with the row, but it is not itself a lock or a user-defined column.
It can remain after the transaction ends. The active lock state determines
whether another transaction must wait.

## What a locked record looks like

Suppose `dbo.Orders` contains these application columns:

| OrderID | Status |
|---|---|
| 42 | Shipped |

A normal `SELECT` does not add a `Locked` column or show who owns a lock.
The result depends on the isolation level and whether the change is committed.
The table above only illustrates the row data. It does not show lock state.

Use the lock manager view to inspect lock requests. Connect to the database
and run this read-only query:

```sql
SELECT
    resource_type,
    resource_database_id,
    resource_associated_entity_id,
    resource_description,
    request_mode,
    request_status,
    request_session_id
FROM sys.dm_tran_locks
WHERE resource_database_id = DB_ID()
ORDER BY request_session_id, resource_type;
```

Each result row describes a lock request, not a table record. `GRANTED` means
that the request owns the lock. `WAIT` means that the request is waiting.
The view also reports other states, such as a request waiting to convert a lock.
Permissions depend on the product and service tier. See the
[view documentation](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-tran-locks-transact-sql#permissions).

These are illustrative examples, not captured output:

| resource_type | request_mode | request_status | request_session_id | Meaning |
|---|---|---|---|---|
| `KEY` | `X` | `GRANTED` | 51 | Session 51 holds an exclusive lock on an index key. |
| `XACT` | `X` | `GRANTED` | 52 | Session 52 holds an exclusive lock on a transaction resource. |
| `XACT` | `S` | `WAIT` | 53 | Session 53 waits for a shared lock on a transaction resource. |

These examples do not identify the `OrderID` value or prove that the two
`XACT` requests refer to the same resource. Resource information varies by lock
type. A `KEY` description is not necessarily the actual key value, and an
`XACT` lock does not list every row protected by that transaction.

Without optimized locking, an update can keep an exclusive row or key lock
until the transaction ends. With optimized locking, the engine can release
that lock after the update and retain an exclusive TID lock instead. A
conflicting transaction can wait on the TID lock. Other locks and isolation
levels can change the observed results.

## Blocking

Blocking occurs when one transaction requests a lock that conflicts with a lock
held by another transaction.

Example:

1. Transaction A updates a row and does not commit.
2. Transaction A protects the change with an exclusive lock on the row or transaction.
3. Transaction B requests a conflicting lock.
4. Transaction B waits until Transaction A commits or rolls back.

Use `sys.dm_tran_locks` to see active lock requests and
`sys.dm_exec_requests` to see waiting sessions.

```sql
SELECT
    request_session_id,
    resource_type,
    resource_description,
    request_mode,
    request_status
FROM sys.dm_tran_locks
WHERE request_status <> 'GRANTED';
```

## Deadlocks

A deadlock occurs when two transactions wait for each other.

Example:

1. Transaction A locks row 1.
2. Transaction B locks row 2.
3. Transaction A wants row 2.
4. Transaction B wants row 1.
5. Neither transaction can continue.

The SQL Server Database Engine detects the deadlock and chooses one transaction
as the victim. The victim's transaction rolls back. Applications should handle
deadlock errors and retry failed work safely.

Reduce deadlocks by:

- Accessing tables and rows in a consistent order.
- Keeping transactions short.
- Reading only required columns and rows.
- Using indexes that make queries and updates predictable.
- Avoiding unnecessary isolation.

## Isolation levels

The session isolation level controls how reads react to changes made by other
transactions. It is set with `SET TRANSACTION ISOLATION LEVEL`.

```sql
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
```

| Isolation level    | Dirty reads | Nonrepeatable reads | Phantoms  |
| ------------------ | ----------- | ------------------- | --------- |
| `READ UNCOMMITTED` | Possible    | Possible            | Possible  |
| `READ COMMITTED`   | Prevented   | Possible            | Possible  |
| `REPEATABLE READ`  | Prevented   | Prevented           | Possible  |
| `SNAPSHOT`         | Prevented   | Prevented           | Prevented |
| `SERIALIZABLE`     | Prevented   | Prevented           | Prevented |

`READ COMMITTED` is the SQL Server default.

### READ COMMITTED

In standard `READ COMMITTED` behavior, a reader waits for uncommitted changes
and cannot read them. Shared locks protect the read.

When `READ_COMMITTED_SNAPSHOT` is `ON`, a statement reads a row version from
the committed state at statement start. It does not usually wait on shared
locks. Azure SQL Database and SQL database in Microsoft Fabric enable this
option by default.

### REPEATABLE READ

Other transactions cannot change data that the transaction already read until
the transaction ends.

It can have lower concurrency because shared locks stay held until transaction
end.

### SNAPSHOT

A snapshot is a consistent view of committed data at a point in time. A
`SNAPSHOT` transaction uses that view for its reads. It also sees its own
changes. Changes committed by other transactions after the snapshot starts
are not visible to it.

SQL Server establishes the transaction's snapshot when the transaction first
accesses data, not necessarily when `BEGIN TRANSACTION` runs. The database
must have `ALLOW_SNAPSHOT_ISOLATION` set to `ON` before the transaction starts.
If the transaction accesses multiple databases, each database must allow
snapshot isolation.

#### How row versions support a snapshot

Row versioning keeps earlier versions of changed rows. The engine does not copy
the whole database when a snapshot transaction starts. Instead, it uses the
current row or an earlier version that was committed at the snapshot point.
It ignores changes by other transactions that were uncommitted at that point,
even if they commit later.

For example, assume that order 42 has the committed status `Pending`:

| Step | Transaction A: `SNAPSHOT` | Transaction B |
|---|---|---|
| 1 | Reads order 42 and sees `Pending`. This establishes A's snapshot. | |
| 2 | | Updates order 42 to `Shipped` and commits. |
| 3 | Reads order 42 again and still sees `Pending`. | |
| 4 | Commits. | A new transaction can see `Shipped`. |

If B inserts a row after A's snapshot starts, A does not see that row. If B
deletes a row that A could see at the snapshot point, A can still see its
earlier version. If A updates a row itself, A sees its own new value.

#### Snapshot isolation and locks

A normal `SNAPSHOT` read uses row versions instead of shared data locks. It
generally does not block a writer, and a writer generally does not block it.
This does not mean that the transaction is lock-free. Updates still need
protection, and queries also use schema stability locks. Schema changes and
other special operations can cause waits.

#### Updating data and conflicts

A `SNAPSHOT` transaction can write data. However, the engine detects an update
conflict if the transaction attempts to update a row that another transaction
changed and committed after its snapshot started.

For example, in the timeline above, A sees `Pending` even after B commits
`Shipped`. If A then tries to update that same row, its transaction fails
with an update conflict. SQL Server rolls back the transaction. An application
can catch error 3960 and retry the entire transaction from a new snapshot when
that retry is safe for its business operation.

`SNAPSHOT` does not guarantee that all business rules remain true. Two
transactions can read the same set of rows and then update different rows.
For example, each can take a different on-call employee off duty after seeing
that two employees are available. Both updates can succeed and leave nobody
on call. This is called write skew. Use an appropriate constraint or
serialization strategy when a rule spans multiple rows.

#### SNAPSHOT compared with read committed snapshot

Both use row versions for normal reads, but their view points differ:

| Behavior | `SNAPSHOT` | `READ COMMITTED` with `READ_COMMITTED_SNAPSHOT` on |
|---|---|---|
| View of other transactions' changes | Committed state at transaction snapshot start | Committed state at each statement start |
| Repeated reads in one transaction | Same snapshot, plus its own changes | A later statement can see new commits |
| Database configuration | `ALLOW_SNAPSHOT_ISOLATION` must be on | `READ_COMMITTED_SNAPSHOT` must be on |
| Session isolation level | Explicitly select `SNAPSHOT` | Use `READ COMMITTED` |

The two database options are independent. Enabling read committed snapshot
does not select `SNAPSHOT` isolation for a transaction.

#### Read-only example

Connect to a test database that permits snapshot isolation and contains
`dbo.Orders`. Run the following in one session:

```sql
SET TRANSACTION ISOLATION LEVEL SNAPSHOT;
BEGIN TRANSACTION;

SELECT OrderID, Status
FROM dbo.Orders
WHERE OrderID = 42;
```

In a separate session, commit a change to order 42 in a test database. Then
run the following in the first session:

```sql
SELECT OrderID, Status
FROM dbo.Orders
WHERE OrderID = 42;

COMMIT TRANSACTION;
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
```

Both reads see the same snapshot if another session changes the order between
them. The final statement restores `READ COMMITTED` for the session. If the
batch fails, end any open transaction and restore the intended isolation level
before reusing the connection.

#### Version storage

The engine retains row versions while active transactions need them. Long
transactions can delay cleanup and increase storage use. Without accelerated
database recovery (ADR), SQL Server uses the version store in `tempdb` for
these versions. With ADR enabled, it uses the persistent version store in the
user database. Storage details can vary by product and feature.

### SERIALIZABLE

This is the strongest normal isolation level in this list. It prevents other
transactions from changing or inserting rows that could affect the query in
ways that violate serial execution.

It can require more locking and waiting.

## READ COMMITTED SNAPSHOT

Two settings are important:

| Setting | Changes |
|---|---|
| `READ_COMMITTED_SNAPSHOT` | Controls `READ COMMITTED` behavior |
| `ALLOW_SNAPSHOT_ISOLATION` | Allows transactions to use the `SNAPSHOT` level |

Check the settings for the current database:

```sql
SELECT
    is_read_committed_snapshot_on,
    snapshot_isolation_state_desc
FROM sys.databases
WHERE name = DB_NAME();
```

Check the snapshot isolation setting:

```sql
SELECT name, is_read_committed_snapshot_on
FROM sys.databases
WHERE name = DB_NAME();
```

## Optimized locking

Optimized locking is available in Azure SQL Database, Azure SQL Managed
Instance, SQL database in Microsoft Fabric, and SQL Server 2025.

It has two main parts:

- **Transaction ID locking:** A transaction uses a transaction ID lock to protect
  rows changed by the transaction. Individual row and page locks are released
  sooner.
- **Lock after qualification:** A query evaluates predicates with the latest
  committed row version instead of acquiring a lock first. This part requires
  read committed snapshot isolation.

For a large update, traditional locking may hold many row locks until transaction
end. Optimized locking may hold an `X` lock on the transaction resource and
release row and page locks soon after each row is changed.

Optimized locking:

- Reduces lock memory.
- Makes large write transactions less likely to escalate locks.
- Can reduce some deadlocks.
- Does not replace transaction isolation rules.
- Does not affect every object lock. It mainly affects data modification locks.

Azure SQL Database and SQL database in Microsoft Fabric enable optimized locking
by default. Azure SQL Managed Instance also enables it under its supported
service configurations.

Check whether it is enabled:

```sql
SELECT DATABASEPROPERTYEX(
    DB_NAME(),
    'IsOptimizedLockingOn'
) AS is_optimized_locking_enabled;
```

Check the related database settings:

```sql
SELECT
    database_id,
    name,
    is_accelerated_database_recovery_on,
    is_read_committed_snapshot_on,
    is_optimized_locking_on
FROM sys.databases
WHERE name = DB_NAME();
```

## Optimized locking and accelerated database recovery

Optimized locking requires accelerated database recovery to be enabled.
Read committed snapshot isolation provides the most benefit because it supports
lock after qualification.

This relationship can be important in DP-800 questions:

- Azure SQL Database already enables accelerated database recovery.
- Azure SQL Database also enables read committed snapshot isolation by default.
- Optimized locking is always enabled on Azure SQL Database.
- SQL Server 2025 can enable optimized locking per database.
- SQL Server 2022 and earlier do not provide this feature.

## Hints and special behavior

Lock hints can change statement behavior. The Database Engine offers hints such
as `NOLOCK`, `UPDLOCK`, `HOLDLOCK`, and `READCOMMITTEDLOCK`.

Prefer isolation levels for normal application design. Use hints only with a
clear and tested reason.

`NOLOCK` can read uncommitted data and is the same general behavior as
`READ UNCOMMITTED`. It can return inconsistent or changed data. Do not use it
when financial, inventory, or other correctness-critical results require a
committed view.

## DP-800 exam review

Use this decision pattern:

1. Is the required result a committed read or a consistent snapshot?
2. Must the read hold a consistent view across all statements?
3. Must the operation prevent inserts or changes by another transaction?
4. Is blocking or lock memory the reported problem?
5. Is the database on Azure SQL, Fabric, SQL Server, or SQL Managed Instance?
6. Is the feature available on that platform and enabled in that database?

The correct answer often depends on the isolation level, not on SQL syntax alone.
Optimized locking does not make every isolation level more concurrent. It mainly
reduces lock memory and lock duration for data modifications.

## Quick check

### Question 1

Which isolation level prevents dirty reads but allows nonrepeatable reads and
phantom reads?

**Answer:** `READ COMMITTED`.

### Question 2

What does a read committed snapshot isolation statement read?

**Answer:** A transactionally consistent row version as of statement start.
It does not use a shared lock for the normal read in this mode.

### Question 3

What does optimized locking reduce for a large update?

**Answer:** Long-held row and page locks, lock memory, lock escalation risk,
and some blocking.

### Question 4

Which settings provide the base for lock after qualification?

**Answer:** Accelerated database recovery and read committed snapshot isolation.
Read committed snapshot isolation is required for lock after qualification.

## Microsoft Learn sources

- [Transaction locking and row versioning guide](https://learn.microsoft.com/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide)
- [Optimized locking](https://learn.microsoft.com/sql/relational-databases/performance/optimized-locking)
- [SET TRANSACTION ISOLATION LEVEL](https://learn.microsoft.com/sql/t-sql/statements/set-transaction-isolation-level-transact-sql)
- [Snapshot isolation and row versioning](https://learn.microsoft.com/dotnet/framework/data/adonet/sql/snapshot-isolation-in-sql-server)
- [sys.dm_tran_locks](https://learn.microsoft.com/sql/relational-databases/system-dynamic-management-objects/sys-dm-tran-locks-transact-sql)
