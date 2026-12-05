using System.ComponentModel.DataAnnotations;

namespace ResearchOutlineBuilder.Models
{
    public class JournalArticle : Resource
    {
        public JournalArticle() => ResourceType = ResourceType.JournalArticle;

        [Required(ErrorMessage = "Please enter the author(s).")]
        public string Authors { get; set; } = string.Empty;

        [ValidYear]
        public int? Year { get; set; }

        [Display(Name = "Journal Name")]
        public string? JournalName { get; set; }

        public string? Volume { get; set; }

        public string? Issue { get; set; }

        public string? Pages { get; set; }

        [Display(Name = "DOI")]
        [RegularExpression(@"^10\..+", ErrorMessage = "DOI must start with 10.")]
        public string? Doi { get; set; }

        [Display(Name = "URL")]
        [Url(ErrorMessage = "Please enter a valid URL.")]
        public string? Url { get; set; }

        public override string Summary => WithYear(Authors, Year);
    }
}
