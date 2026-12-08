using System.Net;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// Deleting an account deletes it and everything it owns (including its resources' change
// log), and nothing else.
// (Models/DataLayer/AccountDeletion.cs and the Delete account page.)
public class AccountDeletionTests
{
    // Alice gets a second, archived resource, so archived ones are covered too
    private static async Task<(UserData Alice, UserData Bob)> SetUpAsync(TestDatabase db)
    {
        var (alice, bob) = await db.CreateTwoUsersAsync();
        using var context = db.CreateContext();
        context.Resources.Add(new Placeholder
        {
            Title = "Alice's archived resource", Description = "Old", UserId = alice.User.Id,
            IsArchived = true, DateArchived = DateTime.Now,
        });
        await context.SaveChangesAsync();
        return (alice, bob);
    }

    [Fact]
    public async Task Deleting_an_account_deletes_it_and_everything_it_owns()
    {
        using var db = new TestDatabase();
        var (alice, _) = await SetUpAsync(db);

        var deleted = await new AccountDeletion(db.CreateContext()).DeleteAsync(alice.User.Id);

        Assert.Equal(new AccountDeletion.Deleted(Outlines: 1, Sections: 1, Links: 1, Resources: 2), deleted);
        using var context = db.CreateContext();
        Assert.False(await context.Users.AnyAsync(u => u.Id == alice.User.Id));
        Assert.False(await context.Outlines.AnyAsync(o => o.OutlineId == alice.OutlineId));
        Assert.False(await context.Sections.AnyAsync(s => s.SectionId == alice.SectionId));
        Assert.False(await context.SectionResources.AnyAsync(sr => sr.SectionResourceId == alice.LinkId));
        Assert.False(await context.Resources.AnyAsync(r => r.UserId == alice.User.Id));
        // and the change log of her resources: the entry, its field row, and its usage row
        Assert.False(await context.ResourceChanges.AnyAsync(c => c.ResourceChangeId == alice.ChangeId));
        Assert.False(await context.ResourceChangeFields.AnyAsync(f => f.ResourceChangeId == alice.ChangeId));
        Assert.False(await context.ResourceChangeUsages.AnyAsync(u => u.ResourceChangeId == alice.ChangeId));
    }

    [Fact]
    public async Task Everyone_elses_data_is_left_exactly_as_it_was()
    {
        using var db = new TestDatabase();
        var (alice, bob) = await SetUpAsync(db);
        string before = await OthersAsync(db, alice.User.Id);

        await new AccountDeletion(db.CreateContext()).DeleteAsync(alice.User.Id);

        // Bob's records and change log, and the sample data that no one owns yet, are unchanged
        Assert.Equal(before, await OthersAsync(db, alice.User.Id));
        using var context = db.CreateContext();
        Assert.True(await context.Users.AnyAsync(u => u.Id == bob.User.Id));
        Assert.True(await context.ResourceChanges.AnyAsync(c => c.ResourceChangeId == bob.ChangeId));
    }

    [Fact]
    public async Task Nothing_is_left_without_an_owner()
    {
        // if Alice's records were only unlinked from her, the first account would take them over
        using var db = new TestDatabase();
        var (alice, _) = await SetUpAsync(db);
        using var count = db.CreateContext();
        int ownerlessBefore = await count.Outlines.CountAsync(o => o.UserId == null)
            + await count.Resources.CountAsync(r => r.UserId == null);

        await new AccountDeletion(db.CreateContext()).DeleteAsync(alice.User.Id);

        using var context = db.CreateContext();
        Assert.Equal(ownerlessBefore, await context.Outlines.CountAsync(o => o.UserId == null)
            + await context.Resources.CountAsync(r => r.UserId == null));   // only the sample data, as before
    }

    [Fact]
    public async Task Identitys_own_rows_for_the_account_go_with_it()
    {
        using var db = new TestDatabase();
        var (alice, _) = await SetUpAsync(db);
        using (var setup = db.CreateContext())
        {
            setup.UserClaims.Add(new() { UserId = alice.User.Id, ClaimType = "test", ClaimValue = "x" });
            await setup.SaveChangesAsync();
        }

        await new AccountDeletion(db.CreateContext()).DeleteAsync(alice.User.Id);

        using var context = db.CreateContext();
        Assert.False(await context.UserClaims.AnyAsync(c => c.UserId == alice.User.Id));
    }

    [Fact]
    public async Task An_account_with_nothing_in_it_can_be_deleted()
    {
        using var db = new TestDatabase();
        var empty = await db.CreateUserAsync("empty@example.com");

        var deleted = await new AccountDeletion(db.CreateContext()).DeleteAsync(empty.Id);

        Assert.Equal(new AccountDeletion.Deleted(0, 0, 0, 0), deleted);
        using var context = db.CreateContext();
        Assert.False(await context.Users.AnyAsync(u => u.Id == empty.Id));
    }

    [Fact]
    public async Task The_counts_on_the_page_match_what_gets_deleted()
    {
        using var db = new TestDatabase();
        var (alice, _) = await SetUpAsync(db);

        var counted = await new AccountDeletion(db.CreateContext()).CountAsync(alice.User.Id);
        var deleted = await new AccountDeletion(db.CreateContext()).DeleteAsync(alice.User.Id);

        Assert.Equal(counted, deleted);
    }

    // ---- the Delete account page, through the whole app ----

    [Fact]
    public async Task The_wrong_password_deletes_nothing()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // claims the sample data
        string before = await db.SnapshotAsync();

        var response = await browser.SubmitAsync("/identity/account/manage/deleteaccount", new() { ["Input.Password"] = "WrongPassw0rd" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("nothing was deleted", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, await db.SnapshotAsync());
        using var context = db.CreateContext();
        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task The_right_password_deletes_the_account_signs_out_and_it_cant_log_in_again()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");   // claims the sample data: 2 outlines, 7 resources

        var page = await browser.GetStringAsync("/identity/account/manage/deleteaccount");
        var response = await browser.SubmitAsync("/identity/account/manage/deleteaccount", new() { ["Input.Password"] = TestDatabase.Password });

        Assert.Contains("2 outlines", page);
        Assert.Contains("7 resources", page);
        Assert.Contains("and their change history", page);       // the change log goes too
        Assert.Contains("id=\"delete-account-link\"", page);   // in the account menu, next to Profile and Password
        Assert.Contains("id=\"change-password\"", page);
        Assert.Contains("Resource Library", page);               // inside the app's own layout and navbar
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        using (var context = db.CreateContext())
        {
            Assert.Equal(0, await context.Users.CountAsync());
            Assert.Equal(0, await context.Outlines.CountAsync());
            Assert.Equal(0, await context.Resources.CountAsync());
        }
        // signed out, and the account is gone
        var afterwards = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, afterwards.StatusCode);
        var login = await browser.LogInAsync("first@example.com");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);   // the form again
        Assert.Contains("Invalid login attempt", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Another_browser_signed_in_to_the_deleted_account_is_signed_out_too()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var laptop = app.CreateBrowser();
        using var phone = app.CreateBrowser();
        await laptop.RegisterAsync("first@example.com");
        await phone.LogInAsync("first@example.com");
        Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync("/")).StatusCode);

        await laptop.SubmitAsync("/identity/account/manage/deleteaccount", new() { ["Input.Password"] = TestDatabase.Password });

        var phoneAfter = await phone.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, phoneAfter.StatusCode);
        Assert.Contains("/Identity/Account/Login", phoneAfter.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Identitys_own_delete_personal_data_page_stays_turned_off()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");

        var response = await browser.GetAsync("/identity/account/manage/deletepersonaldata");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // every row that isn't the given account's, for "nothing else changed"
    private static async Task<string> OthersAsync(TestDatabase db, string userId)
    {
        using var context = db.CreateContext();
        var outlines = await context.Outlines.Where(o => o.UserId != userId || o.UserId == null)
            .OrderBy(o => o.OutlineId).Select(o => new { o.OutlineId, o.Title, o.UserId }).ToListAsync();
        var sections = await context.Sections.Where(s => s.Outline.UserId != userId || s.Outline.UserId == null)
            .OrderBy(s => s.SectionId).Select(s => new { s.SectionId, s.Name, s.Position }).ToListAsync();
        var links = await context.SectionResources.Where(sr => sr.Section.Outline.UserId != userId || sr.Section.Outline.UserId == null)
            .OrderBy(sr => sr.SectionResourceId).Select(sr => new { sr.SectionResourceId, sr.ResourceId, sr.Notes }).ToListAsync();
        var resources = await context.Resources.Where(r => r.UserId != userId || r.UserId == null)
            .OrderBy(r => r.ResourceId).Select(r => new { r.ResourceId, r.Title, r.IsArchived, r.UserId }).ToListAsync();
        var changes = await context.ResourceChanges.Where(c => c.Resource.UserId != userId || c.Resource.UserId == null)
            .OrderBy(c => c.ResourceChangeId)
            .Select(c => new
            {
                c.ResourceChangeId, c.ResourceId, c.Action,
                Fields = c.Fields.OrderBy(f => f.ResourceChangeFieldId).Select(f => new { f.FieldName, f.OldValue, f.NewValue }).ToList(),
                Usages = c.Usages.OrderBy(u => u.ResourceChangeUsageId).Select(u => new { u.OutlineId, u.OutlineTitle, u.SectionId, u.SectionName }).ToList(),
            }).ToListAsync();
        return System.Text.Json.JsonSerializer.Serialize(new { outlines, sections, links, resources, changes });
    }
}
