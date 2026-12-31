using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StoreTests;

/// <summary>Runs the real HTTP pipeline in memory without using operator credentials.</summary>
internal sealed class OrderTestSite(string connection = "InvalidTestConnection") : WebApplicationFactory<Program>
{
    /// <summary>Override any ambient connection and suppress request logging for fixture data.</summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:AdventureWorks"] = connection }));
        builder.ConfigureLogging(logging => logging.ClearProviders());
    }

    /// <summary>Anonymous unless a test explicitly needs a staff session for a read.</summary>
    internal HttpClient Client(bool signedIn = false)
    {
        var client = CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        if (signedIn)
        {
            var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
            var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Test operator")], scheme));
            var cookie = options.TicketDataFormat.Protect(new AuthenticationTicket(principal, scheme));
            client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={cookie}");
        }
        return client;
    }
}

/// <summary>Checks anonymous access at the HTTP boundary, not just endpoint attributes.</summary>
[TestClass]
public sealed class OrderAccessTests
{
    /// <summary>Staff pages and direct writes must challenge before rendering or acting.</summary>
    [TestMethod]
    [DataRow("GET", "/staff/orders?account=AW00011000")]
    [DataRow("GET", "/staff/orders?number=SO43659")]
    [DataRow("GET", "/staff/orders/SO43659")]
    [DataRow("POST", "/operator/sale")]
    [DataRow("POST", "/operator/count")]
    public async Task Request_SignedOut_ReturnsLoginChallenge(string method, string path)
    {
        using var site = new OrderTestSite();
        using var client = site.Client();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
        {
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["product"] = "1", ["location"] = "1", ["original"] = "2", ["quantity"] = "1",
                ["account"] = "AW00011000", ["shipping"] = "1", ["ticket"] = Guid.NewGuid().ToString()
            });
        }
        using var response = await client.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.IsNotNull(response.Headers.Location);
        Assert.AreEqual("/login", new Uri(client.BaseAddress!, response.Headers.Location).AbsolutePath);
        Assert.AreEqual(0, (await response.Content.ReadAsByteArrayAsync()).Length);
    }

    /// <summary>Public search remains accessible even without a configured database.</summary>
    [TestMethod]
    public async Task Search_SignedOut_RendersCatalogForm()
    {
        using var site = new OrderTestSite();
        using var client = site.Client();
        var html = await client.GetStringAsync("/?q=ST-1401");
        Assert.IsTrue(html.Contains("Cycle catalog", StringComparison.Ordinal));
        Assert.IsTrue(html.Contains("value=\"ST-1401\"", StringComparison.Ordinal));
    }

    /// <summary>Exact lookup navigates by GET; partial input cannot open an order.</summary>
    [TestMethod]
    public async Task Lookup_SignedIn_RequiresFullOrderNumber()
    {
        using var site = new OrderTestSite();
        using var client = site.Client(signedIn: true);
        using var exact = await client.GetAsync("/staff/orders?number=SO43659");
        Assert.AreEqual(HttpStatusCode.Redirect, exact.StatusCode);
        Assert.IsNotNull(exact.Headers.Location);
        Assert.AreEqual("/staff/orders/SO43659", new Uri(client.BaseAddress!, exact.Headers.Location).AbsolutePath);
        var partial = await client.GetStringAsync("/staff/orders?number=43659");
        Assert.IsTrue(partial.Contains("Order not found", StringComparison.Ordinal));
        var unknown = await client.GetStringAsync("/staff/orders/not-an-order");
        Assert.IsTrue(unknown.Contains("Order not found", StringComparison.Ordinal));
        Assert.IsTrue(unknown.Contains("href=\"/staff/orders\"", StringComparison.Ordinal));
    }
}
