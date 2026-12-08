using System.Net;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Areas.Identity.Pages.Account;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Too many wrong passwords in a row lock the account for a few minutes (the Log in page,
// Areas/Identity/Pages/Account/Login.cshtml.cs, with the numbers in AccountRules).
public class LockoutTests
{
    private const string WrongPassword = "WrongPassw0rd";

    private static async Task<string> LogInAsync(HttpClient browser, string email, string password)
    {
        var response = await browser.LogInAsync(email, password);
        return response.StatusCode == HttpStatusCode.Redirect ? "signed in" : await response.Content.ReadAsStringAsync();
    }

    private static async Task GuessWrongAsync(HttpClient browser, string email, int times)
    {
        for (int i = 0; i < times; i++) await browser.LogInAsync(email, WrongPassword);
    }

    // the message as it appears on the page (the apostrophe-free text needs no HTML encoding)
    private static readonly string LockedOut = LoginModel.LockedOutMessage;

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_and_even_the_right_password_is_refused()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using (var setup = app.CreateBrowser()) await setup.RegisterAsync("first@example.com");
        using var browser = app.CreateBrowser();

        await GuessWrongAsync(browser, "first@example.com", AccountRules.MaxWrongPasswords - 1);
        string beforeTheLimit = await LogInAsync(browser, "first@example.com", WrongPassword);   // the 5th
        string rightPassword = await LogInAsync(browser, "first@example.com", TestDatabase.Password);

        Assert.Contains(LockedOut, beforeTheLimit);
        Assert.Contains(LockedOut, rightPassword);                       // not "signed in"
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/")).StatusCode);   // still signed out
    }

    [Fact]
    public async Task Fewer_wrong_passwords_than_the_limit_just_say_invalid()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using (var setup = app.CreateBrowser()) await setup.RegisterAsync("first@example.com");
        using var browser = app.CreateBrowser();

        await GuessWrongAsync(browser, "first@example.com", AccountRules.MaxWrongPasswords - 2);
        string html = await LogInAsync(browser, "first@example.com", WrongPassword);

        Assert.Contains(LoginModel.WrongPasswordMessage, html);
        Assert.DoesNotContain(LockedOut, html);
    }

    [Fact]
    public async Task The_right_password_before_the_limit_resets_the_count()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using (var setup = app.CreateBrowser()) await setup.RegisterAsync("first@example.com");

        using (var browser = app.CreateBrowser())
        {
            await GuessWrongAsync(browser, "first@example.com", AccountRules.MaxWrongPasswords - 1);
            Assert.Equal("signed in", await LogInAsync(browser, "first@example.com", TestDatabase.Password));
        }
        using var later = app.CreateBrowser();
        await GuessWrongAsync(later, "first@example.com", AccountRules.MaxWrongPasswords - 1);

        Assert.Equal("signed in", await LogInAsync(later, "first@example.com", TestDatabase.Password));
    }

    [Fact]
    public async Task Another_account_isnt_affected()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using (var setup = app.CreateBrowser())
        {
            await setup.RegisterAsync("first@example.com");
        }
        using (var setup = app.CreateBrowser())
        {
            await setup.RegisterAsync("second@example.com");
        }
        using var browser = app.CreateBrowser();

        await GuessWrongAsync(browser, "first@example.com", AccountRules.MaxWrongPasswords);

        Assert.Equal("signed in", await LogInAsync(browser, "second@example.com", TestDatabase.Password));
    }

    [Fact]
    public async Task The_lockout_ends_on_its_own()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using (var setup = app.CreateBrowser()) await setup.RegisterAsync("first@example.com");
        using var browser = app.CreateBrowser();
        await GuessWrongAsync(browser, "first@example.com", AccountRules.MaxWrongPasswords);

        using (var context = db.CreateContext())
        {
            // locked for the lockout time from now, then move it into the past instead of waiting
            var user = await context.Users.SingleAsync();
            Assert.NotNull(user.LockoutEnd);
            Assert.InRange(user.LockoutEnd!.Value - DateTimeOffset.UtcNow,
                AccountRules.LockoutTime - TimeSpan.FromMinutes(1), AccountRules.LockoutTime);
            user.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-1);
            await context.SaveChangesAsync();
        }

        Assert.Equal("signed in", await LogInAsync(browser, "first@example.com", TestDatabase.Password));
    }

    [Fact]
    public async Task An_email_with_no_account_is_always_just_invalid()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        await GuessWrongAsync(browser, "nobody@example.com", AccountRules.MaxWrongPasswords);
        string html = await LogInAsync(browser, "nobody@example.com", WrongPassword);

        Assert.Contains(LoginModel.WrongPasswordMessage, html);
        Assert.DoesNotContain(LockedOut, html);
    }

    [Fact]
    public async Task Identitys_separate_Lockout_page_is_turned_off()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync("/identity/account/lockout");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
