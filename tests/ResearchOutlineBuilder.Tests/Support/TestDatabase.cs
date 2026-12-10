using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Tests.Support;

// A fresh database for one test: SQLite, in memory, so tests are fast and need no SQL Server.
// It's built from the app's model (EnsureCreated), not its migrations, and holds the same
// sample data as a new local database. It lasts until the test disposes it.
//
// SQLite differs from SQL Server in one way that matters here: text search (Contains) matches
// case exactly, while SQL Server ignores case. Search tests use matching case.
public sealed class TestDatabase : IDisposable
{
    // meets the app's password rules (AccountRules)
    public const string Password = "Passw0rd123";

    private readonly SqliteConnection connection;
    private readonly ServiceProvider services;

    public TestDatabase()
    {
        // an in-memory SQLite database lives as long as its connection stays open
        connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        // Identity with the app's own account rules, storing accounts in this database
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddDbContext<ResearchOutlineContext>(options => options.UseSqlite(connection));
        collection.AddIdentityCore<ApplicationUser>(AccountRules.Apply)
            .AddEntityFrameworkStores<ResearchOutlineContext>();
        services = collection.BuildServiceProvider();

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    // The open connection, so the whole app can run on this database (TestApp).
    public SqliteConnection Connection => connection;

    // A new context on this database. Use a separate one to check what was saved,
    // so the check reads from the database rather than from a context's memory.
    public ResearchOutlineContext CreateContext() =>
        new(new DbContextOptionsBuilder<ResearchOutlineContext>().UseSqlite(connection).Options);

    // Creates an account through Identity, the same way Register does.
    public async Task<IdentityResult> TryCreateUserAsync(string email, string password = Password)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.CreateAsync(new ApplicationUser { UserName = email, Email = email }, password);
    }

    public async Task<ApplicationUser> CreateUserAsync(string email, string password = Password)
    {
        var result = await TryCreateUserAsync(email, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));

        using var context = CreateContext();
        return await context.Users.SingleAsync(u => u.Email == email);
    }

    // An account with a set registration time, for tests about which account is first.
    public async Task<ApplicationUser> CreateUserAsync(string email, DateTime dateCreated)
    {
        var user = await CreateUserAsync(email);
        using var context = CreateContext();
        await context.Users.Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.DateCreated, dateCreated));
        user.DateCreated = dateCreated;
        return user;
    }

    // Two accounts, each owning one outline (with one section), one resource, a link between
    // them (the resource added to the section), and a change log entry for the resource (an
    // edit, with a field row and a usage row for the section),
    // for tests that check users can't see or change each other's data.
    public async Task<(UserData Alice, UserData Bob)> CreateTwoUsersAsync() =>
        (await CreateUserWithDataAsync("alice@example.com", "Alice"),
         await CreateUserWithDataAsync("bob@example.com", "Bob"));

    private async Task<UserData> CreateUserWithDataAsync(string email, string name)
    {
        var user = await CreateUserAsync(email);

        using var context = CreateContext();
        var outline = new Outline { Title = $"{name}'s outline", UserId = user.Id };
        outline.Sections.Add(new Section { Name = $"{name}'s section", Position = 1 });
        var resource = new Placeholder { Title = $"{name}'s resource", Description = $"A resource for {name}", UserId = user.Id };
        context.Outlines.Add(outline);
        context.Resources.Add(resource);
        await context.SaveChangesAsync();

        var link = new SectionResource
        {
            SectionId = outline.Sections.Single().SectionId,
            ResourceId = resource.ResourceId,
            Notes = $"How {name} will use it",
        };
        context.SectionResources.Add(link);

        // a change log entry for the resource: an edit, with a field row and a usage row
        // (the resource is in the user's section)
        var change = new ResourceChange
        {
            ResourceId = resource.ResourceId,
            Action = ResourceChangeAction.Edited,
            Fields = { new ResourceChangeField { FieldName = "Title", OldValue = $"{name}'s old title", NewValue = resource.Title } },
            Usages = { new ResourceChangeUsage
            {
                OutlineId = outline.OutlineId, OutlineTitle = outline.Title,
                SectionId = outline.Sections.Single().SectionId, SectionName = outline.Sections.Single().Name,
            } },
        };
        context.ResourceChanges.Add(change);
        await context.SaveChangesAsync();

        return new UserData(user, outline.OutlineId, link.SectionId, resource.ResourceId, link.SectionResourceId,
            change.ResourceChangeId);
    }

    // Every row of the app's data (outlines, sections, links, resources, and the change log), for checking that
    // something changed nothing: take one before and one after, and compare.
    public async Task<string> SnapshotAsync()
    {
        using var context = CreateContext();
        var data = new
        {
            Outlines = await context.Outlines.AsNoTracking().OrderBy(o => o.OutlineId)
                .Select(o => new { o.OutlineId, o.Title, o.Description, o.DateModified, o.UserId }).ToListAsync(),
            Sections = await context.Sections.AsNoTracking().OrderBy(s => s.SectionId)
                .Select(s => new { s.SectionId, s.OutlineId, s.Name, s.Notes, s.Position }).ToListAsync(),
            Links = await context.SectionResources.AsNoTracking().OrderBy(sr => sr.SectionResourceId)
                .Select(sr => new { sr.SectionResourceId, sr.SectionId, sr.ResourceId, sr.Notes }).ToListAsync(),
            Resources = await context.Resources.AsNoTracking().OrderBy(r => r.ResourceId)
                .Select(r => new { r.ResourceId, r.Title, r.Description, r.IsArchived, r.DateArchived, r.UserId }).ToListAsync(),
            Changes = await context.ResourceChanges.AsNoTracking().OrderBy(c => c.ResourceChangeId)
                .Select(c => new { c.ResourceChangeId, c.ResourceId, c.DateChanged, c.Action }).ToListAsync(),
            ChangeFields = await context.ResourceChangeFields.AsNoTracking().OrderBy(f => f.ResourceChangeFieldId)
                .Select(f => new { f.ResourceChangeFieldId, f.ResourceChangeId, f.FieldName, f.OldValue, f.NewValue }).ToListAsync(),
            ChangeUsages = await context.ResourceChangeUsages.AsNoTracking().OrderBy(u => u.ResourceChangeUsageId)
                .Select(u => new { u.ResourceChangeUsageId, u.ResourceChangeId, u.OutlineId, u.OutlineTitle, u.SectionId, u.SectionName }).ToListAsync(),
        };
        return JsonSerializer.Serialize(data);
    }

    public void Dispose()
    {
        services.Dispose();
        connection.Dispose();
    }
}

// An account and the IDs of the records made for it.
public record UserData(ApplicationUser User, int OutlineId, int SectionId, int ResourceId, int LinkId, int ChangeId);
