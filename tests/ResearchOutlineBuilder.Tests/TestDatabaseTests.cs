using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Checks the test helpers themselves, so other tests can rely on them.
public class TestDatabaseTests
{
    [Fact]
    public async Task Two_users_each_get_their_own_account_and_own_their_records()
    {
        using var db = new TestDatabase();

        var (alice, bob) = await db.CreateTwoUsersAsync();

        Assert.NotEqual(alice.User.Id, bob.User.Id);
        Assert.NotEqual(alice.OutlineId, bob.OutlineId);
        Assert.NotEqual(alice.ResourceId, bob.ResourceId);

        using var context = db.CreateContext();
        Assert.Equal(2, await context.Users.CountAsync());
        var aliceOutline = await context.Outlines.Include(o => o.Sections).SingleAsync(o => o.OutlineId == alice.OutlineId);
        Assert.Equal("Alice's outline", aliceOutline.Title);
        Assert.Equal(alice.SectionId, Assert.Single(aliceOutline.Sections).SectionId);
        Assert.Equal("Bob's resource", (await context.Resources.FindAsync(bob.ResourceId))!.Title);

        // each owns their own records
        Assert.Equal(alice.User.Id, aliceOutline.UserId);
        Assert.Equal(bob.User.Id, (await context.Resources.FindAsync(bob.ResourceId))!.UserId);

        // each resource has a change log entry: an edit with one field row and one usage row,
        // pointing at the owner's own outline and section
        var change = await context.ResourceChanges.Include(c => c.Fields).Include(c => c.Usages)
            .SingleAsync(c => c.ResourceChangeId == alice.ChangeId);
        Assert.Equal(alice.ResourceId, change.ResourceId);
        Assert.Equal(ResourceChangeAction.Edited, change.Action);
        Assert.Equal("Title", Assert.Single(change.Fields).FieldName);
        var usage = Assert.Single(change.Usages);
        Assert.Equal((alice.OutlineId, alice.SectionId), (usage.OutlineId, usage.SectionId));
        Assert.Equal(("Alice's outline", "Alice's section"), (usage.OutlineTitle, usage.SectionName));
    }

    [Fact]
    public async Task Each_test_database_starts_fresh()
    {
        using (var first = new TestDatabase())
        {
            await first.CreateUserAsync("someone@example.com");
        }

        using var second = new TestDatabase();
        using var context = second.CreateContext();

        Assert.Equal(0, await context.Users.CountAsync());
    }
}
