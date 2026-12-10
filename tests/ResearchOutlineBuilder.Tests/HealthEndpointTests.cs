using System.Net;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// /health and /health/ready (Models/HealthEndpoints.cs), through the whole app as it's hosted
// (Production), signed out, as the release pipeline and uptime monitors call them.
public class HealthEndpointTests
{
    private const string Key = "test-ready-key";

    private static TestApp HostedApp(TestDatabase db, DatabaseSwitch? database = null, string? key = Key) =>
        new(db, "Production",
            configureServices: services => database?.AddTo(services),
            settings: key is null ? null : new Dictionary<string, string> { [HealthEndpoints.KeySetting] = key });

    private static HttpRequestMessage Ready(string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, HealthEndpoints.ReadyPath);
        if (key is not null) request.Headers.Add(HealthEndpoints.KeyHeader, key);
        return request;
    }

    [Fact]
    public async Task Health_answers_signed_out_without_touching_the_database()
    {
        using var db = new TestDatabase();
        var database = new DatabaseSwitch { Down = true };
        using var app = HostedApp(db, database);
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(HealthEndpoints.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_with_the_key_checks_the_database()
    {
        using var db = new TestDatabase();
        using var app = HostedApp(db);
        using var browser = app.CreateBrowser();

        var response = await browser.SendAsync(Ready(Key));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_says_Unhealthy_when_the_database_does_not_answer()
    {
        using var db = new TestDatabase();
        var database = new DatabaseSwitch { Down = true };
        using var app = HostedApp(db, database);
        using var browser = app.CreateBrowser();

        var response = await browser.SendAsync(Ready(Key));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    public static TheoryData<string?, string?> NotFoundCases => new()
    {
        { Key, null },              // no key sent
        { Key, "wrong-key" },       // the wrong key
        { Key, Key + "-longer" },   // a key that only starts with the right one
        { null, Key },              // no key set on the app: /health/ready is off
        { null, "" },
    };

    [Theory]
    [MemberData(nameof(NotFoundCases))]
    public async Task Ready_without_the_right_key_is_Not_Found_and_leaves_the_database_alone(string? appKey, string? sentKey)
    {
        using var db = new TestDatabase();
        var database = new DatabaseSwitch { Down = true };   // any query would throw
        using var app = HostedApp(db, database, appKey);
        using var browser = app.CreateBrowser();

        var response = await browser.SendAsync(Ready(sentKey));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<html", await response.Content.ReadAsStringAsync());   // the app's own Not Found page
    }
}
