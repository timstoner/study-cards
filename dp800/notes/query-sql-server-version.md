# Query the SQL Server version

Connect to the SQL Server instance or Azure SQL database you want to inspect.
Run this read-only query:

```sql
SELECT @@VERSION AS version_information;
```

The result is one text value. For SQL Server, it includes the version, build,
edition, and operating system information.

## Get separate version fields

Use `SERVERPROPERTY` when you need individual values:

```sql
SELECT
    SERVERPROPERTY('ProductVersion') AS product_version,
    SERVERPROPERTY('ProductLevel') AS product_level,
    SERVERPROPERTY('ProductUpdateLevel') AS update_level,
    SERVERPROPERTY('Edition') AS edition,
    SERVERPROPERTY('EngineEdition') AS engine_edition;
```

`ProductVersion` includes the build number. `ProductUpdateLevel` identifies a
cumulative update when applicable. A property can return `NULL` when it does
not apply or is not supported.

For SQL Server, major version `16` identifies SQL Server 2022, and major
version `17` identifies SQL Server 2025. Do not compare Azure SQL Database
engine version numbers directly with SQL Server version numbers. They are
separate products with different build numbering.

## Database compatibility level

The compatibility level is a database setting that controls certain database
behaviors. It is not the installed engine version. To see it for the current
database, run:

```sql
SELECT name, compatibility_level
FROM sys.databases
WHERE name = DB_NAME();
```

## Microsoft Learn sources

- [@@VERSION](https://learn.microsoft.com/en-us/sql/t-sql/functions/version-transact-sql-configuration-functions)
- [SERVERPROPERTY](https://learn.microsoft.com/en-us/sql/t-sql/functions/serverproperty-transact-sql)
- [View or change a database's compatibility level](https://learn.microsoft.com/en-us/sql/relational-databases/databases/view-or-change-the-compatibility-level-of-a-database)
