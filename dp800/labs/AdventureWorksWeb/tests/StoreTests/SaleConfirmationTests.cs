using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StoreTests;

/// <summary>Posts a real sale. Run only on a local disposable restore named AdventureWorks2025_QA_{32 hex digits}.</summary>
[TestClass]
public sealed class SaleConfirmationTests
{
    /// <summary>Follow the sale response and refresh the saved order, then verify the committed SQL effects.</summary>
    [TestMethod]
    public async Task Place_SignedInAndRefreshConfirmationDetail_SavesExactlyOneSale()
    {
        var database = Environment.GetEnvironmentVariable("AW_TEST_SALE_DATABASE");
        if (string.IsNullOrWhiteSpace(database))
        {
            Assert.Inconclusive("Set AW_TEST_SALE_DATABASE to the name of a disposable local restore.");
        }
        Assert.IsTrue(Regex.IsMatch(database, @"\AAdventureWorks2025_QA_[0-9a-fA-F]{32}\z"),
            "Refusing to post a sale outside a disposable local QA database.");
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "localhost", InitialCatalog = database, IntegratedSecurity = true, TrustServerCertificate = true
        }.ConnectionString;
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = """
            SELECT TOP (1) p.ProductID, i.LocationID, i.Quantity, p.ListPrice,
              (SELECT COUNT_BIG(*) FROM Sales.SalesOrderHeader),
              (SELECT COUNT_BIG(*) FROM Sales.SalesOrderDetail),
              (SELECT SUM(CONVERT(bigint, Quantity)) FROM Production.ProductInventory)
            FROM Production.Product p JOIN Production.ProductInventory i ON p.ProductID=i.ProductID
            WHERE p.ProductNumber='ST-1401' AND i.Quantity>=1 ORDER BY i.LocationID
            """;
        int product, location, before;
        long headers, details, stock;
        decimal price;
        await using (var row = await cmd.ExecuteReaderAsync())
        {
            Assert.IsTrue(await row.ReadAsync(), "The sample must have stock for ST-1401.");
            product = row.GetInt32(0);
            location = row.GetInt16(1);
            before = row.GetInt16(2);
            price = row.GetDecimal(3);
            headers = row.GetInt64(4);
            details = row.GetInt64(5);
            stock = row.GetInt64(6);
        }

        using var site = new OrderTestSite(connection);
        using var client = site.Client(signedIn: true);
        Assert.IsTrue(site.Services.GetRequiredService<IConfiguration>().GetConnectionString("AdventureWorks") == connection,
            "The application must use the same disposable database as the SQL checks.");
        var counter = await client.GetStringAsync($"/staff?product={product}");
        var saleForm = Regex.Match(counter, "<form\\b[^>]*action=\"/operator/sale\"[^>]*>(.*?)</form>", RegexOptions.Singleline);
        Assert.IsTrue(saleForm.Success, "No sale form was rendered.");
        var ticket = Guid.Parse(HiddenValue(saleForm.Value, "ticket"));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = HiddenValue(saleForm.Value, "__RequestVerificationToken"),
            ["ticket"] = ticket.ToString(), ["product"] = HiddenValue(saleForm.Value, "product"),
            ["location"] = location.ToString(CultureInfo.InvariantCulture), ["account"] = "AW00011000",
            ["quantity"] = "1", ["shipping"] = "1"
        });
        using var sale = await client.PostAsync("/operator/sale", form);
        Assert.AreEqual(HttpStatusCode.Redirect, sale.StatusCode);
        Assert.IsNotNull(sale.Headers.Location);
        var confirmation = await client.GetStringAsync(sale.Headers.Location);
        var link = Regex.Match(confirmation, "href=\"(/staff/orders/(SO[0-9]+))\"");
        Assert.IsTrue(link.Success, "The confirmation must link to the saved order.");
        for (var read = 0; read < 2; ++read)
        {
            var detail = await client.GetStringAsync(link.Groups[1].Value);
            Assert.IsTrue(detail.Contains($"Order {link.Groups[2].Value}</h1>", StringComparison.Ordinal));
            Assert.IsTrue(detail.Contains("ST-1401", StringComparison.Ordinal));
        }

        cmd.CommandText = """
            SELECT h.SalesOrderNumber,h.TotalDue,d.ProductID,d.OrderQty,d.UnitPrice,i.Quantity,
              (SELECT COUNT_BIG(*) FROM Sales.SalesOrderHeader),
              (SELECT COUNT_BIG(*) FROM Sales.SalesOrderDetail),
              (SELECT SUM(CONVERT(bigint, Quantity)) FROM Production.ProductInventory)
            FROM Sales.SalesOrderHeader h JOIN Sales.SalesOrderDetail d ON h.SalesOrderID=d.SalesOrderID
            JOIN Production.ProductInventory i ON d.ProductID=i.ProductID AND i.LocationID=@location
            WHERE h.rowguid=@ticket
            """;
        cmd.Parameters.AddWithValue("@location", location);
        cmd.Parameters.AddWithValue("@ticket", ticket);
        await using var saved = await cmd.ExecuteReaderAsync();
        Assert.IsTrue(await saved.ReadAsync(), "No saved line for the submitted ticket.");
        Assert.AreEqual(link.Groups[2].Value, saved.GetString(0));
        Assert.AreEqual(price, saved.GetDecimal(1));
        Assert.AreEqual(product, saved.GetInt32(2));
        Assert.AreEqual((short)1, saved.GetInt16(3));
        Assert.AreEqual(price, saved.GetDecimal(4));
        Assert.AreEqual(before - 1, (int)saved.GetInt16(5));
        Assert.AreEqual(headers + 1, saved.GetInt64(6));
        Assert.AreEqual(details + 1, saved.GetInt64(7));
        Assert.AreEqual(stock - 1, saved.GetInt64(8));
        Assert.IsFalse(await saved.ReadAsync(), "More than one saved line for the submitted ticket.");
    }

    /// <summary>Read a hidden field without including its token or any page content in test diagnostics.</summary>
    private static string HiddenValue(string form, string name)
    {
        var field = Regex.Match(form, $"<input\\b[^>]*\\bname=\"{Regex.Escape(name)}\"[^>]*>");
        var value = Regex.Match(field.Value, "\\bvalue=\"([^\"]+)\"");
        Assert.IsTrue(value.Success, $"Missing sale field: {name}.");
        return WebUtility.HtmlDecode(value.Groups[1].Value);
    }
}
