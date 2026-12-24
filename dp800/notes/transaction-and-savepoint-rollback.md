# Full rollback and savepoint rollback

## The difference

A transaction is a group of database changes treated as one unit. A rollback
undoes changes that the transaction has not committed.

A full rollback undoes all changes in the current transaction and ends it.
A savepoint rollback undoes changes made after a named point in the transaction.
The transaction stays open, and its earlier changes remain uncommitted.

| Question | Full rollback | Savepoint rollback |
|---|---|---|
| Command | `ROLLBACK TRANSACTION` | `ROLLBACK TRANSACTION SavepointName` |
| Changes undone | Changes since the outermost transaction began | Changes after the named savepoint |
| Earlier changes | Undone | Remain part of the open transaction |
| Transaction afterward | Ended | Still open |
| `@@TRANCOUNT` afterward | Set to `0` | Unchanged |
| Next step | Start a new transaction if needed | Commit, continue, or fully roll back |

These rules apply to SQL Server, Azure SQL Database, Azure SQL Managed
Instance, and SQL database in Microsoft Fabric. Other SQL products can have
different transaction syntax.

## Timeline

Assume a local transaction makes three changes:

1. Begin the transaction.
2. Make change A.
3. Set savepoint `AfterA`.
4. Make changes B and C.
5. Roll back to `AfterA`.

After step 5, changes B and C are undone. Change A is still part of the open
transaction. It is not committed yet.

If the transaction now commits, change A is kept. If it fully rolls back
instead, change A is undone too. A savepoint is not a commit.

## Example

Run this example only in a separate test session with no active transaction.
It creates and changes a temporary table. It ends with a full rollback, so the
example does not commit its test rows.

```sql
CREATE TABLE #RollbackExample
(
    ChangeName varchar(20) NOT NULL
);

BEGIN TRANSACTION;

INSERT INTO #RollbackExample (ChangeName) VALUES ('A');
SAVE TRANSACTION AfterA;
INSERT INTO #RollbackExample (ChangeName) VALUES ('B');
INSERT INTO #RollbackExample (ChangeName) VALUES ('C');

ROLLBACK TRANSACTION AfterA;

SELECT ChangeName FROM #RollbackExample;
SELECT @@TRANCOUNT AS transaction_count;

ROLLBACK TRANSACTION;

SELECT ChangeName FROM #RollbackExample;
SELECT @@TRANCOUNT AS transaction_count;

DROP TABLE #RollbackExample;
```

After the savepoint rollback, the first query returns `A` and the transaction
count is `1`. After the full rollback, the second query returns no rows and
the transaction count is `0`. The table was created before the transaction,
so the rollback does not remove it.

This example assumes all statements succeed. If an error interrupts the batch,
make sure that the test session has no open transaction before closing it or
running the example again.

## When a savepoint rollback is not allowed

Some errors leave a transaction uncommittable. An uncommittable transaction
cannot commit or roll back to a savepoint. It needs a full rollback.

`XACT_STATE()` reports the transaction state for the current session:

| Result | Meaning |
|---|---|
| `1` | A transaction is active and can commit. |
| `0` | No user transaction is active. |
| `-1` | A transaction is active but cannot commit or roll back to a savepoint. |

Even when the result is `1`, the named savepoint must exist and the transaction
must support savepoints. `@@TRANCOUNT` reports transaction nesting, but it does
not tell you whether the transaction can commit.

Savepoints are not supported in distributed transactions. This includes local
transactions promoted to distributed transactions. Some errors end the
transaction automatically, so there is no savepoint to return to.

## Locks and other effects

A full rollback releases transaction resources, including its locks. A
savepoint rollback releases locks acquired after the savepoint, except for
locks that escalated or converted. Those locks remain and do not revert to
their earlier mode. The open transaction can therefore continue to block
other work.

Rollback does not restore changes to local variables or table variables. Do not
assume that every effect outside the database transaction is undone.

## Savepoints and nested transactions

SQL Server does not provide independently manageable nested transactions.
An inner `COMMIT` only reduces `@@TRANCOUNT`. It does not commit the work
independently of the outer transaction.

A full `ROLLBACK` undoes work back to the outermost `BEGIN TRANSACTION`.
To undo only later work while leaving the transaction open, use a savepoint
and name it in the rollback. If a savepoint name is reused, rollback selects
the most recent savepoint with that name. Savepoint names are case-sensitive.

## Microsoft Learn sources

- [SAVE TRANSACTION](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/save-transaction-transact-sql)
- [ROLLBACK TRANSACTION](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/rollback-transaction-transact-sql)
- [XACT_STATE](https://learn.microsoft.com/en-us/sql/t-sql/functions/xact-state-transact-sql)
- [TRY...CATCH](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/try-catch-transact-sql)
