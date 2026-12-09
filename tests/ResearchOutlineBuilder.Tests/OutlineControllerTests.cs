using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// My Outlines, Create / Edit Outline, Outline View, and Delete Outline (OutlineController).
// Owners are in RecordOwnerTests and AccessRuleTests; validation in ValidationTests.
public class OutlineControllerTests
{
    [Fact]
    public async Task My_Outlines_lists_only_your_outlines_newest_first()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using (var setup = db.CreateContext())
        {
            // a second, newer outline for Alice
            setup.Outlines.Add(new Outline { Title = "Alice's newer outline", UserId = alice.User.Id,
                DateModified = DateTime.Now.AddMinutes(5) });
            await setup.SaveChangesAsync();
        }
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(alice.User);

        var result = controller.Index();

        var outlines = Assert.IsAssignableFrom<IEnumerable<Outline>>(Assert.IsType<ViewResult>(result).Model).ToList();
        Assert.Equal(["Alice's newer outline", "Alice's outline"], outlines.Select(o => o.Title));
        Assert.All(outlines, o => Assert.Equal(alice.User.Id, o.UserId));   // not Bob's, not the ownerless sample data
    }

    [Fact]
    public async Task Creating_an_outline_saves_it_and_opens_its_Outline_View()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(alice.User);
        var before = DateTime.Now.AddSeconds(-1);

        // dates in a posted form are ignored
        var result = controller.Create(new Outline { Title = "My paper", Description = "About things",
            DateCreated = new DateTime(2000, 1, 1), DateModified = new DateTime(2000, 1, 1) });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        using var check = db.CreateContext();
        var saved = await check.Outlines.SingleAsync(o => o.OutlineId == (int)redirect.RouteValues!["id"]!);
        Assert.Equal(("My paper", "About things"), (saved.Title, saved.Description));
        Assert.True(saved.DateCreated > before && saved.DateModified > before);
        Assert.Equal("Created \"My paper\".", controller.TempData["message"]);
    }

    [Fact]
    public async Task Editing_an_outline_changes_its_title_and_description_only()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        DateTime created;
        using (var setup = db.CreateContext())
            created = (await setup.Outlines.SingleAsync(o => o.OutlineId == alice.OutlineId)).DateCreated;
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(alice.User);
        var before = DateTime.Now.AddSeconds(-1);

        var result = controller.Edit(new Outline { OutlineId = alice.OutlineId, Title = "Renamed", Description = "New",
            DateCreated = new DateTime(2000, 1, 1) });

        Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
        using var check = db.CreateContext();
        var saved = await check.Outlines.SingleAsync(o => o.OutlineId == alice.OutlineId);
        Assert.Equal(("Renamed", "New"), (saved.Title, saved.Description));
        Assert.Equal(created, saved.DateCreated);
        Assert.True(saved.DateModified > before);
    }

    [Fact]
    public async Task The_Outline_View_shows_sections_in_order_with_their_resources_in_the_order_added()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using (var setup = db.CreateContext())
        {
            // a second section above the first, and a second, older link in the first
            var first = await setup.Sections.SingleAsync(s => s.SectionId == alice.SectionId);
            first.Position = 2;
            setup.Sections.Add(new Section { OutlineId = alice.OutlineId, Name = "Top", Position = 1 });
            var older = new Placeholder { Title = "Older", Description = "D", UserId = alice.User.Id };
            setup.Resources.Add(older);
            await setup.SaveChangesAsync();
            setup.SectionResources.Add(new SectionResource { SectionId = alice.SectionId, ResourceId = older.ResourceId,
                DateAdded = DateTime.Now.AddDays(-1) });
            await setup.SaveChangesAsync();
        }
        using var context = db.CreateContext();

        var result = new OutlineController(context).SignedInAs(alice.User).Details(alice.OutlineId);

        var outline = Assert.IsType<Outline>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(["Top", "Alice's section"], outline.Sections.Select(s => s.Name));
        Assert.Equal(["Older", "Alice's resource"],
            outline.Sections.Last().SectionResources.Select(sr => sr.Resource.Title));
    }

    [Fact]
    public async Task Deleting_an_outline_deletes_its_sections_and_links_but_keeps_the_resources()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var result = new OutlineController(context).SignedInAs(alice.User).Delete(new Outline { OutlineId = alice.OutlineId });

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
        using var check = db.CreateContext();
        Assert.False(await check.Outlines.AnyAsync(o => o.OutlineId == alice.OutlineId));
        Assert.False(await check.Sections.AnyAsync(s => s.OutlineId == alice.OutlineId));
        Assert.False(await check.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
        Assert.True(await check.Resources.AnyAsync(r => r.ResourceId == alice.ResourceId));   // still in the library
        Assert.True(await check.Outlines.AnyAsync(o => o.OutlineId == bob.OutlineId));        // others untouched
    }
}
