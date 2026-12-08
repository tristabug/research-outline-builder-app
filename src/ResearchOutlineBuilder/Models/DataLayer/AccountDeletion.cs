using Microsoft.EntityFrameworkCore;

namespace ResearchOutlineBuilder.Models
{
    // Deletes an account and everything it owns, used by the Delete account page.
    //
    // Everything goes, in this order, because the database enforces it: the change log of the
    // account's resources (its field and usage rows, then its entries: the log blocks deleting
    // its resource, and an entry blocks deleting its rows), links from sections to resources (a
    // link blocks deleting its resource), sections, outlines, resources, then the account (an account can't be deleted while it owns records; see ConfigureOutlines and
    // ConfigureResources). Identity's own rows for the account (claims, logins, tokens, roles)
    // are deleted with it by the database.
    //
    // Records are deleted, never left without an owner, because the first account takes over
    // ownerless records (OwnerlessDataClaim). This is also the one time resources are deleted
    // rather than archived, and the one time change log rows are deleted: once the account is
    // gone, no one can see or restore them.
    public class AccountDeletion(ResearchOutlineContext context)
    {
        public record Deleted(int Outlines, int Sections, int Links, int Resources);

        // How much the account owns, for the page's warning.
        public async Task<Deleted> CountAsync(string userId) => new(
            await context.Outlines.OwnedBy(userId).CountAsync(),
            await context.Sections.OwnedBy(userId).CountAsync(),
            await context.SectionResources.Where(sr => sr.Section.Outline.UserId == userId || sr.Resource.UserId == userId).CountAsync(),
            await context.Resources.OwnedBy(userId).CountAsync());

        // Deletes it all in one transaction: either everything goes, or nothing does.
        // The retry strategy (Program.cs) can't replay a transaction it didn't start, so the
        // transaction runs inside the strategy, which replays all of it after a transient failure.
        public async Task<Deleted> DeleteAsync(string userId)
        {
            var strategy = context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();

                // the change log of this account's resources: field and usage rows, then entries
                await context.ResourceChangeFields.Where(f => f.ResourceChange.Resource.UserId == userId).ExecuteDeleteAsync();
                await context.ResourceChangeUsages.Where(u => u.ResourceChange.Resource.UserId == userId).ExecuteDeleteAsync();
                await context.ResourceChanges.Where(c => c.Resource.UserId == userId).ExecuteDeleteAsync();

                // links in this account's sections, or to this account's resources
                int links = await context.SectionResources
                    .Where(sr => sr.Section.Outline.UserId == userId || sr.Resource.UserId == userId)
                    .ExecuteDeleteAsync();
                int sections = await context.Sections.Where(s => s.Outline.UserId == userId).ExecuteDeleteAsync();
                int outlines = await context.Outlines.Where(o => o.UserId == userId).ExecuteDeleteAsync();
                int resources = await context.Resources.Where(r => r.UserId == userId).ExecuteDeleteAsync();
                int accounts = await context.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
                if (accounts != 1)
                    throw new InvalidOperationException($"Expected to delete one account, but deleted {accounts}.");

                await transaction.CommitAsync();
                return new Deleted(outlines, sections, links, resources);
            });
        }
    }
}
