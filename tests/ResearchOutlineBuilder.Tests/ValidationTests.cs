using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResearchOutlineBuilder.Controllers;
using ResearchOutlineBuilder.Models;
using ResearchOutlineBuilder.Tests.Support;

namespace ResearchOutlineBuilder.Tests;

// The validation rules (README Pages & Data → Validation): required fields, max lengths, Year
// between 1800 and the current year, valid URLs, and a DOI that starts with "10.". The rules
// themselves are checked on the models; the resource forms are also posted for real, since
// they bind and validate through the controller (TryUpdateModelAsync).
public class ValidationTests
{
    // the error messages for a model, by field
    private static Dictionary<string, string> Errors(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.SelectMany(r => r.MemberNames.Select(m => (m, r.ErrorMessage!)))
            .ToDictionary(e => e.m, e => e.Item2);
    }

    private static JournalArticle ValidJournalArticle() =>
        new() { Title = "Study", Description = "A study", Authors = "Smith, J." };

    // ---- the rules, on the models ----

    [Fact]
    public void Valid_records_of_every_kind_have_no_errors()
    {
        Assert.Empty(Errors(new Outline { Title = "Paper" }));
        Assert.Empty(Errors(new Section { Name = "Introduction" }));
        Assert.Empty(Errors(ValidJournalArticle()));
        Assert.Empty(Errors(new NewsArticle { Title = "Story", Description = "A story", Publication = "The Paper" }));
        Assert.Empty(Errors(new Media { Title = "Chart", Description = "A chart" }));
        Assert.Empty(Errors(new Placeholder { Title = "Need a chart", Description = "Details" }));
    }

    [Fact]
    public void Required_fields_are_required()
    {
        Assert.Equal("Please enter a title.", Errors(new Outline { Title = "" })["Title"]);
        Assert.Equal("Please enter a section name.", Errors(new Section { Name = "" })["Name"]);

        var placeholder = Errors(new Placeholder { Title = "", Description = "" });
        Assert.Equal("Please enter a title.", placeholder["Title"]);
        Assert.Equal("Please enter a description.", placeholder["Description"]);

        Assert.Equal("Please enter the author(s).",
            Errors(new JournalArticle { Title = "T", Description = "D", Authors = "" })["Authors"]);
        Assert.Equal("Please enter the publication.",
            Errors(new NewsArticle { Title = "T", Description = "D", Publication = "" })["Publication"]);
    }

    [Fact]
    public void Optional_fields_can_be_left_blank()
    {
        // a news article's author(s), and everything but the journal article's authors
        Assert.Empty(Errors(new NewsArticle { Title = "T", Description = "D", Publication = "P", Authors = null, DatePublished = null, Url = null }));
        Assert.Empty(Errors(new JournalArticle { Title = "T", Description = "D", Authors = "A", Year = null, JournalName = null, Doi = null, Url = null }));
        Assert.Empty(Errors(new Outline { Title = "T", Description = null }));
        Assert.Empty(Errors(new Section { Name = "N", Notes = null }));
    }

    [Theory]
    [InlineData("Outline title", 200)]
    [InlineData("Section name", 100)]
    [InlineData("Description", 2000)]
    public void Text_can_be_as_long_as_its_limit_but_no_longer(string field, int limit)
    {
        object Make(int length) => field switch
        {
            "Outline title" => new Outline { Title = new string('a', length) },
            "Section name" => new Section { Name = new string('a', length) },
            _ => new Placeholder { Title = "T", Description = new string('a', length) },
        };
        string message = field switch
        {
            "Outline title" => "Title can't be longer than 200 characters.",
            "Section name" => "Section name can't be longer than 100 characters.",
            _ => "Description can't be longer than 2,000 characters.",
        };

        Assert.Empty(Errors(Make(limit)));
        Assert.Equal(message, Assert.Single(Errors(Make(limit + 1))).Value);
    }

    public static TheoryData<int?, bool> Years => new()
    {
        { null, true }, { 1800, true }, { 1950, true }, { DateTime.Now.Year, true },
        { 1799, false }, { DateTime.Now.Year + 1, false }, { 0, false }, { -2020, false },
    };

    [Theory]
    [MemberData(nameof(Years))]
    public void Year_is_between_1800_and_the_current_year(int? year, bool valid)
    {
        var journal = ValidJournalArticle();
        journal.Year = year;
        var media = new Media { Title = "T", Description = "D", Year = year };

        string expected = $"Year must be between 1800 and {DateTime.Now.Year}.";
        foreach (var errors in new[] { Errors(journal), Errors(media) })
        {
            if (valid) Assert.Empty(errors);
            else Assert.Equal(expected, errors["Year"]);
        }
    }

    // the Year field is checked in the browser too: the form gets the same range a [Range]
    // would give jQuery's unobtrusive validation, with the server's message
    [Theory]
    [InlineData("/resource/create?type=JournalArticle")]
    [InlineData("/resource/create?type=Media")]
    public async Task The_Year_field_is_checked_in_the_browser_too(string form)
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");

        string html = await browser.GetStringAsync(form);

        var input = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*name=\"Year\"[^>]*>").Value;
        int year = DateTime.Now.Year;
        Assert.Contains("type=\"number\"", input);
        Assert.Contains($"data-val-range=\"Year must be between 1800 and {year}.\"", input);
        Assert.Contains("data-val-range-min=\"1800\"", input);
        Assert.Contains($"data-val-range-max=\"{year}\"", input);
        Assert.DoesNotContain(" min=", input);   // jQuery Validate would check it first, in its own words
        Assert.Contains("jquery.validate.unobtrusive", html);   // the script that reads them is on the page
    }

    [Theory]
    [InlineData("https://example.org/a/b?c=1", true)]
    [InlineData("http://example.org", true)]
    [InlineData("example.org", false)]
    [InlineData("not a url", false)]
    [InlineData("https//example.org", false)]
    public void URLs_must_be_valid_on_every_type_that_has_one(string url, bool valid)
    {
        var journal = ValidJournalArticle();
        journal.Url = url;
        var resources = new Resource[]
        {
            journal,
            new NewsArticle { Title = "T", Description = "D", Publication = "P", Url = url },
            new Media { Title = "T", Description = "D", Url = url },
        };

        foreach (var resource in resources)
        {
            var errors = Errors(resource);
            if (valid) Assert.Empty(errors);
            else Assert.Equal("Please enter a valid URL.", errors["Url"]);
        }
    }

    [Theory]
    [InlineData("10.5555/jws.2022.0142", true)]
    [InlineData("10.1", true)]
    [InlineData("11.5555/x", false)]
    [InlineData("doi:10.5555/x", false)]
    [InlineData("10", false)]
    [InlineData("10.", false)]
    public void A_DOI_starts_with_10_dot(string doi, bool valid)
    {
        var journal = ValidJournalArticle();
        journal.Doi = doi;

        var errors = Errors(journal);

        if (valid) Assert.Empty(errors);
        else Assert.Equal("DOI must start with 10.", errors["Doi"]);
    }

    // ---- the resource forms, posted for real ----

    public static TheoryData<ResourceType, Dictionary<string, string>, string, string> InvalidResourceForms => new()
    {
        { ResourceType.Placeholder, new() { ["Title"] = "", ["Description"] = "D" }, "Title", "Please enter a title." },
        { ResourceType.Placeholder, new() { ["Title"] = "T", ["Description"] = new string('a', 2001) }, "Description", "Description can't be longer than 2,000 characters." },
        { ResourceType.JournalArticle, new() { ["Title"] = "T", ["Description"] = "D" }, "Authors", "Please enter the author(s)." },
        { ResourceType.JournalArticle, new() { ["Title"] = "T", ["Description"] = "D", ["Authors"] = "A", ["Year"] = "1799" }, "Year", $"Year must be between 1800 and {DateTime.Now.Year}." },
        { ResourceType.JournalArticle, new() { ["Title"] = "T", ["Description"] = "D", ["Authors"] = "A", ["Doi"] = "11.1/x" }, "Doi", "DOI must start with 10." },
        { ResourceType.NewsArticle, new() { ["Title"] = "T", ["Description"] = "D" }, "Publication", "Please enter the publication." },
        { ResourceType.NewsArticle, new() { ["Title"] = "T", ["Description"] = "D", ["Publication"] = "P", ["Url"] = "not a url" }, "Url", "Please enter a valid URL." },
        { ResourceType.Media, new() { ["Title"] = "T", ["Description"] = "D", ["Year"] = (DateTime.Now.Year + 1).ToString() }, "Year", $"Year must be between 1800 and {DateTime.Now.Year}." },
    };

    [Theory]
    [MemberData(nameof(InvalidResourceForms))]
    public async Task An_invalid_resource_form_shows_the_form_again_with_the_error_and_saves_nothing(
        ResourceType type, Dictionary<string, string> form, string field, string message)
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();
        var controller = new ResourceController(context).SignedInAs(alice.User).WithForm(form);

        var result = await controller.CreatePost(type, returnUrl: null);

        Assert.Equal("Edit", Assert.IsType<ViewResult>(result).ViewName);
        Assert.Equal(message, Assert.Single(controller.ModelState[field]!.Errors).ErrorMessage);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task An_invalid_edit_shows_the_form_again_and_saves_nothing()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();
        var controller = new ResourceController(context).SignedInAs(alice.User)
            .WithForm(new() { ["Title"] = "", ["Description"] = "Changed" });

        var result = await controller.EditPost(alice.ResourceId, returnUrl: null);

        Assert.Equal("Edit", Assert.IsType<ViewResult>(result).ViewName);
        Assert.False(controller.ModelState.IsValid);
        Assert.Equal(before, await db.SnapshotAsync());
    }

    // ---- outlines and sections: a form that fails validation saves nothing ----
    // (MVC fills ModelState from the attributes above when it binds a posted form; calling the
    // action directly, the test adds the error the way binding would)

    [Fact]
    public async Task An_invalid_outline_shows_the_form_again_and_saves_nothing()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();

        var create = new OutlineController(context).SignedInAs(alice.User);
        create.ModelState.AddModelError("Title", "Please enter a title.");
        var edit = new OutlineController(context).SignedInAs(alice.User);
        edit.ModelState.AddModelError("Title", "Please enter a title.");

        Assert.Equal("Edit", Assert.IsType<ViewResult>(create.Create(new Outline { Title = "" })).ViewName);
        Assert.IsType<ViewResult>(edit.Edit(new Outline { OutlineId = alice.OutlineId, Title = "" }));
        Assert.Equal(before, await db.SnapshotAsync());
    }

    [Fact]
    public async Task An_invalid_section_shows_the_form_again_and_saves_nothing()
    {
        using var db = new TestDatabase();
        var (alice, _) = await db.CreateTwoUsersAsync();
        string before = await db.SnapshotAsync();
        using var context = db.CreateContext();

        var add = new SectionController(context).SignedInAs(alice.User);
        add.ModelState.AddModelError("Name", "Please enter a section name.");
        var edit = new SectionController(context).SignedInAs(alice.User);
        edit.ModelState.AddModelError("Name", "Please enter a section name.");

        Assert.Equal("Edit", Assert.IsType<ViewResult>(add.Add(new Section { OutlineId = alice.OutlineId, Name = "" })).ViewName);
        var editResult = Assert.IsType<ViewResult>(edit.Edit(new Section { SectionId = alice.SectionId, Name = "" }));
        Assert.Equal(alice.OutlineId, Assert.IsType<Section>(editResult.Model).OutlineId);   // the form keeps its outline
        Assert.Equal(before, await db.SnapshotAsync());
    }

    // and through the whole app, a blank outline title really is refused
    [Fact]
    public async Task A_blank_outline_title_is_refused_through_the_app()
    {
        using var db = new TestDatabase();
        using var app = new TestApp(db);
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("first@example.com");
        await browser.GetAsync("/");
        using var context = db.CreateContext();
        int outlines = await context.Outlines.CountAsync();

        var response = await browser.SubmitAsync("/outline/create", new() { ["Title"] = "", ["Description"] = "D" });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);   // the form again, not a redirect
        Assert.Contains("Please enter a title.", await response.Content.ReadAsStringAsync());
        Assert.Equal(outlines, await context.Outlines.CountAsync());
    }
}
