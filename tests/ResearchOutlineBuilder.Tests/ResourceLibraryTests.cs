using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The Resource Library's actions (README page 6 and its wireframe), through the whole app:
// View and Edit on every row, Archive on active rows, Restore on archived ones. Which rows are
// listed, and the counts, are in OwnListsTests; View and Edit's owner checks in AccessRuleTests.
public class ResourceLibraryTests
{
    // a browser signed in as the first account, which has taken over the sample data
    // (resources 1 to 7; resource 2 is archived)
    private static async Task<HttpClient> SignedInBrowserAsync(TestApp app)
    {
        var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // the first signed-in page load claims the sample data
        return browser;
    }

    // the Actions cell of the row for a resource
    private static string ActionsFor(string html, int resourceId)
    {
        var row = Regex.Matches(html, "<tr>.*?</tr>", RegexOptions.Singleline)
            .Select(m => m.Value)
            .Single(r => r.Contains($"href=\"/resources/{resourceId}\""));
        return Regex.Match(row, "<td class=\"text-end text-nowrap\">(.*?)</td>", RegexOptions.Singleline).Groups[1].Value;
    }

    [Fact]
    public async Task Active_rows_have_View_Edit_and_Archive_under_Actions()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = await SignedInBrowserAsync(app);

        string html = await browser.GetStringAsync("/resources");

        Assert.Contains("<th class=\"text-end\">Actions</th>", html);
        foreach (int id in new[] { 1, 3, 4, 5, 6, 7 })
        {
            string actions = ActionsFor(html, id);
            Assert.Contains($"href=\"/resources/{id}\"", actions);                         // View
            Assert.Contains($"href=\"/resource/edit/{id}?returnUrl=%2Fresources\"", actions);   // Edit, back to this list
            Assert.Contains($"href=\"/resource/archive/{id}\"", actions);
            Assert.DoesNotContain("Restore", actions);
        }
    }

    [Fact]
    public async Task Archived_rows_have_View_Edit_and_Restore_under_Actions()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = await SignedInBrowserAsync(app);

        string html = await browser.GetStringAsync("/resources?status=archived");

        Assert.Contains("<th class=\"text-end\">Actions</th>", html);
        string actions = ActionsFor(html, 2);
        Assert.Contains(">View</a>", actions);
        Assert.Contains("href=\"/resource/edit/2?returnUrl=%2Fresources%3Fstatus%3Darchived\"", actions);
        Assert.Contains(">Restore</button>", actions);
        Assert.DoesNotContain("/resource/archive/", actions);
    }

    [Fact]
    public async Task View_opens_Resource_Details()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = await SignedInBrowserAsync(app);

        var response = await browser.GetAsync("/resources/2");   // the archived row's View link

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Change log", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Editing_an_archived_resource_from_the_Library_is_logged_and_comes_back_to_the_Archived_tab()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = await SignedInBrowserAsync(app);
        const string archivedTab = "/resources?status=archived";
        string editPage = "/resource/edit/2?returnUrl=" + Uri.EscapeDataString(archivedTab);

        var response = await browser.SubmitAsync(editPage, new()
        {
            ["Title"] = "Commute Time and Job Satisfaction (revised)",
            ["Description"] = "Survey of office workers linking longer commutes to lower job satisfaction.",
            ["Authors"] = "Nguyen, H.",
            ["returnUrl"] = archivedTab,
        }, postTo: "/resource/edit/2");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(archivedTab, response.Headers.Location!.ToString());

        using var context = db.CreateContext();
        var resource = await context.Resources.Include(r => r.Changes).ThenInclude(c => c.Fields).SingleAsync(r => r.ResourceId == 2);
        Assert.True(resource.IsArchived);
        Assert.Equal("Commute Time and Job Satisfaction (revised)", resource.Title);
        var edit = resource.Changes.OrderByDescending(c => c.ResourceChangeId).First();
        Assert.Equal(ResourceChangeAction.Edited, edit.Action);
        Assert.Equal("Title", Assert.Single(edit.Fields).FieldName);
    }
}
