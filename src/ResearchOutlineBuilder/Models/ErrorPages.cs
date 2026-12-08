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
        // ShowReference: show the request's ID, to find the error in the logs (never any details)
        public record Page(string Title, string Message, bool ShowReference = false);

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
        };

        public static readonly Page General = new("Something went wrong",
            "Go back and try again.");

        public static Page For(int statusCode) => ByStatusCode.GetValueOrDefault(statusCode, General);
    }
}
