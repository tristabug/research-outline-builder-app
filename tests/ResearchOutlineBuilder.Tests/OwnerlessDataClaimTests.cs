using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The first account on a database takes over outlines and resources that have no owner
// (the sample data, or data from before accounts). See Models/DataLayer/OwnerlessDataClaim.cs.
public class OwnerlessDataClaimTests
{
    private static readonly DateTime Earlier = new(2026, 12, 1, 9, 0, 0);
    private static readonly DateTime Later = new(2026, 12, 2, 9, 0, 0);

    private static Task<int> ClaimAsync(TestDatabase db, ApplicationUser user,
        OwnerlessDataClaim.Status? status = null)
    {
        var context = db.CreateContext();
        return new OwnerlessDataClaim(context, status ?? new()).ClaimIfFirstAccountAsync(user.Id);
    }

    [Fact]
    public async Task The_first_account_claims_all_the_sample_data()
    {
        using var db = new TestDatabase();
        var first = await db.CreateUserAsync("first@example.com");

        int claimed = await ClaimAsync(db, first);

        Assert.Equal(2 + 7, claimed);   // 2 outlines, 7 resources
        using var context = db.CreateContext();
        Assert.All(await context.Outlines.ToListAsync(), o => Assert.Equal(first.Id, o.UserId));
        Assert.All(await context.Resources.ToListAsync(), r => Assert.Equal(first.Id, r.UserId));
    }

    [Fact]
    public async Task An_account_made_before_the_claim_existed_still_claims_the_data()
    {
        // the account was registered earlier (for example before v1.1's owners were added),
        // and the claim only runs the next time it's seen signed in
        using var db = new TestDatabase();
        var existing = await db.CreateUserAsync("existing@example.com", Earlier);

        int claimed = await ClaimAsync(db, existing);

        Assert.Equal(9, claimed);
    }

    [Fact]
    public async Task A_later_account_claims_nothing_even_if_it_signs_in_first()
    {
        using var db = new TestDatabase();
        var first = await db.CreateUserAsync("first@example.com", Earlier);
        var second = await db.CreateUserAsync("second@example.com", Later);

        int claimedBySecond = await ClaimAsync(db, second);

        Assert.Equal(0, claimedBySecond);
        using (var context = db.CreateContext())
        {
            Assert.Equal(2, await context.Outlines.CountAsync(o => o.UserId == null));
            Assert.Equal(7, await context.Resources.CountAsync(r => r.UserId == null));
        }

        // the first account still gets it when it signs in
        Assert.Equal(9, await ClaimAsync(db, first));
    }

    [Fact]
    public async Task Records_that_already_have_an_owner_are_left_alone()
    {
        using var db = new TestDatabase();
        var first = await db.CreateUserAsync("first@example.com", Earlier);
        var (alice, bob) = await db.CreateTwoUsersAsync();   // registered after first, each owning records

        int claimed = await ClaimAsync(db, first);

        Assert.Equal(9, claimed);   // only the sample data
        using var context = db.CreateContext();
        Assert.Equal(alice.User.Id, (await context.Outlines.FindAsync(alice.OutlineId))!.UserId);
        Assert.Equal(bob.User.Id, (await context.Resources.FindAsync(bob.ResourceId))!.UserId);
    }

    [Fact]
    public async Task When_two_accounts_have_the_same_time_the_lower_Id_is_first()
    {
        using var db = new TestDatabase();
        var one = await db.CreateUserAsync("one@example.com", Earlier);
        var two = await db.CreateUserAsync("two@example.com", Earlier);
        var (lower, higher) = string.CompareOrdinal(one.Id, two.Id) < 0 ? (one, two) : (two, one);

        Assert.Equal(0, await ClaimAsync(db, higher));
        Assert.Equal(9, await ClaimAsync(db, lower));
    }

    [Fact]
    public async Task Claiming_again_changes_nothing()
    {
        using var db = new TestDatabase();
        var first = await db.CreateUserAsync("first@example.com");
        await ClaimAsync(db, first);

        // a new status, so it really checks the database again
        int claimedAgain = await ClaimAsync(db, first);

        Assert.Equal(0, claimedAgain);
    }

    [Fact]
    public async Task Once_nothing_is_ownerless_it_stops_checking()
    {
        using var db = new TestDatabase();
        var first = await db.CreateUserAsync("first@example.com");
        var status = new OwnerlessDataClaim.Status();

        await ClaimAsync(db, first, status);

        Assert.True(status.NothingOwnerless);
    }

    [Fact]
    public async Task A_later_account_does_not_mark_the_data_as_claimed()
    {
        using var db = new TestDatabase();
        await db.CreateUserAsync("first@example.com", Earlier);
        var second = await db.CreateUserAsync("second@example.com", Later);
        var status = new OwnerlessDataClaim.Status();

        await ClaimAsync(db, second, status);

        Assert.False(status.NothingOwnerless);   // the first account must still be able to claim
    }
}
