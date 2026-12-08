using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace ResearchOutlineBuilder.Models
{
    // What the error page says for each status code.
    //
    // Every error response that doesn't have a page of its own (a controller's NotFound(), an
    // unknown address, an expired form, a crash) is drawn by one error page (ErrorController and
    // Views/Shared/Error.cshtml; see Program.cs). Controllers just return NotFound() and the
    // like; they never build error views. To change what an error says, or to add a code, edit
    // this list: one line per code. Codes that aren't listed get the general page.
    public static class ErrorPages
    {
        // ShowReference: show the request's ID, which is logged with the error, so it can be found
        // in the logs (the page never shows any details). RetryAfterSeconds: sent as a Retry-After
        // header, telling browsers and other tools when to try again.
        public record Page(string Title, string Message, bool ShowReference = false, int? RetryAfterSeconds = null);

        public static readonly IReadOnlyDictionary<int, Page> ByStatusCode = new Dictionary<int, Page>
        {
            // usually a form that was open so long its anti-forgery token expired
            [400] = new("That didn't go through",
                "The page may have been open too long. Go back, reload the page, and try again."),

            // a wrong address, a record that was deleted, or someone else's record. These must
            // look the same, so the page never shows whether a record exists (see OwnedBy).
            [404] = new("We couldn't find that page",
                "It may have been deleted, or the link may be wrong."),

            [500] = new("Something went wrong on our end",
                "Try again in a moment. If it keeps happening, the reference below helps find the cause.",
                ShowReference: true),

            // the database didn't answer, even after the app's retries (Program.cs): usually the
            // serverless database taking unusually long to resume, or a problem in Azure
            [503] = new("The database isn't available right now",
                "It may be starting up after a quiet spell, which can take a minute or two. Wait a minute, then reload the page.",
                ShowReference: true, RetryAfterSeconds: 60),
        };

        public static readonly Page General = new("Something went wrong",
            "Go back and try again.");

        public static Page For(int statusCode) => ByStatusCode.GetValueOrDefault(statusCode, General);

        // The status code for a crash: 503 when the database couldn't be reached even after the
        // retries (the retry strategy gives up with RetryLimitExceededException), otherwise 500.
        public static int StatusCodeFor(Exception exception)
        {
            for (Exception? e = exception; e is not null; e = e.InnerException)
            {
                if (e is RetryLimitExceededException) return StatusCodes.Status503ServiceUnavailable;
            }
            return StatusCodes.Status500InternalServerError;
        }

        // True while the error page for a crash is being drawn. The sign-in check and the
        // ownerless-data claim (Program.cs) skip their database reads then, since the crash may
        // be the database not answering.
        public static bool IsDrawingCrashPage(HttpContext context) =>
            context.Features.Get<IExceptionHandlerFeature>() is not null;
    }
}
