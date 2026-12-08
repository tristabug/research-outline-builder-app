using Microsoft.AspNetCore.Identity;

namespace ResearchOutlineBuilder.Models
{
    // A person with an account. Identity stores accounts in the AspNetUsers table.
    // The app's own fields go here (for example the date the account was created).
    public class ApplicationUser : IdentityUser
    {
        // when the account was registered; the oldest account on a database is its first
        // account, which takes ownership of outlines and resources with no owner
        // (see OwnerlessDataClaim)
        public DateTime DateCreated { get; set; } = DateTime.Now;
    }
}
