# SQL Server collations

## What is a collation?

A collation is a set of rules for comparing and sorting text. It can determine
whether SQL Server treats uppercase and lowercase letters as equal. It can also
determine whether letters with and without accents compare as equal.

Collation affects operations such as `=`, `JOIN`, `LIKE`, `GROUP BY`, and
`ORDER BY`. It also affects which values a unique index treats as duplicates.
For example, a case-insensitive unique index on a text column can reject
`Alice` if it already contains `alice`.

For `char` and `varchar`, the collation also determines the encoding used to
store text. Encoding is the way characters are represented as bytes. A UTF-8
collation lets these types store Unicode text using UTF-8. `nchar` and
`nvarchar` use Unicode storage rather than the `varchar` code page.

## Read a collation name

Consider `Latin1_General_100_CI_AS_SC_UTF8`:

| Part | Meaning |
|---|---|
| `Latin1_General` | The family of language and sorting rules. |
| `100` | The version of the sorting rules. |
| `CI` | Case-insensitive: `A` and `a` compare as equal. |
| `AS` | Accent-sensitive: `e` and `é` compare as different. |
| `SC` | Supports supplementary Unicode characters. |
| `UTF8` | Uses UTF-8 encoding for `char` and `varchar`. |

Other common suffixes include `CS` for case-sensitive, `AI` for
accent-insensitive, and `BIN2` for binary-code-point comparison. Binary
collations use different comparison rules from linguistic collations.

These read-only examples return `1` when the values compare as equal:

```sql
SELECT
    CASE WHEN N'A' COLLATE Latin1_General_100_CI_AS = N'a'
         THEN 1 ELSE 0 END AS case_insensitive,
    CASE WHEN N'A' COLLATE Latin1_General_100_CS_AS = N'a'
         THEN 1 ELSE 0 END AS case_sensitive,
    CASE WHEN N'e' COLLATE Latin1_General_100_CI_AS = N'é'
         THEN 1 ELSE 0 END AS accent_sensitive,
    CASE WHEN N'e' COLLATE Latin1_General_100_CI_AI = N'é'
         THEN 1 ELSE 0 END AS accent_insensitive;
```

The expected results are `1`, `0`, `0`, and `1`, in that order. The `N` prefix
marks a Unicode string literal. `COLLATE` sets the comparison rules for the
expression.

## Where a collation is set

| Level | Purpose |
|---|---|
| Server | Default for system databases and new user databases on an instance. |
| Database | Default for new character columns that do not specify a collation. |
| Column | Rules for a particular character column. |
| Expression | Rules specified for a particular expression in a query. |

There is no separate table-level collation setting in SQL Server. A table can
contain text columns with different collations. The database supplies a default
when a new text column does not name one.

The defaults do not require all levels to match. A database can use a
different collation from the server. A column can use a different collation
from the database. An expression can explicitly select another collation for
one operation.

## Server collation

An instance is a running installation of the SQL Server Database Engine. On
SQL Server, the server collation is chosen during installation. It becomes
the default for system databases and for new user databases that do not specify
another collation. It also affects instance-level names and other behavior.

On Azure SQL Managed Instance, the server collation is chosen when the
instance is created and cannot be changed afterward. On Azure SQL Database,
you cannot set the logical server collation. You can choose a data collation
and a separate catalog collation when you create a database. The catalog
collation controls system metadata, including object identifiers.

On SQL Server or Azure SQL Managed Instance, view the server collation:

```sql
SELECT SERVERPROPERTY('Collation') AS server_collation;
```

## Database collation

A database collation supplies the default for new character columns. It also
supplies the collation for string literals and variables in the applicable
database context. On SQL Server, it also affects database object identifiers,
such as table names. Azure SQL Database can use a separate catalog collation
for identifiers.

View the current database's data collation:

```sql
SELECT
    name,
    collation_name
FROM sys.databases
WHERE name = DB_NAME();
```

Changing the database default does not change existing user table columns.
Those columns retain their existing collations. New columns without an
explicit collation use the new default.

Do not assume that every product supports the same change operation.
`ALTER DATABASE ... COLLATE` is not supported on Azure SQL Database.

## Column collation

A character column has its own collation. At creation, it uses the database
default unless the column definition specifies another collation. Different
character columns in the same table can use different rules.

For example, a `DisplayName` column can use `Latin1_General_100_CI_AS`, while
an `AccountCode` column uses `Latin1_General_100_CS_AS`. In that example,
`ABC` and `abc` compare as equal in `DisplayName`, but not in `AccountCode`.
The original letter case remains stored in either column.

View the collations of character columns in user tables in the current
database:

```sql
SELECT
    s.name AS schema_name,
    t.name AS table_name,
    c.name AS column_name,
    c.collation_name
FROM sys.columns AS c
JOIN sys.tables AS t ON c.object_id = t.object_id
JOIN sys.schemas AS s ON t.schema_id = s.schema_id
WHERE c.collation_name IS NOT NULL
ORDER BY s.name, t.name, c.column_id;
```

Results depend on your metadata permissions. A non-character column does not
have a character collation and reports `NULL` in `sys.columns`.

## Expression collation and conflicts

An expression can specify a collation with `COLLATE`. This changes the rules
for that expression, not the column definition or stored text.

When a column is compared with a string literal, the column collation normally
takes precedence. An explicit `COLLATE` on an expression takes precedence
over an implicit column collation. Two column expressions with different
collations can cause a conflict in a comparison or join.

For example, the following query applies the current database default to the
right-hand expression. The names are illustrative:

```sql
SELECT a.CustomerName, b.CustomerName
FROM dbo.Customers AS a
JOIN dbo.ImportedCustomers AS b
    ON a.CustomerName = b.CustomerName COLLATE database_default;
```

The explicit collation supplies the comparison rules for both expressions.
It can change which values compare as equal. Choose rules that fit the business
requirement and account for any encoding conversion. Applying a collation in
a query can also affect the execution plan, so inspect performance for
important queries.

## Temporary tables

On SQL Server and Azure SQL Managed Instance, temporary tables use `tempdb`.
Their text columns normally use the `tempdb` default unless a collation is
specified. A user database can have a different default, which can cause a
conflict when a query joins a temporary column to a permanent column.

In a temporary table definition, `COLLATE database_default` can use the
current user database's default instead. This does not guarantee a match when
the permanent column explicitly uses a different collation.

## Changing a collation

Plan changes before applying them to existing data. Different comparison rules
can make previously distinct values compare as equal. This can affect unique
indexes and application results. A change to a column can also be blocked by
indexes or other dependencies, and can affect availability on large tables.
Changing a `varchar` collation can involve a change in encoding and possible
data conversion.

## Microsoft Learn sources

- [Collation and Unicode support](https://learn.microsoft.com/en-us/sql/relational-databases/collations/collation-and-unicode-support)
- [Set or change the server collation](https://learn.microsoft.com/en-us/sql/relational-databases/collations/set-or-change-the-server-collation)
- [Set or change the database collation](https://learn.microsoft.com/en-us/sql/relational-databases/collations/set-or-change-the-database-collation)
- [Set or change the column collation](https://learn.microsoft.com/en-us/sql/relational-databases/collations/set-or-change-the-column-collation)
- [Collation precedence](https://learn.microsoft.com/en-us/sql/t-sql/statements/collation-precedence-transact-sql)
- [COLLATE](https://learn.microsoft.com/en-us/sql/t-sql/statements/collations)
