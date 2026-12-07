using Microsoft.AspNetCore.Identity;

namespace ResearchOutlineBuilder.Models
{
    // The rules for accounts, in one place so the app (Program.cs) and the tests use the same ones.
    public static class AccountRules
    {
        public static void Apply(IdentityOptions options)
        {
            // there's no email sender, so accounts can't be confirmed by email
            options.SignIn.RequireConfirmedAccount = false;
            options.User.RequireUniqueEmail = true;

            // at least 8 characters, with an uppercase letter, a lowercase letter, and a number
            options.Password.RequiredLength = 8;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireDigit = true;
            options.Password.RequireNonAlphanumeric = false;
        }
    }
}
