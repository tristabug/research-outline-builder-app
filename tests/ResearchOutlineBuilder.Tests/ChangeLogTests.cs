using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// What each change records (Models/DataLayer/ChangeLog.cs): created, edited (only the fields
// that changed), archived, and restored, with the sections the resource was in at the time, and
// a log that stays as recorded afterward. ChangeLogGuardTests checks that every action that
// changes a resource records exactly one change; ChangeLogTablesTests covers the delete rules.
public class ChangeLogTests
{
    // Alice's resource is a Placeholder titled "Alice's resource", in her one section
    private static async Task<ResourceChange?> EditAsync(TestDatabase db, UserData alice, string title, string description)
    {
        using var context = db.CreateContext();
        await new ResourceController(context).SignedInAs(alice.User)
            .WithForm(new() { ["Title"] = title, ["Description"] = description })
            .EditPost(alice.ResourceId, returnUrl: null);
        return await LatestAsync(db, alice.ResourceId);
    }

    [Fact]
    public async Task An_edit_records_only_the_fields_that_changed_with_old_and_new_values()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        var change = await EditAsync(db, alice, title: "Renamed", description: "A resource for Alice");   // description unchanged

        Assert.NotNull(change);
        Assert.Equal(ResourceChangeAction.Edited, change.Action);
        var field = Assert.Single(change.Fields);
        Assert.Equal(("Title", "Alice's resource", "Renamed"), (field.FieldName, field.OldValue, field.NewValue));
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_adds_no_change()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();

        await EditAsync(db, alice, title: "Alice's resource", description: "A resource for Alice");

        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task A_change_records_the_sections_the_resource_is_in_with_their_names_copied()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        var change = await EditAsync(db, alice, title: "Renamed", description: "Changed");

        var usage = Assert.Single(change!.Usages);
        Assert.Equal((alice.OutlineId, "Alice's outline"), (usage.OutlineId, usage.OutlineTitle));
        Assert.Equal((alice.SectionId, "Alice's section"), (usage.SectionId, usage.SectionName));
    }

    [Fact]
    public async Task A_new_resource_is_recorded_as_Created_when_it_was_created_with_no_sections()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
        {
            await new ResourceController(context).SignedInAs(alice.User)
                .WithForm(new() { ["Title"] = "Brand new", ["Description"] = "New" })
                .CreatePost(ResourceType.Placeholder, returnUrl: null);
        }

        using var after = db.CreateContext();
        var resource = await after.Resources.Include(r => r.Changes).ThenInclude(c => c.Usages)
            .SingleAsync(r => r.Title == "Brand new");
        var change = Assert.Single(resource.Changes);
        Assert.Equal(ResourceChangeAction.Created, change.Action);
        Assert.Equal(resource.DateCreated, change.DateChanged);
        Assert.Empty(change.Usages);
    }

    // ---- archiving and restoring ----

    [Fact]
    public async Task Archiving_records_an_Archived_change_dated_when_it_was_archived_with_its_sections()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
        {
            new ResourceController(context).SignedInAs(alice.User).ArchivePost(alice.ResourceId);
        }

        var change = await LatestAsync(db, alice.ResourceId);
        using var after = db.CreateContext();
        var resource = await after.Resources.SingleAsync(r => r.ResourceId == alice.ResourceId);
        Assert.Equal(ResourceChangeAction.Archived, change!.Action);
        Assert.Equal(resource.DateArchived, change.DateChanged);
        Assert.Empty(change.Fields);
        Assert.Equal("Alice's section", Assert.Single(change.Usages).SectionName);   // archived resources stay in their sections
    }

    [Fact]
    public async Task Restoring_records_a_Restored_change_with_its_sections()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
        {
            var controller = new ResourceController(context).SignedInAs(alice.User);
            controller.ArchivePost(alice.ResourceId);
            controller.Restore(alice.ResourceId);
        }

        using var after = db.CreateContext();
        var actions = await after.ResourceChanges.Where(c => c.ResourceId == alice.ResourceId)
            .OrderBy(c => c.ResourceChangeId).Select(c => c.Action).ToListAsync();
        Assert.Equal([ResourceChangeAction.Edited, ResourceChangeAction.Archived, ResourceChangeAction.Restored], actions);
        var restored = await LatestAsync(db, alice.ResourceId);
        Assert.Empty(restored!.Fields);
        Assert.Single(restored.Usages);
    }

    [Fact]
    public async Task Archiving_an_archived_resource_or_restoring_an_active_one_adds_nothing()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var context = db.CreateContext())
        {
            new ResourceController(context).SignedInAs(alice.User).Restore(alice.ResourceId);   // already active
        }
        Assert.Equal(alice.ChangeId, (await LatestAsync(db, alice.ResourceId))!.ResourceChangeId);

        using (var context = db.CreateContext())
        {
            var controller = new ResourceController(context).SignedInAs(alice.User);
            controller.ArchivePost(alice.ResourceId);
        }
        int archivedId = (await LatestAsync(db, alice.ResourceId))!.ResourceChangeId;
        using (var context = db.CreateContext())
        {
            new ResourceController(context).SignedInAs(alice.User).ArchivePost(alice.ResourceId);   // already archived
        }

        Assert.Equal(archivedId, (await LatestAsync(db, alice.ResourceId))!.ResourceChangeId);
    }

    // ---- each type's own fields, stored as text ----

    [Fact]
    public async Task A_journal_articles_year_and_new_DOI_are_recorded_as_text()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await AddResourceAsync(db, alice, new JournalArticle
        {
            Title = "Study", Description = "d", Authors = "Smith, J.", Year = 2019, Doi = null,
        });

        var change = await EditFormAsync(db, alice, id, new()
        {
            ["Title"] = "Study", ["Description"] = "d", ["Authors"] = "Smith, J.", ["Year"] = "2021", ["Doi"] = "10.1000/xyz",
        });

        Assert.Equal(
            [("Doi", null, "10.1000/xyz"), ("Year", "2019", "2021")],
            change!.Fields.OrderBy(f => f.FieldName).Select(f => (f.FieldName, f.OldValue, f.NewValue)));
    }

    [Fact]
    public async Task A_news_articles_date_is_recorded_as_yyyy_MM_dd_and_a_cleared_field_as_empty()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await AddResourceAsync(db, alice, new NewsArticle
        {
            Title = "Story", Description = "d", Publication = "The Paper",
            DatePublished = new DateTime(2026, 3, 9), Url = "https://example.com/story",
        });

        var change = await EditFormAsync(db, alice, id, new()
        {
            ["Title"] = "Story", ["Description"] = "d", ["Publication"] = "The Paper",
            ["DatePublished"] = "2026-11-01", ["Url"] = "",
        });

        Assert.Equal(
            [("DatePublished", "2026-03-09", "2026-11-01"), ("Url", "https://example.com/story", null)],
            change!.Fields.OrderBy(f => f.FieldName).Select(f => (f.FieldName, f.OldValue, f.NewValue)));
    }

    [Fact]
    public async Task A_media_kind_is_recorded_by_name()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await AddResourceAsync(db, alice, new Media { Title = "Chart", Description = "d", MediaKind = MediaKind.Image });

        var change = await EditFormAsync(db, alice, id, new()
        {
            ["Title"] = "Chart", ["Description"] = "d", ["MediaKind"] = "Video",
        });

        var field = Assert.Single(change!.Fields);
        Assert.Equal(("MediaKind", "Image", "Video"), (field.FieldName, field.OldValue, field.NewValue));
    }

    [Fact]
    public async Task Values_are_stored_the_same_whatever_the_language_setting()
    {
        // a server set to German would otherwise write dates as 09.03.2026
        var original = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
        try
        {
            using var db = new TestDatabase();
            var (alice, _) = await db.CreateTwoUsersAsync();
            int id = await AddResourceAsync(db, alice, new NewsArticle
            {
                Title = "Story", Description = "d", Publication = "P", DatePublished = new DateTime(2026, 3, 9),
            });
            using var context = db.CreateContext();
            var resource = (NewsArticle)await context.Resources.SingleAsync(r => r.ResourceId == id);
            resource.DatePublished = new DateTime(2026, 11, 1);
            new ChangeLog(context).Edited(resource);
            await context.SaveChangesAsync();

            var field = Assert.Single((await LatestAsync(db, id))!.Fields);
            Assert.Equal(("2026-03-09", "2026-11-01"), (field.OldValue, field.NewValue));
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = original;
        }
    }

    [Fact]
    public async Task A_field_set_to_blank_text_is_recorded_as_empty()
    {
        // the app's forms already turn a blank field into empty; code that sets "" directly
        // gets the same result
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await AddResourceAsync(db, alice, new Media { Title = "Chart", Description = "d", Creator = "Lee" });
        using var context = db.CreateContext();
        var resource = (Media)await context.Resources.SingleAsync(r => r.ResourceId == id);
        resource.Creator = "";
        new ChangeLog(context).Edited(resource);
        await context.SaveChangesAsync();

        var field = Assert.Single((await LatestAsync(db, id))!.Fields);
        Assert.Equal(("Creator", "Lee", (string?)null), (field.FieldName, field.OldValue, field.NewValue));
    }

    [Fact]
    public async Task An_edit_that_fails_validation_adds_nothing()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();

        await EditAsync(db, alice, title: "", description: "Changed");   // a title is required

        Assert.Equal(before, await db.SnapshotAsync());
    }

    // ---- sections, and a log that stays as recorded ----

    [Fact]
    public async Task A_change_records_every_section_the_resource_is_in_across_outlines()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var setup = db.CreateContext())
        {
            // a second section in Alice's outline, and a second outline, both using her resource
            var second = new Section { OutlineId = alice.OutlineId, Name = "Second section", Position = 2 };
            var other = new Outline { Title = "A first outline", UserId = alice.User.Id };   // sorts before "Alice's outline", though added after it
            other.Sections.Add(new Section { Name = "Elsewhere", Position = 1 });
            setup.AddRange(second, other);
            await setup.SaveChangesAsync();
            setup.SectionResources.AddRange(
                new SectionResource { SectionId = second.SectionId, ResourceId = alice.ResourceId },
                new SectionResource { SectionId = other.Sections.Single().SectionId, ResourceId = alice.ResourceId });
            await setup.SaveChangesAsync();
        }

        var change = await EditAsync(db, alice, title: "Renamed", description: "Changed");

        // by outline title, then by section position
        Assert.Equal(
            [("A first outline", "Elsewhere"), ("Alice's outline", "Alice's section"), ("Alice's outline", "Second section")],
            change!.Usages.OrderBy(u => u.ResourceChangeUsageId).Select(u => (u.OutlineTitle, u.SectionName)));
    }

    [Fact]
    public async Task Renaming_an_outline_or_section_later_doesnt_change_what_the_log_recorded()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        var change = await EditAsync(db, alice, title: "Renamed", description: "Changed");

        using (var context = db.CreateContext())
        {
            await context.Outlines.Where(o => o.OutlineId == alice.OutlineId)
                .ExecuteUpdateAsync(set => set.SetProperty(o => o.Title, "A new outline title"));
            await context.Sections.Where(s => s.SectionId == alice.SectionId)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.Name, "A new section name"));
        }

        var usage = Assert.Single((await LatestAsync(db, alice.ResourceId))!.Usages);
        Assert.Equal(("Alice's outline", "Alice's section"), (usage.OutlineTitle, usage.SectionName));
        Assert.Equal((alice.OutlineId, alice.SectionId), (usage.OutlineId, usage.SectionId));   // still linked
    }

    // ---- through the whole app ----

    [Fact]
    public async Task Creating_editing_archiving_and_restoring_in_the_app_builds_the_history_in_order()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");

        var created = await browser.SubmitAsync("/resource/create?type=Placeholder",
            new() { ["Title"] = "Made in the app", ["Description"] = "First" });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        int id;
        using (var context = db.CreateContext())
        {
            id = await context.Resources.Where(r => r.Title == "Made in the app").Select(r => r.ResourceId).SingleAsync();
        }
        await browser.SubmitAsync($"/resource/edit/{id}", new() { ["Title"] = "Made in the app", ["Description"] = "Second" });
        await browser.SubmitAsync($"/resource/archive/{id}", new());
        await browser.SubmitAsync("/resources?status=archived", new(), postTo: $"/resource/restore/{id}");

        using var after = db.CreateContext();
        var history = await after.ResourceChanges.Include(c => c.Fields).Where(c => c.ResourceId == id)
            .OrderBy(c => c.ResourceChangeId).ToListAsync();
        Assert.Equal(
            [ResourceChangeAction.Created, ResourceChangeAction.Edited, ResourceChangeAction.Archived, ResourceChangeAction.Restored],
            history.Select(c => c.Action));
        Assert.Equal(history.Select(c => c.DateChanged).Order(), history.Select(c => c.DateChanged));
        var field = Assert.Single(history[1].Fields);
        Assert.Equal(("Description", "First", "Second"), (field.FieldName, field.OldValue, field.NewValue));
    }

    // a resource of any type for Alice, saved directly (not through the app, so no change log)
    private static async Task<int> AddResourceAsync(TestDatabase db, UserData alice, Resource resource)
    {
        using var context = db.CreateContext();
        resource.UserId = alice.User.Id;
        context.Resources.Add(resource);
        await context.SaveChangesAsync();
        return resource.ResourceId;
    }

    private static async Task<ResourceChange?> EditFormAsync(TestDatabase db, UserData alice, int resourceId,
        Dictionary<string, string> form)
    {
        using (var context = db.CreateContext())
        {
            await new ResourceController(context).SignedInAs(alice.User).WithForm(form).EditPost(resourceId, returnUrl: null);
        }
        return await LatestAsync(db, resourceId);
    }

    private static async Task<ResourceChange?> LatestAsync(TestDatabase db, int resourceId)
    {
        using var context = db.CreateContext();
        return await context.ResourceChanges.Include(c => c.Fields).Include(c => c.Usages)
            .Where(c => c.ResourceId == resourceId)
            .OrderByDescending(c => c.ResourceChangeId)
            .FirstOrDefaultAsync();
    }
}
