using Microsoft.EntityFrameworkCore;

namespace ResearchOutlineBuilder.Models
{
    // Gives outlines and resources that have no owner to the database's first account.
    //
    // Records have no owner when they're from before accounts existed: the sample data, or
    // data in a database made before v1.1. The first account (the oldest by DateCreated; if
    // two were made at the same moment, the lower Id) takes them over. This runs on every
    // signed-in request (see Program.cs), not only when someone registers or logs in, so an
    // account made before this feature, or a user who was already signed in, still claims
    // the data. Once nothing is ownerless, it stops checking the database until the app
    // restarts: new records always get an owner, so nothing becomes ownerless again.
    public class OwnerlessDataClaim(ResearchOutlineContext context, OwnerlessDataClaim.Status status)
    {
        // Whether everything has an owner, shared by all requests (registered as a singleton).
        public sealed class Status
        {
            private volatile bool nothingOwnerless;
            public bool NothingOwnerless { get => nothingOwnerless; set => nothingOwnerless = value; }
        }

        // Returns how many outlines and resources were claimed (0 if this isn't the first
        // account or nothing is ownerless).
        public async Task<int> ClaimIfFirstAccountAsync(string userId)
        {
            if (status.NothingOwnerless) return 0;

            bool anyOwnerless = await context.Outlines.AnyAsync(o => o.UserId == null)
                || await context.Resources.AnyAsync(r => r.UserId == null);
            if (!anyOwnerless)
            {
                status.NothingOwnerless = true;
                return 0;
            }

            var firstAccountId = await context.Users
                .OrderBy(u => u.DateCreated).ThenBy(u => u.Id)
                .Select(u => u.Id)
                .FirstOrDefaultAsync();
            if (firstAccountId != userId) return 0;

            // only rows that still have no owner, so running this twice changes nothing
            int claimed = await context.Outlines
                .Where(o => o.UserId == null)
                .ExecuteUpdateAsync(set => set.SetProperty(o => o.UserId, userId));
            claimed += await context.Resources
                .Where(r => r.UserId == null)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.UserId, userId));

            status.NothingOwnerless = true;
            return claimed;
        }
    }
}
