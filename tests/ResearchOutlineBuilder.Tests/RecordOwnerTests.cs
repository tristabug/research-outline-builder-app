using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// New outlines and resources are owned by the signed-in user, and a posted form can't
// choose a different owner.
public class RecordOwnerTests
{
    [Fact]
    public async Task A_new_outline_is_owned_by_the_signed_in_user()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(alice.User);

        var result = controller.Create(new Outline { Title = "My paper" });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        int id = (int)redirect.RouteValues!["id"]!;
        using var check = db.CreateContext();
        Assert.Equal(alice.User.Id, (await check.Outlines.FindAsync(id))!.UserId);
    }

    [Fact]
    public async Task A_posted_owner_is_ignored_when_creating_an_outline()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = new OutlineController(context).SignedInAs(alice.User);

        var result = controller.Create(new Outline { Title = "My paper", UserId = bob.User.Id });

        int id = (int)Assert.IsType<RedirectToActionResult>(result).RouteValues!["id"]!;
        using var check = db.CreateContext();
        Assert.Equal(alice.User.Id, (await check.Outlines.FindAsync(id))!.UserId);
    }

    [Fact]
    public async Task A_new_resource_is_owned_by_the_signed_in_user_even_if_the_form_names_someone_else()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = new ResourceController(context)
            .SignedInAs(alice.User)
            .WithForm(new()
            {
                ["Title"] = "An idea to source later",
                ["Description"] = "Need a chart comparing X and Y",
                ["UserId"] = bob.User.Id,   // a forged field
            });

        var result = await controller.CreatePost(ResourceType.Placeholder, returnUrl: null);

        Assert.IsType<RedirectToActionResult>(result);
        using var check = db.CreateContext();
        var saved = check.Resources.Single(r => r.Title == "An idea to source later");
        Assert.Equal(alice.User.Id, saved.UserId);
    }

    [Fact]
    public async Task Editing_a_resource_cannot_change_its_owner()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var controller = new ResourceController(context)
            .SignedInAs(alice.User)
            .WithForm(new()
            {
                ["Title"] = "Alice's resource, renamed",
                ["Description"] = "Still Alice's",
                ["UserId"] = bob.User.Id,   // a forged field
            });

        await controller.EditPost(alice.ResourceId, returnUrl: null);

        using var check = db.CreateContext();
        var saved = (await check.Resources.FindAsync(alice.ResourceId))!;
        Assert.Equal("Alice's resource, renamed", saved.Title);
        Assert.Equal(alice.User.Id, saved.UserId);
    }
}
