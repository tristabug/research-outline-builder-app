using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ResearchOutlineBuilder.Controllers;

// The Privacy page is open to everyone, signed in or not
// (every other page needs sign-in; see Program.cs). Error pages are in ErrorController.
[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Privacy()
    {
        return View();
    }
}
