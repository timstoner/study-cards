using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StoreTests;

/// <summary>Compares staff HTTP pages to independent SELECTs on an opt-in AdventureWorks2025 sample.</summary>
[TestClass]
public sealed class SavedOrderTests
{
    /// <summary>Use the same disposable fixture as the existing integration suite, never a default app connection.</summary>
    private static string TestConnection()
    {
        var connection = Environment.GetEnvironmentVariable("AW_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Assert.Inconclusive("Set AW_TEST_CONNECTION to a disposable AdventureWorks2025 sample.");
        }
        return connection;
    }

    /// <summary>Anonymous catalog search returns a matching sample product, not just a public shell.</summary>
    [TestMethod]
    public async Task Search_SignedOutWithSampleDatabase_ShowsMatchingProduct()
    {
        using var site = new OrderTestSite(TestConnection());
        using var client = site.Client();
        var html = await client.GetStringAsync("/?q=ST-1401");
        Assert.IsTrue(html.Contains(">ST-1401</span>", StringComparison.Ordinal));
    }

    /// <summary>Check the rendered pages, so the extra row used to enable Next cannot leak into the results.</summary>
    [TestMethod]
    public async Task Orders_AdjacentPagesAndAccountFilter_MatchSavedOrderSequence()
    {
        var connection = TestConnection();
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        using var site = new OrderTestSite(connection);
        using var client = site.Client(signedIn: true);

        await using var query = sql.CreateCommand();
        query.CommandText = """
            SELECT TOP (24) h.SalesOrderNumber,c.AccountNumber
            FROM Sales.SalesOrderHeader h JOIN Sales.Customer c ON c.CustomerID=h.CustomerID
            ORDER BY h.OrderDate DESC,h.SalesOrderID DESC
            """;
        List<string> expected = [];
        string? account = null;
        await using (var rows = await query.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
            {
                expected.Add(rows.GetString(0));
                account ??= rows.GetString(1);
            }
        }
        Assert.AreEqual(24, expected.Count, "The sample must contain two full pages.");
        var first = await client.GetStringAsync("/staff/orders");
        var second = await client.GetStringAsync("/staff/orders?page=2");
        CollectionAssert.AreEqual(expected.Take(12).ToArray(), OrderLinks(first));
        CollectionAssert.AreEqual(expected.Skip(12).ToArray(), OrderLinks(second));

        query.CommandText = """
            SELECT TOP (12) h.SalesOrderNumber
            FROM Sales.SalesOrderHeader h JOIN Sales.Customer c ON c.CustomerID=h.CustomerID
            WHERE c.AccountNumber=@account ORDER BY h.OrderDate DESC,h.SalesOrderID DESC
            """;
        query.Parameters.AddWithValue("@account", account!);
        expected.Clear();
        await using (var rows = await query.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync()) expected.Add(rows.GetString(0));
        }
        var filtered = await client.GetStringAsync($"/staff/orders?account={Uri.EscapeDataString(account!)}");
        CollectionAssert.AreEqual(expected.ToArray(), OrderLinks(filtered));
    }

    /// <summary>Pick a real retired product with a historical price different from its catalog price; no mutation needed.</summary>
    [TestMethod]
    public async Task Open_HistoricalOrder_ShowsSavedLinesAddressesAndTotalsOnRefresh()
    {
        var connection = TestConnection();
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var query = sql.CreateCommand();
        query.CommandText = """
            SELECT TOP (1) h.SalesOrderID,h.SalesOrderNumber,h.OrderDate,h.Status,c.AccountNumber,
                   b.AddressLine1,s.AddressLine1,m.Name,h.SubTotal,h.TaxAmt,h.Freight,h.TotalDue
            FROM Sales.SalesOrderHeader h JOIN Sales.Customer c ON c.CustomerID=h.CustomerID
            JOIN Person.Address b ON b.AddressID=h.BillToAddressID
            JOIN Person.Address s ON s.AddressID=h.ShipToAddressID
            JOIN Purchasing.ShipMethod m ON m.ShipMethodID=h.ShipMethodID
            WHERE EXISTS (SELECT 1 FROM Sales.SalesOrderDetail d JOIN Production.Product p ON p.ProductID=d.ProductID
                          WHERE d.SalesOrderID=h.SalesOrderID AND p.SellEndDate<=GETDATE() AND p.ListPrice<>d.UnitPrice)
            ORDER BY CASE WHEN h.BillToAddressID<>h.ShipToAddressID THEN 0 ELSE 1 END,h.SalesOrderID
            """;
        using var site = new OrderTestSite(connection);
        using var client = site.Client(signedIn: true);
        string path, detail;
        int id;
        await using (var row = await query.ExecuteReaderAsync())
        {
            Assert.IsTrue(await row.ReadAsync(), "Expected a discontinued sample line with a historical price.");
            id = row.GetInt32(0);
            path = $"/staff/orders/{row.GetString(1)}";
            var confirmation = await client.GetStringAsync($"/staff?saved={id}");
            Assert.IsTrue(confirmation.Contains($"href=\"{path}\"", StringComparison.Ordinal));
            detail = WebUtility.HtmlDecode(await client.GetStringAsync(path));
            var statuses = new[] { "", "In process", "Approved", "Backordered", "Rejected", "Shipped", "Cancelled" };
            foreach (var field in new[] { row.GetString(1), row.GetDateTime(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                statuses[row.GetByte(3)], row.GetString(4), row.GetString(7) })
            {
                Assert.IsTrue(detail.Contains(field, StringComparison.Ordinal), "Missing saved order header field.");
            }
            Assert.IsTrue(detail.Contains($"Billing address</h2><p>{row.GetString(5)}", StringComparison.Ordinal));
            Assert.IsTrue(detail.Contains($"Shipping address</h2><p>{row.GetString(6)}", StringComparison.Ordinal));
            string[] labels = ["Subtotal", "Tax", "Freight", "Total due"];
            for (var i = 0; i < labels.Length; ++i)
            {
                var amount = Money(row.GetDecimal(8 + i));
                Assert.IsTrue(Regex.IsMatch(detail, $@"<dt>{labels[i]}</dt>\s*<dd>(?:<strong>)?{Regex.Escape(amount)}<"));
            }
        }
        query.CommandText = """
            SELECT p.ProductNumber,d.OrderQty,d.UnitPrice,d.UnitPriceDiscount,d.LineTotal
            FROM Sales.SalesOrderDetail d JOIN Production.Product p ON p.ProductID=d.ProductID
            WHERE d.SalesOrderID=@id ORDER BY d.SalesOrderDetailID
            """;
        query.Parameters.AddWithValue("@id", id);
        List<string> cells = [];
        await using (var rows = await query.ExecuteReaderAsync())
        {
            while (await rows.ReadAsync())
            {
                cells.AddRange([rows.GetString(0), rows.GetInt16(1).ToString(CultureInfo.InvariantCulture),
                    Money(rows.GetDecimal(2)), rows.GetDecimal(3).ToString("0.##%", CultureInfo.InvariantCulture),
                    Money(rows.GetDecimal(4))]);
            }
        }
        var refresh = WebUtility.HtmlDecode(await client.GetStringAsync(path));
        foreach (var html in new[] { detail, refresh })
        {
            var actual = Regex.Matches(html, @"<td>([^<]*)</td>").Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEqual(cells.ToArray(), actual);
        }
    }

    /// <summary>A valid but absent number must render a way back, not an outage or an empty order.</summary>
    [TestMethod]
    public async Task Open_UnusedOrderNumber_ShowsNotFoundAndSearchLink()
    {
        var connection = TestConnection();
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var query = sql.CreateCommand();
        query.CommandText = "SELECT MAX(SalesOrderID)+1 FROM Sales.SalesOrderHeader";
        var id = (int)(await query.ExecuteScalarAsync())!;
        using var site = new OrderTestSite(connection);
        using var client = site.Client(signedIn: true);
        var html = await client.GetStringAsync($"/staff/orders/SO{id}");
        Assert.IsTrue(html.Contains("Order not found", StringComparison.Ordinal));
        Assert.IsTrue(html.Contains("href=\"/staff/orders\"", StringComparison.Ordinal));
    }

    /// <summary>Read only order-detail links, in display order.</summary>
    private static string[] OrderLinks(string html) => Regex.Matches(html, "href=\"/staff/orders/(SO[0-9]+)\"")
        .Select(m => m.Groups[1].Value).ToArray();

    /// <summary>Keep the precision of stored amounts beyond cents.</summary>
    private static string Money(decimal value) => value.ToString("$#,0.00########", CultureInfo.InvariantCulture);
}
