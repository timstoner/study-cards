using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace AdventureWorksWeb.Store;

internal sealed record OrderSummary(string Number, DateTime Date, byte Status, string Account, decimal TotalDue)
{
    internal string StatusName => Status switch
    {
        1 => "In process", 2 => "Approved", 3 => "Backordered", 4 => "Rejected",
        5 => "Shipped", 6 => "Cancelled", _ => "Unknown"
    };
}

internal sealed record OrderLine(string ProductNumber, short Quantity, decimal UnitPrice, decimal Discount, decimal LineTotal);
internal sealed record OrderDetail(OrderSummary Summary, string BillingAddress, string ShippingAddress,
    string ShippingMethod, decimal SubTotal, decimal Tax, decimal Freight, IReadOnlyList<OrderLine> Lines);

internal sealed partial class StoreDatabase
{
    internal const int OrdersPerPage = 12;

    // Use the identity key for lookup, but accept only the full sales order number.
    internal static bool TryOrderId(string? number, out int id)
    {
        id = 0;
        return number is { Length: >= 3 and <= 12 } && number.StartsWith("SO", StringComparison.OrdinalIgnoreCase)
            && number[2] != '0' && int.TryParse(number.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && string.Equals(number, $"SO{id}", StringComparison.OrdinalIgnoreCase);
    }

    // The extra row indicates whether the next page exists without a separate count query.
    internal async Task<List<OrderSummary>> Orders(string? account, int page)
    {
        account = account?.Trim();
        if (account?.Length > 20 || page < 1) return [];
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT h.SalesOrderNumber,h.OrderDate,h.Status,c.AccountNumber,h.TotalDue
            FROM Sales.SalesOrderHeader h
            JOIN Sales.Customer c ON c.CustomerID=h.CustomerID
            WHERE @account='' OR c.AccountNumber=@account
            ORDER BY h.OrderDate DESC,h.SalesOrderID DESC
            OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
            """;
        cmd.Parameters.Add("@account", SqlDbType.VarChar, 20).Value = account ?? "";
        cmd.Parameters.Add("@offset", SqlDbType.BigInt).Value = (long)(page - 1) * OrdersPerPage;
        cmd.Parameters.Add("@take", SqlDbType.Int).Value = OrdersPerPage + 1;
        return await Read(cmd, ReadSummary);
    }

    // The list and detail projections share the first five columns.
    private static OrderSummary ReadSummary(SqlDataReader r) =>
        new(r.GetString(0), r.GetDateTime(1), r.GetByte(2), r.GetString(3), r.GetDecimal(4));

    // Read saved charges and all lines, including products that left the catalog.
    internal async Task<OrderDetail?> Order(string number)
    {
        if (!TryOrderId(number, out var id)) return null;
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            WITH Addresses AS (
                SELECT a.AddressID, CONCAT_WS(', ',a.AddressLine1,NULLIF(a.AddressLine2,''),
                    a.City,s.Name,a.PostalCode,r.Name) AS FullAddress
                FROM Person.Address a
                JOIN Person.StateProvince s ON s.StateProvinceID=a.StateProvinceID
                JOIN Person.CountryRegion r ON r.CountryRegionCode=s.CountryRegionCode
            )
            SELECT h.SalesOrderNumber,h.OrderDate,h.Status,c.AccountNumber,h.TotalDue,
                b.FullAddress,a.FullAddress,m.Name,h.SubTotal,h.TaxAmt,h.Freight
            FROM Sales.SalesOrderHeader h
            JOIN Sales.Customer c ON c.CustomerID=h.CustomerID
            JOIN Addresses b ON b.AddressID=h.BillToAddressID
            JOIN Addresses a ON a.AddressID=h.ShipToAddressID
            JOIN Purchasing.ShipMethod m ON m.ShipMethodID=h.ShipMethodID
            WHERE h.SalesOrderID=@id;

            SELECT p.ProductNumber,d.OrderQty,d.UnitPrice,d.UnitPriceDiscount,d.LineTotal
            FROM Sales.SalesOrderDetail d
            JOIN Production.Product p ON p.ProductID=d.ProductID
            WHERE d.SalesOrderID=@id ORDER BY d.SalesOrderDetailID;
            """;
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
        await db.OpenAsync();
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        List<OrderLine> lines = [];
        var order = new OrderDetail(ReadSummary(r), r.GetString(5), r.GetString(6), r.GetString(7),
            r.GetDecimal(8), r.GetDecimal(9), r.GetDecimal(10), lines);
        await r.NextResultAsync();
        while (await r.ReadAsync())
        {
            lines.Add(new(r.GetString(0), r.GetInt16(1), r.GetDecimal(2), r.GetDecimal(3), r.GetDecimal(4)));
        }
        return order;
    }
}
