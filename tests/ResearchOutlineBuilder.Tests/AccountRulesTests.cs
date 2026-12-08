using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The password and email rules (Models/AccountRules.cs), which Register uses.
public class AccountRulesTests
{
    [Fact]
    public async Task A_password_that_meets_the_rules_creates_an_account()
    {
        using var db = new TestDatabase();

        var result = await db.TryCreateUserAsync("someone@example.com", "Passw0rd123");

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("Pass0rd")]         // 7 characters
    [InlineData("passw0rd123")]     // no uppercase letter
    [InlineData("PASSW0RD123")]     // no lowercase letter
    [InlineData("Password")]        // no number
    public async Task A_password_that_breaks_a_rule_is_rejected(string password)
    {
        using var db = new TestDatabase();

        var result = await db.TryCreateUserAsync("someone@example.com", password);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task A_password_without_a_symbol_is_allowed()
    {
        using var db = new TestDatabase();

        var result = await db.TryCreateUserAsync("someone@example.com", "NoSymbols123");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task An_email_can_only_have_one_account_whatever_its_case()
    {
        using var db = new TestDatabase();
        await db.CreateUserAsync("someone@example.com");

        var result = await db.TryCreateUserAsync("SomeOne@Example.com");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "DuplicateEmail");
    }
}
