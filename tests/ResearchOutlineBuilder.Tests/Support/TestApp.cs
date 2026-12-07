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
public sealed class TestApp(TestDatabase db) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            // replace the app's SQL Server setup with the test database
            services.RemoveAll<DbContextOptions<ResearchOutlineContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ResearchOutlineContext>>();
            services.AddDbContext<ResearchOutlineContext>(options => options.UseSqlite(db.Connection));
        });
    }

    // A browser-like client that keeps its sign-in cookie but doesn't follow redirects,
    // so a test can see where a page sends it.
    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
}
