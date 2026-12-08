using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Controllers;

// The one error page. Program.cs sends every error response without a page of its own here
// (UseStatusCodePagesWithReExecute), and crashes as /error/500 (UseExceptionHandler). The
// browser keeps the address it asked for, and the response keeps its real status code.
// What each code says is in Models/ErrorPages.cs.
//
// A crash is logged here, once, with the same reference the page shows, so the reference can
// be found in the logs (Program.cs stops the crash handler from logging it a second time).
//
// Open to everyone, signed in or not, and any HTTP method: a failed form post comes here as
// a POST. Never cached, so a fixed page doesn't keep showing an old error.
[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController(ILogger<ErrorController> logger) : Controller
{
    [Route("error/{statusCode:int}")]
    public IActionResult Index(int statusCode)
    {
        // only error codes: /error/200 typed in by hand is just an unknown page
        if (statusCode is < 400 or > 599) statusCode = StatusCodes.Status404NotFound;

        string reference = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        // a crash (UseExceptionHandler): its code depends on what went wrong, and it's logged
        var crash = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        if (crash is not null)
        {
            statusCode = ErrorPages.StatusCodeFor(crash.Error);
            logger.LogError(crash.Error, "Error {StatusCode} on {Method} {Path}. Reference: {Reference}",
                statusCode, Request.Method, crash.Path, reference);
        }

        var page = ErrorPages.For(statusCode);
        Response.StatusCode = statusCode;
        if (page.RetryAfterSeconds is int seconds) Response.Headers.RetryAfter = seconds.ToString();
        return View("Error", new ErrorViewModel
        {
            StatusCode = statusCode,
            Page = page,
            RequestId = page.ShowReference ? reference : null,
        });
    }
}
