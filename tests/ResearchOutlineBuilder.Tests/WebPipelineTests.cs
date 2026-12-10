using System.Net;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Tests through the whole app (TestApp), for rules that live outside the controllers:
// the sign-in requirement and the first account taking over data with no owner.
public class WebPipelineTests
{
    public static TheoryData<string> AppPages =>
    [
        "/", "/outlines/1", "/outline/create", "/outline/edit/1", "/outline/delete/1",
        "/section/add?outlineId=1", "/section/edit/1", "/section/delete/1",
        "/resources", "/resources/1", "/resource/create?type=Placeholder", "/resource/edit/1", "/resource/archive/1",
        "/sections/1/resources/add", "/sectionresource/editnotes/1", "/identity/account/manage",
        "/identity/account/manage/deleteaccount",
    ];

    [Theory]
    [MemberData(nameof(AppPages))]
    public async Task A_signed_out_visitor_is_sent_to_Log_in_and_back(string page)
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(page);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.Contains("/Identity/Account/Login", location, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ReturnUrl=" + Uri.EscapeDataString(page), location, StringComparison.OrdinalIgnoreCase);
    }

    public static TheoryData<string> AppForms =>
    [
        "/outline/create", "/outline/edit", "/outline/delete", "/section/add", "/section/edit",
        "/section/delete", "/section/moveup/1", "/section/movedown/1", "/sections/1/resources/add",
        "/sectionresource/editnotes", "/sectionresource/remove/1",
        "/resource/create?type=Placeholder", "/resource/edit/1", "/resource/archive/1", "/resource/restore/1",
    ];

    [Theory]
    [MemberData(nameof(AppForms))]
    public async Task A_signed_out_form_post_is_sent_to_Log_in_and_changes_nothing(string form)
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        string before = await db.SnapshotAsync();

        var response = await browser.PostAsync(form, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["OutlineId"] = "1", ["SectionId"] = "1", ["SectionResourceId"] = "1", ["ResourceId"] = "1",
            ["Title"] = "Changed", ["Name"] = "Changed", ["Description"] = "Changed", ["Notes"] = "Changed",
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Theory]
    [InlineData("/identity/account/login")]
    [InlineData("/identity/account/register")]
    [InlineData("/home/privacy")]
    public async Task Log_in_Register_and_Privacy_are_open_to_everyone(string page)
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(page);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Privacy_says_what_the_app_stores_and_that_deleting_your_account_deletes_it()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        string html = await browser.GetStringAsync("/home/privacy");

        Assert.Contains("stored only as a hash", html);
        Assert.Contains("change log", html);
        Assert.Contains("Deleting your account deletes all of it", html);
        Assert.DoesNotContain("Use this page to detail", html);   // the template's placeholder is gone
    }

    [Fact]
    public async Task Privacy_links_to_Delete_account_when_youre_signed_in()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");

        string html = await browser.GetStringAsync("/home/privacy");

        Assert.Contains("href=\"/identity/account/manage/deleteaccount\"", html);
    }

    [Fact]
    public async Task The_first_account_to_register_takes_over_the_sample_data()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();

        // register through the real page, the way a person would
        var registered = await browser.RegisterAsync("first@example.com");
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);

        // the next signed-in page load claims the data, and My Outlines shows it
        var myOutlines = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, myOutlines.StatusCode);

        using var context = db.CreateContext();
        var first = await context.Users.SingleAsync();
        Assert.Equal(2, await context.Outlines.CountAsync(o => o.UserId == first.Id));
        Assert.Equal(7, await context.Resources.CountAsync(r => r.UserId == first.Id));
        Assert.Contains("href=\"/outlines/1\"", await myOutlines.Content.ReadAsStringAsync());
    }
}
