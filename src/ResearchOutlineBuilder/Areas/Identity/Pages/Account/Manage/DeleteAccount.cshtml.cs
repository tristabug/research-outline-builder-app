using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Areas.Identity.Pages.Account.Manage
{
    // Delete account, in the account menu: deletes the signed-in account and everything it
    // owns after the account's password is entered (see AccountDeletion). Identity's own
    // Delete personal data page stays turned off (Program.cs); this replaces it.
    public class DeleteAccountModel(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        AccountDeletion deletion,
        ILogger<DeleteAccountModel> logger) : PageModel
    {
        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required(ErrorMessage = "Enter your password to confirm.")]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;
        }

        // what will be deleted, for the warning
        public AccountDeletion.Deleted Owned { get; private set; } = new(0, 0, 0, 0);

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await users.GetUserAsync(User);
            if (user == null) return NotFound();

            Owned = await deletion.CountAsync(user.Id);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await users.GetUserAsync(User);
            if (user == null) return NotFound();

            Owned = await deletion.CountAsync(user.Id);
            if (!ModelState.IsValid) return Page();
            if (!await users.CheckPasswordAsync(user, Input.Password))
            {
                ModelState.AddModelError("Input.Password", "That password isn't right, so nothing was deleted.");
                return Page();
            }

            var deleted = await deletion.DeleteAsync(user.Id);
            await signIn.SignOutAsync();
            logger.LogInformation("Deleted account {UserId}: {Outlines} outlines, {Resources} resources.",
                user.Id, deleted.Outlines, deleted.Resources);

            TempData["message"] = $"Your account was deleted, along with {Count(deleted.Outlines, "outline")} " +
                $"and {Count(deleted.Resources, "resource")}.";
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        public static string Count(int n, string thing) => $"{n} {thing}{(n == 1 ? "" : "s")}";
    }
}
