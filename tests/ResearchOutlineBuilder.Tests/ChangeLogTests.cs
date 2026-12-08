using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// What each change records (Models/DataLayer/ChangeLog.cs): the fields an edit changed, and the
// sections the resource was in at the time. ChangeLogGuardTests checks that every action that
// changes a resource records exactly one change.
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

    private static async Task<ResourceChange?> LatestAsync(TestDatabase db, int resourceId)
    {
        using var context = db.CreateContext();
        return await context.ResourceChanges.Include(c => c.Fields).Include(c => c.Usages)
            .Where(c => c.ResourceId == resourceId)
            .OrderByDescending(c => c.ResourceChangeId)
            .FirstOrDefaultAsync();
    }
}
