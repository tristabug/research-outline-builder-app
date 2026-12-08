using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers;

// The one error page. Program.cs sends every error response without a page of its own here
// (UseStatusCodePagesWithReExecute), and crashes as /error/500 (UseExceptionHandler). The
// browser keeps the address it asked for, and the response keeps its real status code.
// What each code says is in Models/ErrorPages.cs.
//
// Open to everyone, signed in or not, and any HTTP method: a failed form post comes here as
// a POST. Never cached, so a fixed page doesn't keep showing an old error.
[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController : Controller
{
    [Route("error/{statusCode:int}")]
    public IActionResult Index(int statusCode)
    {
        // only error codes: /error/200 typed in by hand is just an unknown page
        if (statusCode is < 400 or > 599) statusCode = StatusCodes.Status404NotFound;

        var page = ErrorPages.For(statusCode);
        Response.StatusCode = statusCode;
        return View("Error", new ErrorViewModel
        {
            StatusCode = statusCode,
            Page = page,
            RequestId = page.ShowReference ? Activity.Current?.Id ?? HttpContext.TraceIdentifier : null,
        });
    }
}
