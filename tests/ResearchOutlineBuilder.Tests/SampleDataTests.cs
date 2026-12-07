using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The test database starts with the same sample data as a new local database.
public class SampleDataTests
{
    [Fact]
    public async Task New_database_has_the_sample_data_and_no_accounts()
    {
        using var db = new TestDatabase();
        using var context = db.CreateContext();

        Assert.Equal(2, await context.Outlines.CountAsync());
        Assert.Equal(6, await context.Sections.CountAsync());
        Assert.Equal(7, await context.Resources.CountAsync());
        Assert.Equal(0, await context.Users.CountAsync());
    }
}
