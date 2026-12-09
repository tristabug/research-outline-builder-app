using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Add Resource to Section, Edit Notes, and Remove (SectionResourceController). Adding the same
// resource twice, including two at once, is in DuplicateAddTests; owners in AccessRuleTests and
// OwnListsTests.
public class SectionResourceControllerTests
{
    // a second, active resource of Alice's, not in any section yet
    private static async Task<int> NewResourceAsync(TestDatabase db, UserData user, string title, bool archived = false)
    {
        using var context = db.CreateContext();
        var resource = new Placeholder { Title = title, Description = "D", UserId = user.User.Id,
            IsArchived = archived, DateArchived = archived ? DateTime.Now : null };
        context.Resources.Add(resource);
        await context.SaveChangesAsync();
        return resource.ResourceId;
    }

    private static SectionResourceController Controller(ResearchOutlineContext context, UserData user) =>
        new SectionResourceController(context).SignedInAs(user.User);

    [Fact]
    public async Task A_valid_add_saves_the_link_and_its_notes_and_goes_back_to_the_section()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await NewResourceAsync(db, alice, "Another");
        DateTime modified;
        using (var setup = db.CreateContext())
            modified = (await setup.Outlines.SingleAsync(o => o.OutlineId == alice.OutlineId)).DateModified;
        using var context = db.CreateContext();

        var result = Controller(context, alice).Add(alice.SectionId, new AddResourceViewModel { ResourceId = id, Notes = "  For the intro  " });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(("Outline", "Details", alice.OutlineId, $"section-{alice.SectionId}"),
            (redirect.ControllerName, redirect.ActionName, (int)redirect.RouteValues!["id"]!, redirect.Fragment));
        using var check = db.CreateContext();
        var link = await check.SectionResources.SingleAsync(sr => sr.SectionId == alice.SectionId && sr.ResourceId == id);
        Assert.Equal("For the intro", link.Notes);
        Assert.True((await check.Outlines.SingleAsync(o => o.OutlineId == alice.OutlineId)).DateModified > modified);
    }

    [Fact]
    public async Task Blank_notes_are_saved_as_none()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await NewResourceAsync(db, alice, "Another");
        using var context = db.CreateContext();

        Controller(context, alice).Add(alice.SectionId, new AddResourceViewModel { ResourceId = id, Notes = "   " });

        using var check = db.CreateContext();
        Assert.Null((await check.SectionResources.SingleAsync(sr => sr.ResourceId == id)).Notes);
    }

    [Fact]
    public async Task An_archived_resource_is_refused_and_nothing_is_saved()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int id = await NewResourceAsync(db, alice, "Old one", archived: true);
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();
        var controller = Controller(context, alice);

        var result = controller.Add(alice.SectionId, new AddResourceViewModel { ResourceId = id, Notes = "N" });

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("\"Old one\" is archived. Restore it in the Resource Library before adding it to a section.",
            Assert.Single(controller.ModelState["ResourceId"]!.Errors).ErrorMessage);
        var model = Assert.IsType<AddResourceViewModel>(view.Model);
        Assert.Equal("N", model.Notes);                                     // what was typed is kept
        Assert.DoesNotContain(model.Resources, r => r.ResourceId == id);    // and it isn't offered
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task Choosing_no_resource_asks_for_one()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();
        var controller = Controller(context, alice);

        Assert.IsType<ViewResult>(controller.Add(alice.SectionId, new AddResourceViewModel { ResourceId = null }));

        Assert.Equal("Please choose a resource.", Assert.Single(controller.ModelState["ResourceId"]!.Errors).ErrorMessage);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task The_page_offers_active_resources_not_in_the_section_filtered_by_type_and_title()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int chart = await NewResourceAsync(db, alice, "Bar chart idea");
        await NewResourceAsync(db, alice, "Map idea");
        await NewResourceAsync(db, alice, "Archived chart", archived: true);
        using var context = db.CreateContext();

        var all = Assert.IsType<AddResourceViewModel>(Assert.IsType<ViewResult>(
            Controller(context, alice).Add(alice.SectionId, type: null, search: null, resourceId: chart)).Model);
        var searched = Assert.IsType<AddResourceViewModel>(Assert.IsType<ViewResult>(
            Controller(context, alice).Add(alice.SectionId, ResourceType.Placeholder, search: " chart ", resourceId: null)).Model);
        var otherType = Assert.IsType<AddResourceViewModel>(Assert.IsType<ViewResult>(
            Controller(context, alice).Add(alice.SectionId, ResourceType.Media, search: null, resourceId: null)).Model);

        // Alice's own resource is already in the section; the archived one is never offered
        Assert.Equal(["Bar chart idea", "Map idea"], all.Resources.Select(r => r.Title));
        Assert.Equal(chart, all.ResourceId);                           // a new resource comes back selected
        Assert.Equal(["Bar chart idea"], searched.Resources.Select(r => r.Title));
        Assert.Equal("chart", searched.Search);
        Assert.Empty(otherType.Resources);
    }

    [Fact]
    public async Task Editing_notes_saves_them_trimmed_or_clears_them()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();

        using (var context = db.CreateContext())
        {
            var result = Controller(context, alice).EditNotes(new SectionResource { SectionResourceId = alice.LinkId, Notes = " New notes " });
            Assert.Equal($"section-{alice.SectionId}", Assert.IsType<RedirectToActionResult>(result).Fragment);
        }
        using (var check = db.CreateContext())
            Assert.Equal("New notes", (await check.SectionResources.SingleAsync(sr => sr.SectionResourceId == alice.LinkId)).Notes);

        using (var context = db.CreateContext())
            Controller(context, alice).EditNotes(new SectionResource { SectionResourceId = alice.LinkId, Notes = "" });
        using (var check = db.CreateContext())
            Assert.Null((await check.SectionResources.SingleAsync(sr => sr.SectionResourceId == alice.LinkId)).Notes);
    }

    [Fact]
    public async Task Removing_takes_it_out_of_the_section_but_keeps_it_in_the_library()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = Controller(context, alice);

        var result = controller.Remove(alice.LinkId);

        Assert.Equal($"section-{alice.SectionId}", Assert.IsType<RedirectToActionResult>(result).Fragment);
        Assert.Contains("It's still in the Resource Library.", (string)controller.TempData["message"]!);
        using var check = db.CreateContext();
        Assert.False(await check.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
        Assert.True(await check.Resources.AnyAsync(r => r.ResourceId == alice.ResourceId && !r.IsArchived));
    }
}
