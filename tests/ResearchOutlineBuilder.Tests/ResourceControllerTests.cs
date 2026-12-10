using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Create Resource (by type), Edit Resource, Archive, and Restore (ResourceController). What each
// records in the change log is in ChangeLogTests; owners in RecordOwnerTests and AccessRuleTests;
// validation in ValidationTests; the Library's buttons in ResourceLibraryTests.
public class ResourceControllerTests
{
    private static ResourceController Controller(ResearchOutlineContext context, UserData user) =>
        new ResourceController(context).SignedInAs(user.User);

    [Fact]
    public async Task Create_with_no_type_asks_for_the_type_first()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var result = Controller(context, alice).Create(type: null, returnUrl: null);

        Assert.Equal("ChooseType", Assert.IsType<ViewResult>(result).ViewName);
    }

    [Theory]
    [InlineData(ResourceType.JournalArticle, typeof(JournalArticle))]
    [InlineData(ResourceType.NewsArticle, typeof(NewsArticle))]
    [InlineData(ResourceType.Media, typeof(Media))]
    [InlineData(ResourceType.Placeholder, typeof(Placeholder))]
    public async Task Create_with_a_type_shows_that_types_form(ResourceType type, Type expected)
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var view = Assert.IsType<ViewResult>(Controller(context, alice).Create(type, returnUrl: null));

        Assert.Equal("Edit", view.ViewName);
        Assert.IsType(expected, view.Model);
    }

    public static TheoryData<ResourceType, Dictionary<string, string>> EveryType => new()
    {
        { ResourceType.JournalArticle, new() { ["Authors"] = "Smith, J.", ["Year"] = "2021", ["JournalName"] = "Nature",
            ["Volume"] = "3", ["Issue"] = "4", ["Pages"] = "5-6", ["Doi"] = "10.1/x", ["Url"] = "https://example.org/a" } },
        { ResourceType.NewsArticle, new() { ["Authors"] = "Lee, K.", ["Publication"] = "The Paper", ["DatePublished"] = "2024-03-04",
            ["Url"] = "https://example.org/b" } },
        { ResourceType.Media, new() { ["MediaKind"] = "Dataset", ["Creator"] = "Office", ["SourcePublisher"] = "Portal",
            ["Year"] = "2020", ["Url"] = "https://example.org/c" } },
        { ResourceType.Placeholder, new() },
    };

    [Theory]
    [MemberData(nameof(EveryType))]
    public async Task Creating_a_resource_saves_it_as_its_type_with_its_own_fields(ResourceType type, Dictionary<string, string> fields)
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        var form = new Dictionary<string, string>(fields) { ["Title"] = "New one", ["Description"] = "About it" };
        using var context = db.CreateContext();

        var result = await Controller(context, alice).WithForm(form).CreatePost(type, returnUrl: null);

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
        using var check = db.CreateContext();
        var saved = await check.Resources.SingleAsync(r => r.Title == "New one");
        Assert.Equal((type, "About it", false), (saved.ResourceType, saved.Description, saved.IsArchived));
        foreach (var (name, value) in fields)
        {
            object? stored = saved.GetType().GetProperty(name)!.GetValue(saved);
            string text = stored switch { DateTime d => d.ToString("yyyy-MM-dd"), _ => stored?.ToString() ?? "" };
            Assert.Equal(value, text);
        }
    }

    [Fact]
    public async Task Creating_from_another_page_goes_back_to_it_with_the_new_resource_selected()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        string addPage = $"/sections/{alice.SectionId}/resources/add?type=Placeholder";

        var result = await Controller(context, alice).WithForm(new() { ["Title"] = "Picked", ["Description"] = "D" })
            .CreatePost(ResourceType.Placeholder, returnUrl: addPage);

        int id = await context.Resources.Where(r => r.Title == "Picked").Select(r => r.ResourceId).SingleAsync();
        Assert.Equal($"{addPage}&resourceId={id}", Assert.IsType<RedirectResult>(result).Url);
    }

    [Fact]
    public async Task Creating_never_goes_to_another_site()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var result = await Controller(context, alice).WithForm(new() { ["Title"] = "T", ["Description"] = "D" })
            .CreatePost(ResourceType.Placeholder, returnUrl: "https://evil.example.com/");

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
    }

    [Fact]
    public async Task Editing_saves_the_fields_but_never_the_type_or_the_apps_own_fields()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        Resource before;
        using (var setup = db.CreateContext())
            before = await setup.Resources.AsNoTracking().SingleAsync(r => r.ResourceId == alice.ResourceId);
        using var context = db.CreateContext();

        var result = await Controller(context, alice).WithForm(new()
        {
            ["Title"] = "Renamed", ["Description"] = "Changed",
            // none of these can be changed from a form
            ["ResourceType"] = "Media", ["IsArchived"] = "true", ["DateCreated"] = "2000-01-01",
            ["DateArchived"] = "2000-01-01", ["ResourceId"] = "999",
        }).EditPost(alice.ResourceId, returnUrl: $"/resources/{alice.ResourceId}");

        Assert.Equal($"/resources/{alice.ResourceId}", Assert.IsType<RedirectResult>(result).Url);   // back where it came from
        using var check = db.CreateContext();
        var saved = await check.Resources.SingleAsync(r => r.ResourceId == alice.ResourceId);
        Assert.IsType<Placeholder>(saved);
        Assert.Equal(("Renamed", "Changed"), (saved.Title, saved.Description));
        Assert.Equal((ResourceType.Placeholder, false, before.DateCreated, (DateTime?)null),
            (saved.ResourceType, saved.IsArchived, saved.DateCreated, saved.DateArchived));
    }

    [Fact]
    public async Task The_edit_page_shows_the_resource_as_its_own_type()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var view = Assert.IsType<ViewResult>(Controller(context, alice).Edit(alice.ResourceId, returnUrl: "/resources"));

        Assert.Equal(alice.ResourceId, Assert.IsType<Placeholder>(view.Model).ResourceId);
        Assert.Equal("/resources", view.ViewData["ReturnUrl"]);
    }

    [Fact]
    public async Task Archiving_sets_it_archived_and_keeps_it_in_its_sections()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        var before = DateTime.Now.AddSeconds(-1);

        var result = Controller(context, alice).ArchivePost(alice.ResourceId);

        Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
        using var check = db.CreateContext();
        var saved = await check.Resources.SingleAsync(r => r.ResourceId == alice.ResourceId);
        Assert.True(saved.IsArchived);
        Assert.True(saved.DateArchived > before);
        Assert.True(await check.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
    }

    [Fact]
    public async Task The_archive_page_lists_where_its_used_and_skips_resources_already_archived()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();

        var page = Assert.IsType<ViewResult>(Controller(context, alice).Archive(alice.ResourceId));
        Assert.Equal("Alice's section", Assert.IsAssignableFrom<Resource>(page.Model).SectionResources.Single().Section.Name);

        Controller(context, alice).ArchivePost(alice.ResourceId);
        var again = Assert.IsType<RedirectToActionResult>(Controller(context, alice).Archive(alice.ResourceId));
        Assert.Equal(("Index", "archived"), (again.ActionName, again.RouteValues!["status"]));
    }

    [Fact]
    public async Task Restoring_clears_archived_and_goes_back_to_the_Archived_tab()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        Controller(context, alice).ArchivePost(alice.ResourceId);

        var result = Controller(context, alice).Restore(alice.ResourceId);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(("Index", "archived"), (redirect.ActionName, redirect.RouteValues!["status"]));
        using var check = db.CreateContext();
        var saved = await check.Resources.SingleAsync(r => r.ResourceId == alice.ResourceId);
        Assert.Equal((false, (DateTime?)null), (saved.IsArchived, saved.DateArchived));
        Assert.True(await check.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
    }
}
