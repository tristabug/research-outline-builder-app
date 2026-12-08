using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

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
}
