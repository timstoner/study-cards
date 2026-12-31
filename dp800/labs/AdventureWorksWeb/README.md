# AdventureWorks cycle supply

The public catalog shows products, prices, and stock from AdventureWorks2025.
At the staff counter, an operator can place a single-product order or correct a location's stock count.
The app does not create tables, run migrations, or seed data.

## Run locally

Install the .NET 10 SDK. Start the local SQL Server instance that hosts AdventureWorks2025.
The development configuration uses your Windows account and the default local SQL Server instance.
For a named instance, override `ConnectionStrings__AdventureWorks` in your environment.

In PowerShell 7, run these commands from the project directory:

```powershell
$env:Operator__Password = Read-Host 'Set the lab operator password' -MaskInput
dotnet run --launch-profile https
```

Open <https://localhost:7006>. Search by product name, number, or category.
Select **Open at staff counter** to work on that product. Without a configured password, staff sign-in fails.
When you finish, close the shell or run `Remove-Item Env:\Operator__Password`.

## Enter an order

Use an existing individual customer account, such as `AW00011000` in the sample database.
Choose a stock location, shipping method, and quantity. Select **Place sales order**.
The app saves the order header and detail and deducts stock in one transaction.
The database trigger calculates the subtotal. A repeat submission of the same ticket cannot create another order.

The lab uses the customer's lowest saved address ID for both billing and shipping.
Orders are due in seven days. The lab does not apply promotions, charge tax or freight, or take payment.
Stock corrections replace the count only if it still matches the value the operator opened.

## Find and verify an order (ORD-01)

Sign in to the staff counter and select **Orders**. The list shows 12 orders per page, newest first.
Orders with the same date appear in descending order by sales order ID.
Enter a full sales order number to open one order, or enter a customer account to filter the list.
The detail page uses the addresses and shipping method referenced by the order.
It reads charges from the sales tables, not from current catalog prices.

The staff-only routes are `GET /staff/orders?account={account}&page={page}` and `GET /staff/orders/{number}`.
Exact lookup uses `GET /staff/orders?number={number}`. It opens the same detail page as the confirmation link.
The corresponding `StoreDatabase` methods are `Orders(string? account, int page)` and `Order(string number)`.
No new tables or configuration values are needed.

Use a disposable AdventureWorks2025 database for the following acceptance checks:

1. Place a sale. Open the linked order number in the confirmation. Refresh the detail page. Confirm that the database contains only one new order and one stock deduction.
2. Find the same order by number and by customer account. Compare two adjacent pages with the SQL rows sorted by `OrderDate DESC, SalesOrderID DESC`.
3. Compare the number, date, status, account, addresses, and shipping method with the order and its referenced records.
4. Open a historical order that contains a discontinued product. Compare every product number, quantity, unit price, discount, and line total with the saved details.
5. Change a product's catalog price in the disposable copy. Reload the order. Compare subtotal, tax, freight, and total due with `Sales.SalesOrderHeader`. The order amounts must not change.
6. Look up an unused order number. Use the not-found link to return to search.
7. Sign out. Open the list and detail URLs directly. Both must require sign-in and return no order data.

To run all SQL tests, restore AdventureWorks2025 to a disposable database on `localhost`.
Use `AdventureWorks2025_QA_` followed by 32 hexadecimal digits as its name. Do not share this copy with other sessions.
Set `AW_TEST_SALE_DATABASE` to that database name and `AW_TEST_CONNECTION` to the connection string for the same copy.
The sale confirmation test uses Windows authentication. It commits one sale and deducts one unit each time it runs.
The separate stock correction test rolls back its changes.

Run `dotnet test .\tests\StoreTests -c Release`. Make sure that no SQL tests were skipped.

## Deploy to Azure App Service

Use an App Service web app with the .NET 10 runtime and HTTPS Only enabled.
Use a private network connection to SQL Server, or host a compatible database copy within reach of App Service.
`localhost` in Azure refers to the web app, not your workstation.

In App Service environment variables, set `ConnectionStrings__AdventureWorks` and `Operator__Password`.
Store secrets in Key Vault and use App Service references when possible.
Use an encrypted SQL connection with a trusted server certificate. Do not copy the development certificate setting to Azure.
Grant the database identity read access to the catalog, customer address, shipping, and stock data.
For order lookup, grant read access to `Sales.SalesOrderHeader`, `Sales.SalesOrderDetail`, `Sales.Customer`, `Production.Product`,
`Person.Address`, `Person.StateProvince`, `Person.CountryRegion`, and `Purchasing.ShipMethod`.
Grant only the writes it needs: insert sales headers and details, and update inventory counts and modification dates.
Keep the AdventureWorks triggers enabled.

From the project directory, publish and deploy to your existing web app:

```powershell
dotnet publish -c Release
Compress-Archive -Path .\bin\Release\net10.0\publish\* -DestinationPath .\deploy.zip -Force
az webapp deploy --resource-group <resource-group> --name <web-app> --src-path .\deploy.zip --type zip
```

Open the deployed catalog before signing in to the staff counter.
The shared password is for this lab. Use individual staff identities before using this app for real sales.

References: [Deploy an ASP.NET web app](https://learn.microsoft.com/azure/app-service/quickstart-dotnetcore) and
[deploy a ZIP package to App Service](https://learn.microsoft.com/azure/app-service/deploy-zip).
