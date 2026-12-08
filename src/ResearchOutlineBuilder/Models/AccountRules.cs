using Microsoft.AspNetCore.Identity;

namespace ResearchOutlineBuilder.Models
{
    // The rules for accounts, in one place so the app (Program.cs) and the tests use the same ones.
    public static class AccountRules
    {
        public const int MaxWrongPasswords = 5;
        public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(5);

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

            // 5 wrong passwords in a row lock the account for 5 minutes (the Log in page), so a
            // password can't be guessed by trying again and again. A right password resets the count.
            options.Lockout.MaxFailedAccessAttempts = MaxWrongPasswords;
            options.Lockout.DefaultLockoutTimeSpan = LockoutTime;
            options.Lockout.AllowedForNewUsers = true;
        }
    }
}
