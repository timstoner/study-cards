using System.Data;
using Microsoft.Data.SqlClient;

namespace AdventureWorksWeb.Store;

internal sealed record Product(int Id, string Sku, string Name, string Category, decimal Price, int Stock, string? Photo);
internal sealed record StockBin(short Id, string Name, string Shelf, byte Bin, short Quantity);
internal sealed record ShipMethod(int Id, string Name);
internal sealed record StockChange(int Product, short Location, short Original, short Quantity);
internal sealed record Sale(int Product, short Location, short Quantity, string Account, int Shipping, Guid Ticket);

internal sealed partial class StoreDatabase(IConfiguration config)
{
    private const string Sellable = """
        p.FinishedGoodsFlag=1 AND p.ListPrice>0 AND p.SellStartDate<=GETDATE()
        AND (p.SellEndDate IS NULL OR p.SellEndDate>GETDATE())
        AND EXISTS (SELECT 1 FROM Sales.SpecialOfferProduct o WHERE o.ProductID=p.ProductID AND o.SpecialOfferID=1)
        """;

    private SqlConnection Connection() => new(config.GetConnectionString("AdventureWorks")
        ?? throw new InvalidOperationException("Set ConnectionStrings:AdventureWorks."));

    internal async Task<List<Product>> Catalog(string search, int page, int? id = null)
    {
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = $"""
            SELECT p.ProductID,p.ProductNumber,p.Name,COALESCE(s.Name,'Other'),p.ListPrice,
                COALESCE((SELECT SUM(CONVERT(int,i.Quantity)) FROM Production.ProductInventory i WHERE i.ProductID=p.ProductID),0),
                (SELECT TOP (1) ph.ThumbNailPhoto FROM Production.ProductProductPhoto pp
                    JOIN Production.ProductPhoto ph ON ph.ProductPhotoID=pp.ProductPhotoID
                    WHERE pp.ProductID=p.ProductID AND ph.ThumbnailPhotoFileName NOT LIKE 'no_image%'
                    ORDER BY pp.[Primary] DESC,pp.ProductPhotoID)
            FROM Production.Product p LEFT JOIN Production.ProductSubcategory s ON s.ProductSubcategoryID=p.ProductSubcategoryID
            WHERE {Sellable} AND (@id IS NULL OR p.ProductID=@id)
                AND (CHARINDEX(@q,p.Name)>0 OR CHARINDEX(@q,p.ProductNumber)>0 OR CHARINDEX(@q,s.Name)>0 OR @q='')
            ORDER BY p.Name,p.ProductID OFFSET @offset ROWS FETCH NEXT 13 ROWS ONLY
            """;
        cmd.Parameters.Add("@q", SqlDbType.NVarChar, 100).Value = search;
        cmd.Parameters.Add("@offset", SqlDbType.BigInt).Value = (long)(page - 1) * 12;
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = (object?)id ?? DBNull.Value;
        return await Read(cmd, r => new Product(r.GetInt32(0), r.GetString(1), r.GetString(2),
            r.GetString(3), r.GetDecimal(4), r.GetInt32(5),
            r.IsDBNull(6) ? null : "data:image/gif;base64," + Convert.ToBase64String((byte[])r[6])));
    }

    internal async Task<List<StockBin>> Bins(int product)
    {
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT i.LocationID,l.Name,i.Shelf,i.Bin,i.Quantity FROM Production.ProductInventory i
            JOIN Production.Location l ON l.LocationID=i.LocationID WHERE i.ProductID=@p ORDER BY l.Name
            """;
        cmd.Parameters.Add("@p", SqlDbType.Int).Value = product;
        return await Read(cmd, r => new StockBin(r.GetInt16(0), r.GetString(1), r.GetString(2), r.GetByte(3), r.GetInt16(4)));
    }

    internal async Task<List<ShipMethod>> Methods()
    {
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT ShipMethodID,Name FROM Purchasing.ShipMethod ORDER BY Name";
        return await Read(cmd, r => new ShipMethod(r.GetInt32(0), r.GetString(1)));
    }

    private static async Task<List<T>> Read<T>(SqlCommand cmd, Func<SqlDataReader, T> map)
    {
        await cmd.Connection!.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        List<T> rows = [];
        while (await reader.ReadAsync())
        {
            rows.Add(map(reader));
        }
        return rows;
    }

    internal async Task<bool> SetCount(StockChange change)
    {
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE Production.ProductInventory SET Quantity=@qty,ModifiedDate=GETDATE()
            WHERE ProductID=@p AND LocationID=@loc AND Quantity=@old AND @qty>=0
            """;
        cmd.Parameters.Add("@qty", SqlDbType.SmallInt).Value = change.Quantity;
        cmd.Parameters.Add("@old", SqlDbType.SmallInt).Value = change.Original;
        cmd.Parameters.Add("@p", SqlDbType.Int).Value = change.Product;
        cmd.Parameters.Add("@loc", SqlDbType.SmallInt).Value = change.Location;
        await db.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    internal async Task<int> Place(Sale sale)
    {
        await using var db = Connection();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = $"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @price money,@customer int,@address int,@order int;
            SELECT @price=p.ListPrice FROM Production.Product p WHERE p.ProductID=@p AND {Sellable};
            SELECT TOP (1) @customer=c.CustomerID,@address=a.AddressID FROM Sales.Customer c
                JOIN Person.BusinessEntityAddress a ON a.BusinessEntityID=c.PersonID
                WHERE c.AccountNumber=@account AND c.StoreID IS NULL ORDER BY a.AddressID;
            IF @customer IS NULL THROW 50001,'No individual account with an address.',1;
            IF @price IS NULL OR @qty<=0 OR NOT EXISTS (SELECT 1 FROM Purchasing.ShipMethod WHERE ShipMethodID=@ship)
                THROW 50002,'Invalid order details.',1;
            UPDATE Production.ProductInventory SET Quantity=Quantity-@qty,ModifiedDate=GETDATE()
                WHERE ProductID=@p AND LocationID=@loc AND Quantity>=@qty;
            IF @@ROWCOUNT<>1 THROW 50003,'Insufficient stock.',1;
            INSERT Sales.SalesOrderHeader (DueDate,CustomerID,BillToAddressID,ShipToAddressID,ShipMethodID,rowguid)
                VALUES (DATEADD(day,7,GETDATE()),@customer,@address,@address,@ship,@ticket);
            SET @order=CONVERT(int,SCOPE_IDENTITY());
            INSERT Sales.SalesOrderDetail (SalesOrderID,OrderQty,ProductID,SpecialOfferID,UnitPrice)
                VALUES (@order,@qty,@p,1,@price);
            COMMIT;
            SELECT @order;
            """;
        cmd.Parameters.Add("@p", SqlDbType.Int).Value = sale.Product;
        cmd.Parameters.Add("@qty", SqlDbType.SmallInt).Value = sale.Quantity;
        cmd.Parameters.Add("@loc", SqlDbType.SmallInt).Value = sale.Location;
        cmd.Parameters.Add("@ship", SqlDbType.Int).Value = sale.Shipping;
        cmd.Parameters.Add("@account", SqlDbType.NVarChar, 20).Value = sale.Account;
        cmd.Parameters.Add("@ticket", SqlDbType.UniqueIdentifier).Value = sale.Ticket;
        await db.OpenAsync();
        return (int)(await cmd.ExecuteScalarAsync())!;
    }
}
