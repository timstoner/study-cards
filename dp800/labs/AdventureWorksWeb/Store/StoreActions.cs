using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AdventureWorksWeb.Store;

internal static class StoreActions
{
    internal static void MapStoreActions(this WebApplication app)
    {
        app.MapPost("/operator/login", Login).RequireRateLimiting("login");
        var staff = app.MapGroup("/operator").RequireAuthorization();
        staff.MapPost("/logout", async (HttpContext context, [FromForm] string action) =>
        {
            await context.SignOutAsync();
            return Results.LocalRedirect("/");
        });
        staff.MapPost("/count", Count);
        staff.MapPost("/sale", Order);
    }

    private static async Task<IResult> Login(HttpContext context, IConfiguration config,
        [FromForm] string password, [FromForm] int product)
    {
        var expected = config["Operator:Password"];
        if (string.IsNullOrWhiteSpace(expected) || password.Length > 512 ||
            !CryptographicOperations.FixedTimeEquals(Digest(password), Digest(expected)))
        {
            return Results.LocalRedirect($"/login?failed=true&product={product}");
        }
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "Store operator")],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(new ClaimsPrincipal(identity));
        return Results.LocalRedirect($"/staff?product={product}");
    }

    private static byte[] Digest(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));

    private static async Task<IResult> Count([FromForm] StockChange change, StoreDatabase db)
    {
        var saved = change.Quantity >= 0 && await db.SetCount(change);
        return Back(change.Product, saved ? "Stock count saved." : "Count not saved. Review the current stock and try again.");
    }

    private static async Task<IResult> Order([FromForm] Sale sale, StoreDatabase db)
    {
        if (sale.Quantity < 1 || string.IsNullOrWhiteSpace(sale.Account) || sale.Account.Length > 20 || sale.Ticket == Guid.Empty)
        {
            return Back(sale.Product, "Enter a valid account and a positive quantity.");
        }
        try
        {
            var id = await db.Place(sale);
            return Results.LocalRedirect($"/staff?product={sale.Product}&saved={id}");
        }
        catch (SqlException ex) when (ex.Number is 50001 or 50002 or 50003 or 2601 or 2627)
        {
            var notice = ex.Number switch
            {
                50001 => "No individual customer matched that account with a saved address.",
                50002 => "That product or shipping method is no longer available.",
                50003 => "Not enough stock at that location. Review the count and try again.",
                _ => "That order ticket was already used. No second order was placed."
            };
            return Back(sale.Product, notice);
        }
    }

    private static IResult Back(int product, string notice) =>
        Results.LocalRedirect($"/staff?product={product}&notice={Uri.EscapeDataString(notice)}");
}
