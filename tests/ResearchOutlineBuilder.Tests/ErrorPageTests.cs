using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Every error shows the one styled error page, in the app's layout, with its real status code.
// (Program.cs, Controllers/ErrorController.cs, Models/ErrorPages.cs.) Through the whole app,
// since the error pages are set up in the request pipeline, not in the controllers.
public class ErrorPageTests
{
    public const string SecretDetail = "secret detail that must never reach the page";

    private static async Task<string> AssertErrorPageAsync(HttpResponseMessage response, HttpStatusCode status, string title)
    {
        string html = await response.Content.ReadAsStringAsync();
        Assert.Equal(status, response.StatusCode);   // the real code, never 200
        Assert.Contains("id=\"error-page\"", html);
        Assert.Contains(title, html);
        Assert.Contains("navbar-brand", html);        // inside the app's own layout and navbar
        Assert.DoesNotContain("Exception", html);
        return html;
    }

    [Fact]
    public async Task An_unknown_address_is_the_styled_Not_Found_page()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");

        var response = await browser.GetAsync("/no-such-page");

        string html = await AssertErrorPageAsync(response, HttpStatusCode.NotFound, "We couldn&#x27;t find that page");
        Assert.Contains("Resource Library", html);   // signed in: links back into the app
    }

    [Fact]
    public async Task Someone_elses_outline_looks_exactly_like_one_that_doesnt_exist()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var first = app.CreateBrowser();
        using var second = app.CreateBrowser();
        await first.RegisterAsync("first@example.com");
        await first.GetAsync("/");                    // takes over the sample outlines 1 and 2
        await second.RegisterAsync("second@example.com");

        var someoneElses = await second.GetAsync("/outlines/1");
        var missing = await second.GetAsync("/outlines/9999");

        // identical apart from the Log out form's anti-forgery token, which is new on every page
        Assert.Equal(
            WithoutToken(await AssertErrorPageAsync(missing, HttpStatusCode.NotFound, "We couldn&#x27;t find that page")),
            WithoutToken(await AssertErrorPageAsync(someoneElses, HttpStatusCode.NotFound, "We couldn&#x27;t find that page")));
    }

    private static string WithoutToken(string html) =>
        Regex.Replace(html, "name=\"__RequestVerificationToken\"[^>]*", "name=\"__RequestVerificationToken\"");

    [Fact]
    public async Task A_form_post_to_someone_elses_record_is_the_styled_page_and_changes_nothing()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var first = app.CreateBrowser();
        using var second = app.CreateBrowser();
        await first.RegisterAsync("first@example.com");
        await first.GetAsync("/");
        await second.RegisterAsync("second@example.com");
        string before = await db.SnapshotAsync();

        // a real form post from the second account, with a valid anti-forgery token
        var response = await second.SubmitAsync("/outline/create", new() { ["OutlineId"] = "1" }, postTo: "/outline/delete");

        await AssertErrorPageAsync(response, HttpStatusCode.NotFound, "We couldn&#x27;t find that page");
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/identity/account/forgotpassword")]          // turned off (Program.cs)
    [InlineData("/identity/account/manage/personaldata")]
    public async Task Signed_out_errors_are_styled_too_with_a_Log_in_link(string page)
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(page);

        string html = await AssertErrorPageAsync(response, HttpStatusCode.NotFound, "We couldn&#x27;t find that page");
        Assert.Contains("href=\"/identity/account/login\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Resource Library", html);
    }

    [Fact]
    public async Task A_signed_out_visitor_to_an_outline_still_goes_to_Log_in_first()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/outlines/9999");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);   // not a 404
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_expired_form_is_the_styled_Bad_Request_page_and_changes_nothing()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");                   // takes over the sample data first
        string before = await db.SnapshotAsync();

        // no anti-forgery token, as when it has expired
        var response = await browser.PostAsync("/outline/create",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Title"] = "New" }));

        await AssertErrorPageAsync(response, HttpStatusCode.BadRequest, "That didn&#x27;t go through");
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task The_error_address_with_a_code_thats_not_an_error_is_Not_Found()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/error/200");

        await AssertErrorPageAsync(response, HttpStatusCode.NotFound, "We couldn&#x27;t find that page");
    }

    [Fact]
    public async Task Opening_a_button_only_address_is_the_Not_Found_page_and_changes_nothing()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");
        string before = await db.SnapshotAsync();

        // Move up only takes a form post, from the arrow button in the Outline View. The app's
        // routes give an address with no page for that method a 404, not a 405.
        var response = await browser.GetAsync("/section/moveup/1");

        await AssertErrorPageAsync(response, HttpStatusCode.NotFound, "We couldn&#x27;t find that page");
        Assert.Equal(before, await db.SnapshotAsync());
    }

    // ---- crashes, with a page that always throws (CrashController, below) ----

    private static TestApp AppWithACrashingPage(TestDatabase db, string environment, TestLog? log = null) => new(db, environment,
        services =>
        {
            services.AddMvcCore().AddApplicationPart(typeof(CrashController).Assembly);
            if (log is not null) services.AddSingleton<ILoggerProvider>(log);
        });

    private static string ReferenceOn(string html) =>
        Regex.Match(html, "Reference: <code>([^<]+)</code>").Groups[1].Value;

    [Fact]
    public async Task A_crash_on_the_hosted_app_is_the_styled_page_with_a_reference_and_no_details()
    {
        using var db = new TestDatabase();
        using var app = AppWithACrashingPage(db, "Production");
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/test/crash");

        string html = await AssertErrorPageAsync(response, HttpStatusCode.InternalServerError, "Something went wrong on our end");
        Assert.Contains("Reference:", html);
        Assert.DoesNotContain(SecretDetail, html);
    }

    [Fact]
    public async Task A_crash_is_logged_once_with_the_reference_shown_on_the_page()
    {
        using var db = new TestDatabase();
        var log = new TestLog();
        using var app = AppWithACrashingPage(db, "Production", log);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/test/crash");

        string reference = ReferenceOn(await response.Content.ReadAsStringAsync());
        Assert.NotEmpty(reference);
        // one entry for the crash, not two (the crash handler doesn't log it again), with the
        // exception and the same reference the page shows
        var entry = Assert.Single(log.Entries, e => e.Exception?.Message == SecretDetail);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(reference, entry.Message);
        Assert.Contains("/test/crash", entry.Message);
    }

    [Fact]
    public async Task A_crash_in_Development_still_shows_the_detailed_exception_page()
    {
        using var db = new TestDatabase();
        using var app = AppWithACrashingPage(db, "Development");
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/test/crash");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains(SecretDetail, body);
        Assert.DoesNotContain("id=\"error-page\"", body);
    }
}

// ---- the database not answering, even after the retries (DatabaseSwitch) ----

public class DatabaseUnavailableTests
{
    private static TestApp HostedApp(TestDatabase db, DatabaseSwitch database, TestLog log) => new(db, "Production",
        services => { database.AddTo(services); services.AddSingleton<ILoggerProvider>(log); });

    private static async Task AssertDatabaseUnavailablePageAsync(HttpResponseMessage response, TestLog log)
    {
        string html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("id=\"error-page\"", html);
        Assert.Contains("The database isn&#x27;t available right now", html);
        Assert.Contains("navbar-brand", html);
        Assert.Equal("60", response.Headers.GetValues("Retry-After").Single());
        Assert.DoesNotContain("Exception", html);
        Assert.DoesNotContain("test: ", html);   // no error details
        string reference = Regex.Match(html, "Reference: <code>([^<]+)</code>").Groups[1].Value;
        Assert.NotEmpty(reference);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(reference));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]   // the sample data is still waiting to be taken over, which reads the database too
    public async Task A_signed_in_page_is_the_database_unavailable_page(bool sampleDataTakenOver)
    {
        // the hardest case: checking the sign-in needs the database too
        using var db = new TestDatabase();
        var database = new DatabaseSwitch();
        var log = new TestLog();
        using var app = HostedApp(db, database, log);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        if (sampleDataTakenOver) await browser.GetAsync("/");

        database.Down = true;
        var response = await browser.GetAsync("/");

        await AssertDatabaseUnavailablePageAsync(response, log);
    }

    [Fact]
    public async Task Logging_in_is_the_database_unavailable_page()
    {
        using var db = new TestDatabase();
        var database = new DatabaseSwitch();
        var log = new TestLog();
        using var app = HostedApp(db, database, log);
        using (var setup = app.CreateBrowser()) await setup.RegisterAsync("first@example.com");
        using var browser = app.CreateBrowser();
        var loginPage = await browser.GetStringAsync("/identity/account/login");   // needs no database
        string token = Regex.Match(loginPage, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

        database.Down = true;
        var response = await browser.PostAsync("/identity/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "first@example.com", ["Input.Password"] = TestDatabase.Password,
            ["Input.RememberMe"] = "false", ["__RequestVerificationToken"] = token,
        }));

        await AssertDatabaseUnavailablePageAsync(response, log);
    }

    [Fact]
    public async Task Once_the_database_answers_again_the_app_works()
    {
        using var db = new TestDatabase();
        var database = new DatabaseSwitch();
        var log = new TestLog();
        using var app = HostedApp(db, database, log);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");

        database.Down = true;
        await browser.GetAsync("/");
        database.Down = false;
        var response = await browser.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);   // still signed in, My Outlines
        Assert.Contains("My Outlines", await response.Content.ReadAsStringAsync());
    }
}

// A page that always crashes. It's only part of the app in the crash tests above, which add
// this assembly's controllers; every other test runs the app as it is.
[AllowAnonymous]
public class CrashController : Controller
{
    [HttpGet("test/crash")]
    public IActionResult Crash() => throw new InvalidOperationException(ErrorPageTests.SecretDetail);
}
