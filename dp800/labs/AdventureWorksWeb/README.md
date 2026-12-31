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

To run the SQL integration test, set `AW_TEST_CONNECTION` to a sample database connection string.
Run `dotnet test .\tests\StoreTests`. The test rolls back its changes. SQL Server can still consume an order number.

## Deploy to Azure App Service

Use an App Service web app with the .NET 10 runtime and HTTPS Only enabled.
Use a private network connection to SQL Server, or host a compatible database copy within reach of App Service.
`localhost` in Azure refers to the web app, not your workstation.

In App Service environment variables, set `ConnectionStrings__AdventureWorks` and `Operator__Password`.
Store secrets in Key Vault and use App Service references when possible.
Use an encrypted SQL connection with a trusted server certificate. Do not copy the development certificate setting to Azure.
Grant the database identity read access to the catalog, customer address, shipping, and stock data.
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
