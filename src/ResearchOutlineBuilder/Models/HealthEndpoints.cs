using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ResearchOutlineBuilder.Models
{
    // Two addresses that say whether the app is working, for the release pipeline's smoke test
    // and for uptime monitors (see Program.cs and docs/RELEASE_PIPELINE_PLAN.md):
    //
    // - /health: the app is running. It doesn't touch the database, so checking it as often as
    //   you like never wakes a paused serverless database (which is billed while it runs).
    // - /health/ready: the app can reach its database. Because it wakes the database, it only
    //   answers a request that sends the key set in HealthChecks:ReadyKey, in the X-Health-Key
    //   header. Without the right key, or when no key is set, it's Not Found, like any unknown
    //   address, so nobody else can keep the database awake with it.
    //
    // Both are open without signing in, and answer "Healthy" (200) or "Unhealthy" (503).
    public static class HealthEndpoints
    {
        public const string Path = "/health";
        public const string ReadyPath = "/health/ready";
        public const string ReadyTag = "ready";
        public const string KeyHeader = "X-Health-Key";
        public const string KeySetting = "HealthChecks:ReadyKey";

        // Compares in constant time, so the key can't be guessed from how long a wrong one takes.
        public static bool HasReadyKey(HttpContext context, string? key) =>
            !string.IsNullOrEmpty(key)
            && context.Request.Headers.TryGetValue(KeyHeader, out var sent)
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(sent.ToString()), Encoding.UTF8.GetBytes(key));
    }

    // The database answers a trivial query. The query goes through the app's retry strategy, so a
    // serverless database that's resuming gets the same wait (about 2 minutes) as any page.
    public sealed class DatabaseHealthCheck(ResearchOutlineContext context) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext healthCheckContext,
            CancellationToken cancellationToken = default)
        {
            await context.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }
}
