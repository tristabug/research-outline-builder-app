using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Users can't see or change each other's data. Every action that takes an outline, section,
// link, or resource ID is tried on someone else's record (Not Found, and nothing changes)
// and on your own (it works), so a Not Found always comes from the owner check.
public class AccessRuleTests
{
    // An action, given who's signed in, whose records it targets, and a resource of the
    // signed-in user's own (for adding a resource to a section).
    private delegate Task<IActionResult> Act(ResearchOutlineContext context, ApplicationUser signedIn,
        UserData target, UserData own);

    private static readonly Dictionary<string, Act> Actions = new()
    {
        // outlines
        ["Outline View"] = (c, u, t, _) => Sync(new OutlineController(c).SignedInAs(u).Details(t.OutlineId)),
        ["Edit outline page"] = (c, u, t, _) => Sync(new OutlineController(c).SignedInAs(u).Edit(t.OutlineId)),
        ["Edit outline save"] = (c, u, t, _) => Sync(new OutlineController(c).SignedInAs(u)
            .Edit(new Outline { OutlineId = t.OutlineId, Title = "Changed" })),
        ["Delete outline page"] = (c, u, t, _) => Sync(new OutlineController(c).SignedInAs(u).Delete(t.OutlineId)),
        ["Delete outline confirm"] = (c, u, t, _) => Sync(new OutlineController(c).SignedInAs(u)
            .Delete(new Outline { OutlineId = t.OutlineId })),

        // sections
        ["Add section page"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u).Add(t.OutlineId)),
        ["Add section save"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u)
            .Add(new Section { OutlineId = t.OutlineId, Name = "New section" })),
        ["Edit section page"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u).Edit(t.SectionId)),
        ["Edit section save"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u)
            .Edit(new Section { SectionId = t.SectionId, Name = "Changed" })),
        ["Delete section page"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u).Delete(t.SectionId)),
        ["Delete section confirm"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u)
            .Delete(new Section { SectionId = t.SectionId })),
        ["Move section up"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u).MoveUp(t.SectionId)),
        ["Move section down"] = (c, u, t, _) => Sync(new SectionController(c).SignedInAs(u).MoveDown(t.SectionId)),

        // resources in sections (links)
        ["Add Resource to Section page"] = (c, u, t, _) => Sync(new SectionResourceController(c).SignedInAs(u)
            .Add(t.SectionId, type: null, search: null, resourceId: null)),
        ["Add Resource to Section save"] = (c, u, t, own) => Sync(new SectionResourceController(c).SignedInAs(u)
            .Add(t.SectionId, new AddResourceViewModel { ResourceId = own.ResourceId })),
        ["Edit notes page"] = (c, u, t, _) => Sync(new SectionResourceController(c).SignedInAs(u).EditNotes(t.LinkId)),
        ["Edit notes save"] = (c, u, t, _) => Sync(new SectionResourceController(c).SignedInAs(u)
            .EditNotes(new SectionResource { SectionResourceId = t.LinkId, Notes = "Changed" })),
        ["Remove from section"] = (c, u, t, _) => Sync(new SectionResourceController(c).SignedInAs(u).Remove(t.LinkId)),

        // resources
        ["Resource Details"] = (c, u, t, _) => Sync(new ResourceController(c).SignedInAs(u).Details(t.ResourceId)),
        ["Edit resource page"] = (c, u, t, _) => Sync(new ResourceController(c).SignedInAs(u).Edit(t.ResourceId, returnUrl: null)),
        ["Edit resource save"] = (c, u, t, _) => new ResourceController(c).SignedInAs(u)
            .WithForm(new() { ["Title"] = "Changed", ["Description"] = "Changed" })
            .EditPost(t.ResourceId, returnUrl: null),
        ["Archive resource page"] = (c, u, t, _) => Sync(new ResourceController(c).SignedInAs(u).Archive(t.ResourceId)),
        ["Archive resource confirm"] = (c, u, t, _) => Sync(new ResourceController(c).SignedInAs(u).ArchivePost(t.ResourceId)),
        ["Restore resource"] = (c, u, t, _) => Sync(new ResourceController(c).SignedInAs(u).Restore(t.ResourceId)),
    };

    private static Task<IActionResult> Sync(IActionResult result) => Task.FromResult(result);

    public static TheoryData<string> ActionNames => new(Actions.Keys);

    [Theory]
    [MemberData(nameof(ActionNames))]
    public async Task Someone_elses_record_is_Not_Found_and_nothing_changes(string action)
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();

        using var context = db.CreateContext();
        var result = await Actions[action](context, alice.User, target: bob, own: alice);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Theory]
    [MemberData(nameof(ActionNames))]
    public async Task Your_own_record_is_found(string action)
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        using var context = db.CreateContext();
        var result = await Actions[action](context, alice.User, target: alice, own: alice);

        Assert.IsNotType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Someone_elses_resource_cant_be_added_to_your_section()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();
        var controller = new SectionResourceController(context).SignedInAs(alice.User);

        // Alice's own section, Bob's resource
        var result = controller.Add(alice.SectionId, new AddResourceViewModel { ResourceId = bob.ResourceId });

        Assert.IsType<ViewResult>(result);   // the form again, with an error
        Assert.Contains("no longer exists", controller.ModelState["ResourceId"]!.Errors.Single().ErrorMessage);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task Nothing_is_found_for_records_with_no_owner_yet()
    {
        // the sample data has no owner until the first account claims it
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var result = new OutlineController(context).SignedInAs(alice.User).Details(1);   // a sample outline

        Assert.IsType<NotFoundResult>(result);
    }
}
