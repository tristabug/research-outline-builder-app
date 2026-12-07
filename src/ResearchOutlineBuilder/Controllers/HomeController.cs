using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers;

// The Privacy and error pages are open to everyone, signed in or not
// (every other page needs sign-in; see Program.cs).
[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
