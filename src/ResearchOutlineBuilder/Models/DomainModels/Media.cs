using System.ComponentModel.DataAnnotations;

namespace ResearchOutlineBuilder.Models
{
    // An image, video, dataset, or other media source.
    public class Media : Resource
    {
        public Media() => ResourceType = ResourceType.Media;

        [Display(Name = "Media Kind")]
        public MediaKind MediaKind { get; set; }

        public string? Creator { get; set; }

        [Display(Name = "Source / Publisher")]
        public string? SourcePublisher { get; set; }

        [ValidYear]
        public int? Year { get; set; }

        [Display(Name = "URL")]
        [Url(ErrorMessage = "Please enter a valid URL.")]
        public string? Url { get; set; }

        public override string Summary => WithYear(
            string.Join(" · ", new[] { MediaKind.ToString(), Creator }
                .Where(part => !string.IsNullOrWhiteSpace(part))), Year);
    }
}
