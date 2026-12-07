using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Lists, counts, and searches only include your own records. (My Outlines is in
// OutlineControllerTests.) The sample data has no owner, so it's in none of these lists.
public class OwnListsTests
{
    // Alice gets a second resource, archived, so both of the library's tabs have something
    private static async Task<(UserData Alice, UserData Bob, int AliceArchived)> SetUpAsync(TestDatabase db)
    {
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var archived = new Placeholder
        {
            Title = "Alice's archived resource", Description = "Old", UserId = alice.User.Id,
            IsArchived = true, DateArchived = DateTime.Now,
        };
        context.Resources.Add(archived);
        await context.SaveChangesAsync();
        return (alice, bob, archived.ResourceId);
    }

    [Fact]
    public async Task The_Resource_Library_lists_and_counts_only_your_resources()
    {
        using var db = new TestDatabase();
        var (alice, bob, aliceArchived) = await SetUpAsync(db);
        using var context = db.CreateContext();
        var controller = new ResourceController(context).SignedInAs(alice.User);

        var active = (ResourceLibraryViewModel)Assert.IsType<ViewResult>(controller.Index(status: null, type: null, search: null)).Model!;
        var archived = (ResourceLibraryViewModel)Assert.IsType<ViewResult>(controller.Index(status: "archived", type: null, search: null)).Model!;

        Assert.Equal([alice.ResourceId], active.Items.Select(i => i.Resource.ResourceId));
        Assert.Equal([aliceArchived], archived.Items.Select(i => i.Resource.ResourceId));
        Assert.Equal(1, active.ActiveCount);       // not Bob's, not the 7 sample resources
        Assert.Equal(1, active.ArchivedCount);
        Assert.Equal(1, Assert.Single(active.Items).SectionCount);   // the one link in Alice's own section
    }

    [Fact]
    public async Task Searching_the_Resource_Library_only_finds_your_resources()
    {
        using var db = new TestDatabase();
        var (alice, bob, _) = await SetUpAsync(db);
        using var context = db.CreateContext();
        var controller = new ResourceController(context).SignedInAs(alice.User);

        // "resource" is in every test resource's title, Alice's and Bob's
        var found = (ResourceLibraryViewModel)Assert.IsType<ViewResult>(controller.Index(null, null, search: "resource")).Model!;
        var bobs = (ResourceLibraryViewModel)Assert.IsType<ViewResult>(controller.Index(null, null, search: "Bob")).Model!;

        Assert.Equal([alice.ResourceId], found.Items.Select(i => i.Resource.ResourceId));
        Assert.Empty(bobs.Items);
    }

    [Fact]
    public async Task Add_Resource_to_Section_only_offers_your_active_resources()
    {
        using var db = new TestDatabase();
        var (alice, bob, aliceArchived) = await SetUpAsync(db);
        using (var setup = db.CreateContext())
        {
            // a second active resource for Alice that isn't in her section yet
            setup.Resources.Add(new Placeholder { Title = "Alice's spare resource", Description = "d", UserId = alice.User.Id });
            await setup.SaveChangesAsync();
        }
        using var context = db.CreateContext();
        var controller = new SectionResourceController(context).SignedInAs(alice.User);

        var model = (AddResourceViewModel)Assert.IsType<ViewResult>(
            controller.Add(alice.SectionId, type: null, search: null, resourceId: null)).Model!;

        // her spare one only: her first resource is already in this section, her archived one
        // can't be added, and Bob's and the sample data aren't hers
        Assert.Equal(["Alice's spare resource"], model.Resources.Select(r => r.Title));
    }

    [Fact]
    public async Task A_resource_id_for_someone_elses_resource_isnt_preselected()
    {
        // Add Resource to Section can pre-select a resource (after "Create New Resource")
        using var db = new TestDatabase();
        var (alice, bob, _) = await SetUpAsync(db);
        using var context = db.CreateContext();
        var controller = new SectionResourceController(context).SignedInAs(alice.User);

        var model = (AddResourceViewModel)Assert.IsType<ViewResult>(
            controller.Add(alice.SectionId, type: null, search: null, resourceId: bob.ResourceId)).Model!;

        Assert.Null(model.ResourceId);
    }
}
