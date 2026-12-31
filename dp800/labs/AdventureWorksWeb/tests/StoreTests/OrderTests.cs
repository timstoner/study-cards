using System.Transactions;
using AdventureWorksWeb.Store;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StoreTests;

/// <summary>Exercises the AdventureWorks order triggers and inventory rules inside a rolled-back transaction.</summary>
[TestClass]
public sealed class OrderTests
{
    /// <summary>Verifies that a sale uses the database price and changes only the selected stock count.</summary>
    [TestMethod]
    public async Task Place_StockAvailable_SavesOrderAndDecrementsCount()
    {
        var connection = Environment.GetEnvironmentVariable("AW_TEST_CONNECTION");
        if (string.IsNullOrEmpty(connection))
        {
            Assert.Inconclusive("Set AW_TEST_CONNECTION to an AdventureWorks2025 lab database.");
        }
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AdventureWorks"] = connection
        }).Build();
        var db = new StoreDatabase(config);
        using var rollback = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
        var catalog = await db.Catalog("ST-1401", 1);
        var product = catalog.Single();
        var bins = await db.Bins(product.Id);
        var bin = bins.First(b => b.Quantity > 0);
        var sale = new Sale(product.Id, bin.Id, 1, "AW00011000", 1, Guid.NewGuid());
        var id = await db.Place(sale);
        var updated = await db.Bins(product.Id);
        Assert.AreEqual(bin.Quantity - 1, updated.Single(b => b.Id == bin.Id).Quantity);
        var stale = new StockChange(product.Id, bin.Id, bin.Quantity, 0);
        Assert.IsFalse(await db.SetCount(stale));
        var correction = stale with { Original = (short)(bin.Quantity - 1), Quantity = bin.Quantity };
        Assert.IsTrue(await db.SetCount(correction));

        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = "SELECT TotalDue FROM Sales.SalesOrderHeader WHERE SalesOrderID=@id AND rowguid=@ticket";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@ticket", sale.Ticket);
        Assert.AreEqual(product.Price, (decimal)(await cmd.ExecuteScalarAsync())!);
    }
}
