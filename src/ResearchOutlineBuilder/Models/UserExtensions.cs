using System.Security.Claims;

namespace ResearchOutlineBuilder.Models
{
    public static class UserExtensions
    {
        // The signed-in account's ID (AspNetUsers.Id), or null when no one is signed in.
        // Identity puts it in the sign-in cookie as the NameIdentifier claim.
        public static string? GetUserId(this ClaimsPrincipal user) =>
            user.FindFirstValue(ClaimTypes.NameIdentifier);
    }
}
