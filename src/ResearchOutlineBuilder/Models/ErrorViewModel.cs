namespace ResearchOutlineBuilder.Models;

// The error page's model (ErrorController): the status code and what ErrorPages says for it.
public class ErrorViewModel
{
    public int StatusCode { get; init; }

    public required ErrorPages.Page Page { get; init; }

    // set only when the page shows a reference (500)
    public string? RequestId { get; init; }
}
