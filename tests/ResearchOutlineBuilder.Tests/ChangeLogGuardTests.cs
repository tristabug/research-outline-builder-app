using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The guard: every action that changes a resource adds exactly one change to its change log,
// of the right kind, and nothing else to the log. A new action that changes a resource has to
// join the list below (and call ChangeLog), or the last test fails. The details of what each
// change records are tested in ChangeLogTests.
public class ChangeLogGuardTests
{
    // An action that changes a resource, given the signed-in user's own resource to change.
    // Returns the resource it changed (Create makes a new one).
    private delegate Task<int> Act(ResearchOutlineContext context, UserData own);

    private static readonly Dictionary<string, (ResourceChangeAction Expected, Act Act)> Actions = new()
    {
        [nameof(ResourceController.CreatePost)] = (ResourceChangeAction.Created, async (c, own) =>
        {
            await new ResourceController(c).SignedInAs(own.User)
                .WithForm(new() { ["Title"] = "New resource", ["Description"] = "New" })
                .CreatePost(ResourceType.Placeholder, returnUrl: null);
            return await c.Resources.Where(r => r.Title == "New resource").Select(r => r.ResourceId).SingleAsync();
        }),
        [nameof(ResourceController.EditPost)] = (ResourceChangeAction.Edited, async (c, own) =>
        {
            await new ResourceController(c).SignedInAs(own.User)
                .WithForm(new() { ["Title"] = "Changed title", ["Description"] = "Changed description" })
                .EditPost(own.ResourceId, returnUrl: null);
            return own.ResourceId;
        }),
        [nameof(ResourceController.ArchivePost)] = (ResourceChangeAction.Archived, (c, own) =>
        {
            new ResourceController(c).SignedInAs(own.User).ArchivePost(own.ResourceId);
            return Task.FromResult(own.ResourceId);
        }),
        [nameof(ResourceController.Restore)] = (ResourceChangeAction.Restored, async (c, own) =>
        {
            await c.Resources.Where(r => r.ResourceId == own.ResourceId)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.IsArchived, true).SetProperty(r => r.DateArchived, DateTime.Now));
            new ResourceController(c).SignedInAs(own.User).Restore(own.ResourceId);
            return own.ResourceId;
        }),
    };

    public static TheoryData<string> ActionNames => new(Actions.Keys);

    [Theory]
    [MemberData(nameof(ActionNames))]
    public async Task Each_action_that_changes_a_resource_adds_exactly_one_change(string action)
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        var before = await ChangeIdsAsync(db);

        int resourceId;
        using (var context = db.CreateContext())
        {
            resourceId = await Actions[action].Act(context, alice);
        }

        using var after = db.CreateContext();
        var added = await after.ResourceChanges.Where(c => !before.Contains(c.ResourceChangeId)).ToListAsync();
        var change = Assert.Single(added);
        Assert.Equal(resourceId, change.ResourceId);
        Assert.Equal(Actions[action].Expected, change.Action);
    }

    [Fact]
    public void Every_action_that_can_change_a_resource_is_in_the_guard_list()
    {
        // every form post on ResourceController; the GET pages only show forms
        var posts = typeof(ResourceController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() != null)
            .Select(m => m.Name)
            .Order();

        Assert.Equal(Actions.Keys.Order(), posts);
    }

    [Fact]
    public async Task The_sample_resources_each_start_with_a_Created_change_dated_when_they_were_created()
    {
        using var db = new TestDatabase();
        using var context = db.CreateContext();

        var resources = await context.Resources.Include(r => r.Changes).ThenInclude(c => c.Usages)
            .Include(r => r.Changes).ThenInclude(c => c.Fields)
            .OrderBy(r => r.ResourceId).ToListAsync();

        Assert.Equal(7, resources.Count);
        Assert.All(resources, r =>
        {
            var change = Assert.Single(r.Changes);
            Assert.Equal(ResourceChangeAction.Created, change.Action);
            Assert.Equal(r.DateCreated, change.DateChanged);
            Assert.Empty(change.Fields);
            Assert.Empty(change.Usages);       // a new resource isn't in any sections
        });
    }

    private static async Task<List<int>> ChangeIdsAsync(TestDatabase db)
    {
        using var context = db.CreateContext();
        return await context.ResourceChanges.Select(c => c.ResourceChangeId).ToListAsync();
    }
}
