using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

public class OutlineControllerTests
{
    [Fact]
    public async Task My_Outlines_lists_outlines_newest_first_for_a_signed_in_user()
    {
        using var db = new TestDatabase();
        var user = await db.CreateUserAsync("someone@example.com");
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(user);

        var result = controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        var outlines = Assert.IsAssignableFrom<IEnumerable<Outline>>(view.Model).ToList();
        Assert.Equal(2, outlines.Count);   // the sample data, until #39 shows only your own
        Assert.Equal(outlines.OrderByDescending(o => o.DateModified), outlines);
    }
}
