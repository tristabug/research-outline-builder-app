using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Adding the same resource to a section twice at almost the same moment (a double-click on Add,
// or two tabs): both requests can pass the "already in this section" check before either saves.
// The database's rule that a resource is in a section only once refuses the second save, and
// that gets the same message as the check, not a crash (#85).
public class DuplicateAddTests
{
    // Just before the controller's save, another "request" adds the given link and commits it,
    // the way the first of two simultaneous requests would. Runs once.
    private sealed class AnotherRequestAddsFirst(TestDatabase db, Func<SectionResource> link) : SaveChangesInterceptor
    {
        private bool done;

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (!done)
            {
                done = true;
                using var other = db.CreateContext();
                other.SectionResources.Add(link());
                other.SaveChanges();
            }
            return result;
        }
    }

    private static ResearchOutlineContext ContextWith(TestDatabase db, IInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<ResearchOutlineContext>()
            .UseSqlite(db.Connection).AddInterceptors(interceptor).Options);

    // Alice gets a second resource that isn't in her section yet
    private static async Task<int> SpareResourceAsync(TestDatabase db, UserData alice)
    {
        using var context = db.CreateContext();
        var spare = new Placeholder { Title = "Spare", Description = "d", UserId = alice.User.Id };
        context.Resources.Add(spare);
        await context.SaveChangesAsync();
        return spare.ResourceId;
    }

    [Fact]
    public async Task When_another_request_adds_it_first_the_second_gets_already_in_this_section_not_a_crash()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int spare = await SpareResourceAsync(db, alice);
        var race = new AnotherRequestAddsFirst(db, () => new SectionResource
        {
            SectionId = alice.SectionId, ResourceId = spare, Notes = "From the first request", DateAdded = DateTime.Now,
        });

        IActionResult result;
        using (var context = ContextWith(db, race))
        {
            var controller = new SectionResourceController(context).SignedInAs(alice.User);
            result = controller.Add(alice.SectionId, new AddResourceViewModel { ResourceId = spare, Notes = "From the second request" });

            // the form again, with the same message as when the check finds it
            var view = Assert.IsType<ViewResult>(result);
            Assert.IsType<AddResourceViewModel>(view.Model);
            Assert.Equal("\"Spare\" is already in Alice's section.",
                Assert.Single(controller.ModelState["ResourceId"]!.Errors).ErrorMessage);
        }

        // the first request's link is the only one; the second saved nothing
        using var after = db.CreateContext();
        var link = Assert.Single(await after.SectionResources.Where(sr => sr.ResourceId == spare).ToListAsync());
        Assert.Equal("From the first request", link.Notes);
    }

    [Fact]
    public async Task Any_other_save_failure_still_throws()
    {
        // a failure that isn't a duplicate (here, the resource is deleted just before the save,
        // so the new link points at nothing) isn't swallowed as "already in this section"
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        int spare = await SpareResourceAsync(db, alice);
        var deleteResourceFirst = new DeleteBeforeSave(db, spare);

        using var context = ContextWith(db, deleteResourceFirst);
        var controller = new SectionResourceController(context).SignedInAs(alice.User);

        Assert.Throws<DbUpdateException>(() =>
            controller.Add(alice.SectionId, new AddResourceViewModel { ResourceId = spare }));
    }

    private sealed class DeleteBeforeSave(TestDatabase db, int resourceId) : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            using var other = db.CreateContext();
            other.Resources.Where(r => r.ResourceId == resourceId).ExecuteDelete();
            return result;
        }
    }
}
