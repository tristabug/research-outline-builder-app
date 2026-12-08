using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The change log tables' rules (Models/DataLayer/Configuration/ConfigureResourceChange*.cs):
// the log outlives the outlines and sections it mentions, and nothing deletes it through a
// resource or an entry. Each test user's resource has an Edited entry with a field row and
// a usage row for their own section (TestDatabase.CreateTwoUsersAsync).
public class ChangeLogTablesTests
{
    [Fact]
    public async Task Deleting_a_section_keeps_its_usage_rows_with_the_section_cleared()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        using (var context = db.CreateContext())
        {
            new SectionController(context).SignedInAs(alice.User).Delete(new Section { SectionId = alice.SectionId });
        }

        using var after = db.CreateContext();
        var usage = await after.ResourceChangeUsages.SingleAsync(u => u.ResourceChangeId == alice.ChangeId);
        Assert.Null(usage.SectionId);
        Assert.Equal("Alice's section", usage.SectionName);       // the copied name stays
        Assert.Equal(alice.OutlineId, usage.OutlineId);           // the outline wasn't deleted
    }

    [Fact]
    public async Task Deleting_an_outline_keeps_its_usage_rows_with_the_outline_and_section_cleared()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        using (var context = db.CreateContext())
        {
            new OutlineController(context).SignedInAs(alice.User).Delete(new Outline { OutlineId = alice.OutlineId });
        }

        using var after = db.CreateContext();
        Assert.False(await after.Outlines.AnyAsync(o => o.OutlineId == alice.OutlineId));
        var usage = await after.ResourceChangeUsages.SingleAsync(u => u.ResourceChangeId == alice.ChangeId);
        Assert.Null(usage.OutlineId);
        Assert.Null(usage.SectionId);
        Assert.Equal(("Alice's outline", "Alice's section"), (usage.OutlineTitle, usage.SectionName));
        Assert.True(await after.ResourceChanges.AnyAsync(c => c.ResourceChangeId == alice.ChangeId));
        Assert.True(await after.ResourceChangeFields.AnyAsync(f => f.ResourceChangeId == alice.ChangeId));
    }

    [Fact]
    public async Task Deleting_an_outline_leaves_other_usage_rows_alone()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        string bobsBefore = await UsagesAsync(db, bob.ChangeId);

        using (var context = db.CreateContext())
        {
            new OutlineController(context).SignedInAs(alice.User).Delete(new Outline { OutlineId = alice.OutlineId });
        }

        Assert.Equal(bobsBefore, await UsagesAsync(db, bob.ChangeId));
    }

    [Fact]
    public async Task The_database_refuses_to_delete_an_outline_its_usage_rows_still_point_to()
    {
        // why OutlineController.Delete clears OutlineId first: the database won't do it
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        using var context = db.CreateContext();
        await Assert.ThrowsAnyAsync<Exception>(() =>
            context.Outlines.Where(o => o.OutlineId == alice.OutlineId).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task A_resource_with_a_change_log_cant_be_deleted()
    {
        // a resource in no sections, whose only entry has no field or usage rows, so nothing
        // but the resource-to-log rule can block the delete
        using var db = new TestDatabase();
        var alice = await db.CreateUserAsync("alice@example.com");
        using var context = db.CreateContext();
        var resource = new Placeholder { Title = "Alone", Description = "In no sections", UserId = alice.Id };
        resource.Changes.Add(new ResourceChange { Action = ResourceChangeAction.Created });
        context.Resources.Add(resource);
        await context.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            context.Resources.Where(r => r.ResourceId == resource.ResourceId).ExecuteDeleteAsync());
        Assert.Equal(1, await context.ResourceChanges.CountAsync(c => c.ResourceId == resource.ResourceId));
    }

    [Fact]
    public async Task A_change_log_entry_with_rows_cant_be_deleted()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            context.ResourceChanges.Where(c => c.ResourceChangeId == alice.ChangeId).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Change_log_entries_are_only_yours_when_the_resource_is()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        Assert.Equal([alice.ChangeId], await context.ResourceChanges.OwnedBy(alice.User.Id).Select(c => c.ResourceChangeId).ToListAsync());
        Assert.Equal([bob.ChangeId], await context.ResourceChanges.OwnedBy(bob.User.Id).Select(c => c.ResourceChangeId).ToListAsync());
        Assert.Empty(await context.ResourceChanges.OwnedBy(null).ToListAsync());
    }

    [Fact]
    public async Task Actions_are_stored_as_text()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var stored = await context.Database
            .SqlQuery<string>($"SELECT Action AS Value FROM ResourceChanges WHERE ResourceChangeId = {alice.ChangeId}")
            .SingleAsync();

        Assert.Equal("Edited", stored);
    }

    private static async Task<string> UsagesAsync(TestDatabase db, int changeId)
    {
        using var context = db.CreateContext();
        var rows = await context.ResourceChangeUsages.Where(u => u.ResourceChangeId == changeId)
            .Select(u => new { u.OutlineId, u.OutlineTitle, u.SectionId, u.SectionName }).ToListAsync();
        return System.Text.Json.JsonSerializer.Serialize(rows);
    }
}
