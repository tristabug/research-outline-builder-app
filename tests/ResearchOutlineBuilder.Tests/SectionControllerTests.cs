using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Add / Edit Section, Delete Section, and moving sections up and down (SectionController).
// Owners are in AccessRuleTests; validation in ValidationTests.
public class SectionControllerTests
{
    // Alice's outline with three sections, A, B, and C, in that order (her test section is A)
    private static async Task<(TestDatabase Db, UserData Alice, int[] Ids)> ThreeSectionsAsync()
    {
        var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        (await context.Sections.SingleAsync(s => s.SectionId == alice.SectionId)).Name = "A";
        var b = new Section { OutlineId = alice.OutlineId, Name = "B", Position = 2 };
        var c = new Section { OutlineId = alice.OutlineId, Name = "C", Position = 3 };
        context.Sections.AddRange(b, c);
        await context.SaveChangesAsync();
        return (db, alice, [alice.SectionId, b.SectionId, c.SectionId]);
    }

    private static async Task<List<(string Name, int Position)>> OrderAsync(TestDatabase db, int outlineId)
    {
        using var context = db.CreateContext();
        return (await context.Sections.Where(s => s.OutlineId == outlineId).OrderBy(s => s.Position)
            .Select(s => new { s.Name, s.Position }).ToListAsync())
            .Select(s => (s.Name, s.Position)).ToList();
    }

    private static async Task<DateTime> OutlineModifiedAsync(TestDatabase db, int outlineId)
    {
        using var context = db.CreateContext();
        return (await context.Outlines.SingleAsync(o => o.OutlineId == outlineId)).DateModified;
    }

    [Fact]
    public async Task A_new_section_goes_at_the_bottom_with_its_name_trimmed()
    {
        var (db, alice, ids) = await ThreeSectionsAsync();
        using var _ = db;
        using var context = db.CreateContext();
        var modified = await OutlineModifiedAsync(db, alice.OutlineId);
        var controller = new SectionController(context).SignedInAs(alice.User);

        // a posted position is ignored
        var result = controller.Add(new Section { OutlineId = alice.OutlineId, Name = "  Conclusion  ", Notes = "Wrap up", Position = 1 });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(("Outline", "Details"), (redirect.ControllerName, redirect.ActionName));
        Assert.StartsWith("section-", redirect.Fragment);   // scrolled to the new section
        Assert.Equal([("A", 1), ("B", 2), ("C", 3), ("Conclusion", 4)], await OrderAsync(db, alice.OutlineId));
        Assert.True(await OutlineModifiedAsync(db, alice.OutlineId) > modified);
    }

    [Fact]
    public async Task The_first_section_of_an_empty_outline_is_number_1()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int outlineId;
        using (var setup = db.CreateContext())
        {
            var empty = new Outline { Title = "Empty", UserId = alice.User.Id };
            setup.Outlines.Add(empty);
            await setup.SaveChangesAsync();
            outlineId = empty.OutlineId;
        }
        using var context = db.CreateContext();

        new SectionController(context).SignedInAs(alice.User).Add(new Section { OutlineId = outlineId, Name = "Introduction" });

        Assert.Equal([("Introduction", 1)], await OrderAsync(db, outlineId));
    }

    [Fact]
    public async Task Editing_a_section_changes_its_name_and_notes_but_not_its_outline_or_position()
    {
        var (db, alice, ids) = await ThreeSectionsAsync();
        using var _ = db;
        int otherOutline;
        using (var setup = db.CreateContext())
        {
            var other = new Outline { Title = "Other", UserId = alice.User.Id };
            setup.Outlines.Add(other);
            await setup.SaveChangesAsync();
            otherOutline = other.OutlineId;
        }
        using var context = db.CreateContext();

        new SectionController(context).SignedInAs(alice.User)
            .Edit(new Section { SectionId = ids[1], Name = " Results ", Notes = "Numbers", OutlineId = otherOutline, Position = 9 });

        using var check = db.CreateContext();
        var saved = await check.Sections.SingleAsync(s => s.SectionId == ids[1]);
        Assert.Equal(("Results", "Numbers", alice.OutlineId, 2), (saved.Name, saved.Notes, saved.OutlineId, saved.Position));
    }

    [Fact]
    public async Task Deleting_a_section_removes_its_links_keeps_the_resources_and_renumbers_the_rest()
    {
        var (db, alice, ids) = await ThreeSectionsAsync();
        using var _ = db;
        using var context = db.CreateContext();

        var result = new SectionController(context).SignedInAs(alice.User).Delete(new Section { SectionId = ids[0] });

        Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
        Assert.Equal([("B", 1), ("C", 2)], await OrderAsync(db, alice.OutlineId));
        using var check = db.CreateContext();
        Assert.False(await check.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
        Assert.True(await check.Resources.AnyAsync(r => r.ResourceId == alice.ResourceId));
    }

    [Fact]
    public async Task Moving_a_section_up_or_down_swaps_it_with_its_neighbor()
    {
        var (db, alice, ids) = await ThreeSectionsAsync();
        using var _ = db;

        using (var context = db.CreateContext())
        {
            var modified = await OutlineModifiedAsync(db, alice.OutlineId);
            var result = new SectionController(context).SignedInAs(alice.User).MoveUp(ids[2]);   // C up
            Assert.Equal($"section-{ids[2]}", Assert.IsType<RedirectToActionResult>(result).Fragment);
            Assert.True(await OutlineModifiedAsync(db, alice.OutlineId) > modified);
        }
        Assert.Equal([("A", 1), ("C", 2), ("B", 3)], await OrderAsync(db, alice.OutlineId));

        using (var context = db.CreateContext())
            new SectionController(context).SignedInAs(alice.User).MoveDown(ids[0]);   // A down
        Assert.Equal([("C", 1), ("A", 2), ("B", 3)], await OrderAsync(db, alice.OutlineId));
    }

    [Fact]
    public async Task Moving_the_top_section_up_or_the_bottom_one_down_changes_nothing()
    {
        var (db, alice, ids) = await ThreeSectionsAsync();
        using var _ = db;
        string before = await db.SnapshotAsync();

        using (var context = db.CreateContext())
        {
            Assert.IsType<RedirectToActionResult>(new SectionController(context).SignedInAs(alice.User).MoveUp(ids[0]));
            Assert.IsType<RedirectToActionResult>(new SectionController(context).SignedInAs(alice.User).MoveDown(ids[2]));
        }

        Assert.Equal(before, await db.SnapshotAsync());   // not even the outline's DateModified
    }
}
