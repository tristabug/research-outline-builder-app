using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Tests.Support;

// The whole app, running in memory: the same middleware, sign-in filter, routing, and pages
// as the real thing, but on a test's SQLite database instead of SQL Server. Use it for what
// calling a controller directly can't test, like being sent to Log in when signed out.
// It runs as Development unless a test asks for another environment (the hosted app runs
// as Production), and a test can add services of its own, like a page that crashes, and
// settings of its own, like the /health/ready key.
public sealed class TestApp(TestDatabase db, string environment = "Development",
    Action<IServiceCollection>? configureServices = null,
    IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
            builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            // replace the app's SQL Server setup with the test database
            services.RemoveAll<DbContextOptions<ResearchOutlineContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ResearchOutlineContext>>();
            services.AddDbContext<ResearchOutlineContext>(options => options.UseSqlite(db.Connection));
            configureServices?.Invoke(services);
        });
    }

    // A browser-like client that keeps its sign-in cookie but doesn't follow redirects,
    // so a test can see where a page sends it.
    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
}

// Filling in the app's forms the way a browser does: load the page for its anti-forgery
// token, then post the fields with it.
public static class BrowserExtensions
{
    public static async Task<HttpResponseMessage> SubmitAsync(this HttpClient browser, string page,
        Dictionary<string, string> fields, string? postTo = null)
    {
        var html = await browser.GetStringAsync(page);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        return await browser.PostAsync(postTo ?? page,
            new FormUrlEncodedContent(new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token }));
    }

    public static Task<HttpResponseMessage> RegisterAsync(this HttpClient browser, string email) =>
        browser.SubmitAsync("/identity/account/register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = TestDatabase.Password,
            ["Input.ConfirmPassword"] = TestDatabase.Password,
        });

    public static Task<HttpResponseMessage> LogInAsync(this HttpClient browser, string email, string password = TestDatabase.Password) =>
        browser.SubmitAsync("/identity/account/login", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.RememberMe"] = "false",
        });
}
