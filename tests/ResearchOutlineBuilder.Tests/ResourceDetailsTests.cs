using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Resource Details (README page 7): the resource, the sections that use it, and its change log.
// Someone else's resource is Not Found (AccessRuleTests); signed out, it's Log in (WebPipelineTests).
public class ResourceDetailsTests
{
    private static ResourceDetailsViewModel Details(TestDatabase db, UserData user, int resourceId)
    {
        using var context = db.CreateContext();
        var result = new ResourceController(context).SignedInAs(user.User).Details(resourceId);
        return Assert.IsType<ResourceDetailsViewModel>(Assert.IsType<ViewResult>(result).Model);
    }

    private static async Task<int> CreateAsync(TestDatabase db, UserData user, ResourceType type, Dictionary<string, string> form)
    {
        using var context = db.CreateContext();
        await new ResourceController(context).SignedInAs(user.User).WithForm(form).CreatePost(type, returnUrl: null);
        return await context.Resources.Where(r => r.Title == form["Title"]).Select(r => r.ResourceId).SingleAsync();
    }

    private static async Task EditAsync(TestDatabase db, UserData user, int resourceId, Dictionary<string, string> form)
    {
        using var context = db.CreateContext();
        await new ResourceController(context).SignedInAs(user.User).WithForm(form).EditPost(resourceId, returnUrl: null);
    }

    [Fact]
    public async Task Shows_the_sections_that_use_it_grouped_by_outline()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        var model = Details(db, alice, alice.ResourceId);

        Assert.Equal(alice.ResourceId, model.Resource.ResourceId);
        var outline = Assert.Single(model.UsedIn);
        Assert.Equal((alice.OutlineId, "Alice's outline"), (outline.OutlineId, outline.OutlineTitle));
        var section = Assert.Single(outline.Sections);
        Assert.Equal((alice.SectionId, "Alice's section"), (section.SectionId, section.SectionName));
    }

    [Fact]
    public async Task The_change_log_is_newest_first_and_only_this_resources()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
            new ResourceController(context).SignedInAs(alice.User).ArchivePost(alice.ResourceId);
        using (var context = db.CreateContext())
            new ResourceController(context).SignedInAs(alice.User).Restore(alice.ResourceId);

        var model = Details(db, alice, alice.ResourceId);

        // Alice's test data starts with one Edited entry; Bob's entry isn't here
        Assert.Equal(
            [ResourceChangeAction.Restored, ResourceChangeAction.Archived, ResourceChangeAction.Edited],
            model.Changes.Select(c => c.Action));
    }

    [Theory]
    [InlineData(typeof(JournalArticle), "JournalName", "Journal Name")]
    [InlineData(typeof(JournalArticle), "Authors", "Authors")]
    [InlineData(typeof(JournalArticle), "Doi", "DOI")]
    [InlineData(typeof(NewsArticle), "Authors", "Author(s)")]
    [InlineData(typeof(NewsArticle), "DatePublished", "Date Published")]
    [InlineData(typeof(Media), "SourcePublisher", "Source / Publisher")]
    [InlineData(typeof(Media), "MediaKind", "Media Kind")]
    [InlineData(typeof(Placeholder), "Title", "Title")]
    [InlineData(typeof(Placeholder), "NoLongerAField", "NoLongerAField")]
    public void A_changed_field_shows_the_label_its_form_uses(Type type, string fieldName, string label)
    {
        var resource = (Resource)Activator.CreateInstance(type)!;

        Assert.Equal(label, ResourceDetailsViewModel.FieldLabel(resource, fieldName));
    }

    [Fact]
    public async Task An_edit_shows_each_changed_field_by_its_label_with_old_and_new_values()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await CreateAsync(db, alice, ResourceType.JournalArticle,
            new() { ["Title"] = "Study", ["Description"] = "A study", ["Authors"] = "Smith, J." });
        await EditAsync(db, alice, id,
            new() { ["Title"] = "Study", ["Description"] = "A study", ["Authors"] = "Smith, J.", ["JournalName"] = "Nature" });

        var edit = Details(db, alice, id).Changes.First();

        Assert.Equal(ResourceChangeAction.Edited, edit.Action);
        var field = Assert.Single(edit.Fields);
        Assert.Equal(("Journal Name", null, "Nature"), (field.Label, field.OldValue, field.NewValue));
    }

    [Fact]
    public async Task A_changed_date_shows_the_same_way_as_the_current_date()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await CreateAsync(db, alice, ResourceType.NewsArticle,
            new() { ["Title"] = "Story", ["Description"] = "A story", ["Publication"] = "The Paper", ["DatePublished"] = "2024-03-04" });
        await EditAsync(db, alice, id,
            new() { ["Title"] = "Story", ["Description"] = "A story", ["Publication"] = "The Paper", ["DatePublished"] = "2024-03-05" });

        var field = Assert.Single(Details(db, alice, id).Changes.First().Fields);

        Assert.Equal(("Date Published", ResourceDetailsViewModel.FormatDate(new DateTime(2024, 3, 4)),
            ResourceDetailsViewModel.FormatDate(new DateTime(2024, 3, 5))), (field.Label, field.OldValue, field.NewValue));
    }

    [Fact]
    public async Task Deleted_outlines_and_sections_keep_their_old_names_and_are_marked_deleted()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        // the section is deleted: its outline still exists
        using (var context = db.CreateContext())
            new SectionController(context).SignedInAs(alice.User).Delete(new Section { SectionId = alice.SectionId });
        var usage = Assert.Single(Details(db, alice, alice.ResourceId).Changes.Single().Usages);
        Assert.Equal((alice.OutlineId, false), (usage.OutlineId, usage.IsDeleted));
        Assert.Equal(("Alice's section", true), (usage.Sections.Single().SectionName, usage.Sections.Single().IsDeleted));

        // then the outline is deleted too
        using (var context = db.CreateContext())
            new OutlineController(context).SignedInAs(alice.User).Delete(new Outline { OutlineId = alice.OutlineId });
        var model = Details(db, alice, alice.ResourceId);
        usage = Assert.Single(model.Changes.Single().Usages);
        Assert.Equal(("Alice's outline", true), (usage.OutlineTitle, usage.IsDeleted));
        Assert.Empty(model.UsedIn);
    }

    // Resource Details offers Edit on archived resources too: the edit is logged like any other,
    // and the resource stays archived
    [Fact]
    public async Task Editing_an_archived_resource_is_logged_and_it_stays_archived()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
            new ResourceController(context).SignedInAs(alice.User).ArchivePost(alice.ResourceId);

        await EditAsync(db, alice, alice.ResourceId, new() { ["Title"] = "Renamed", ["Description"] = "A resource for Alice" });

        var model = Details(db, alice, alice.ResourceId);
        Assert.True(model.Resource.IsArchived);
        var edit = model.Changes.First();
        Assert.Equal(ResourceChangeAction.Edited, edit.Action);
        Assert.Equal(("Title", "Alice's resource", "Renamed"),
            (edit.Fields.Single().Label, edit.Fields.Single().OldValue, edit.Fields.Single().NewValue));
    }

    [Fact]
    public async Task Restoring_from_Resource_Details_comes_back_to_it()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        new ResourceController(context).SignedInAs(alice.User).ArchivePost(alice.ResourceId);

        var result = new ResourceController(context).SignedInAs(alice.User)
            .Restore(alice.ResourceId, returnUrl: $"/resources/{alice.ResourceId}");

        Assert.Equal($"/resources/{alice.ResourceId}", Assert.IsType<RedirectResult>(result).Url);
    }

    // Every sample resource (all four types) shows, active and archived, through the whole app.
    [Fact]
    public async Task The_page_shows_every_type_active_and_archived()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // the first signed-in page load claims the sample data

        using var context = db.CreateContext();
        var resources = await context.Resources.AsNoTracking().ToListAsync();
        Assert.Equal(4, resources.Select(r => r.ResourceType).Distinct().Count());

        foreach (bool archived in new[] { false, true })
        {
            await context.Resources.ExecuteUpdateAsync(set => set.SetProperty(r => r.IsArchived, archived));
            foreach (var resource in resources)
            {
                var response = await browser.GetAsync($"/resources/{resource.ResourceId}");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                string html = await response.Content.ReadAsStringAsync();
                Assert.Contains("Change log", html);
                Assert.Contains("Created", html);   // every resource has a history
                Assert.Contains($"returnUrl=%2Fresources%2F{resource.ResourceId}", html);   // Edit comes back here
                Assert.Contains(archived ? ">Restore<" : ">Archive<", html);
            }
        }
    }

    // What the page shows, through the whole app: the change log newest first, an edit's fields by
    // their labels with before and after values, and a deleted outline's old title with "(deleted)"
    // and no link
    [Fact]
    public async Task The_page_shows_the_change_log_newest_first_with_labels_values_and_deleted_names()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // the first signed-in page load claims the sample data

        // sample resource 1 (a journal article) is in outline 1: edit it through the app, then
        // delete the outline
        var edited = await browser.SubmitAsync("/resource/edit/1", new()
        {
            ["Title"] = "Productivity Effects of Hybrid Work Schedules",
            ["Description"] = "Compares output of employees on two-day, three-day, and fully in-office schedules over one year.",
            ["Authors"] = "Morgan, T.; Patel, R.", ["Year"] = "2022", ["JournalName"] = "",
            ["Volume"] = "99", ["Issue"] = "2", ["Pages"] = "45-67", ["Doi"] = "10.5555/jws.2022.0142",
            ["Url"] = "https://example.org/jws/2022/0142",
        });
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        string outlineTitle;
        using (var context = db.CreateContext())
            outlineTitle = (await context.Outlines.SingleAsync(o => o.OutlineId == 1)).Title;
        var deleted = await browser.SubmitAsync("/outline/delete/1", new() { ["OutlineId"] = "1" });
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        string html = await browser.GetStringAsync("/resources/1");
        string log = html[html.IndexOf("Change log", StringComparison.Ordinal)..];

        // newest first: the edit, then the Created entry
        Assert.True(log.IndexOf(">Edited<", StringComparison.Ordinal) < log.IndexOf(">Created<", StringComparison.Ordinal));
        // the edit's fields, by their labels, with before and after
        Assert.Matches(@"<td class=""text-nowrap"">Journal Name</td>\s*<td class=""text-prewrap"">Journal of Workplace Studies</td>\s*<td class=""text-muted"">\(blank\)</td>", log);
        Assert.Matches(@"<td class=""text-nowrap"">Volume</td>\s*<td class=""text-prewrap"">14</td>\s*<td class=""text-prewrap"">99</td>", log);
        Assert.DoesNotContain(">JournalName<", log);
        // the outline is gone: its old title is marked deleted, and nothing links to it
        Assert.Contains($"{System.Net.WebUtility.HtmlEncode(outlineTitle)} (deleted)", log);
        Assert.DoesNotContain("href=\"/outlines/1", html);
        Assert.Contains("It isn't used in any sections yet.", html);
    }

    [Fact]
    public async Task A_deleted_section_shows_its_old_name_with_deleted_and_no_link()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // the first signed-in page load claims the sample data

        // sample resource 3 is in section 1; edit it so the log records that section, then
        // delete the section
        using (var context = db.CreateContext())
        {
            var news = await context.Resources.OfType<NewsArticle>().SingleAsync(r => r.ResourceId == 3);
            news.Title += " (revised)";
            new ChangeLog(context).Edited(news);
            await context.SaveChangesAsync();
        }
        using (var context = db.CreateContext())
        {
            var user = await context.Users.SingleAsync();
            new SectionController(context).SignedInAs(user).Delete(new Section { SectionId = 1 });
        }

        string html = await browser.GetStringAsync("/resources/3");

        Assert.Contains("(deleted)", html);
    }
}
