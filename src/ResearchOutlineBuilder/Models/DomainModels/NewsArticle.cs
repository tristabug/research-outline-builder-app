using System.ComponentModel.DataAnnotations;

namespace ResearchOutlineBuilder.Models
{
    public class NewsArticle : Resource
    {
        public NewsArticle() => ResourceType = ResourceType.NewsArticle;

        [Display(Name = "Author(s)")]
        public string? Authors { get; set; }

        [Required(ErrorMessage = "Please enter the publication.")]
        public string Publication { get; set; } = string.Empty;

        [Display(Name = "Date Published")]
        [DataType(DataType.Date)]
        public DateTime? DatePublished { get; set; }

        [Display(Name = "URL")]
        [Url(ErrorMessage = "Please enter a valid URL.")]
        public string? Url { get; set; }

        public override string Summary => WithYear(Publication, DatePublished?.Year);
    }
}
