using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Areas.Identity.Pages.Account
{
    // Log in. Replaces the code behind Identity's built-in Log in page, which signs in with
    // lockout turned off: here, too many wrong passwords in a row lock the account for a few
    // minutes (the numbers are in AccountRules), so a password can't be guessed by trying again
    // and again. A locked account gets a message on this page, not Identity's separate Lockout
    // page (turned off in Program.cs). Otherwise it works like Identity's page.
    [AllowAnonymous]
    public class LoginModel(SignInManager<ApplicationUser> signIn, ILogger<LoginModel> logger) : PageModel
    {
        public const string WrongPasswordMessage = "Invalid login attempt.";
        public const string LockedOutMessage = "Too many wrong passwords. Try again in a few minutes.";

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public string? ReturnUrl { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; } = string.Empty;

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(string? returnUrl = null)
        {
            // clear any leftover external sign-in, as Identity's page does
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            ReturnUrl = returnUrl ?? Url.Content("~/");
        }

        public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
        {
            // a ReturnUrl to another site was already dropped (Program.cs); LocalRedirect checks again
            ReturnUrl = returnUrl ?? Url.Content("~/");
            if (!ModelState.IsValid) return Page();

            // accounts use their email as their user name (Identity's Register page)
            var result = await signIn.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                logger.LogInformation("User logged in.");
                return LocalRedirect(ReturnUrl);
            }
            if (result.IsLockedOut)
            {
                // even the right password is refused until the lockout ends
                logger.LogWarning("Log in refused: the account is locked out after too many wrong passwords.");
                ModelState.AddModelError(string.Empty, LockedOutMessage);
                return Page();
            }

            ModelState.AddModelError(string.Empty, WrongPasswordMessage);
            return Page();
        }
    }
}
