using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // for ValidateNever

namespace ResearchOutlineBuilder.Models
{
    // Add Resource to Section page: the section, the resources that can be added
    // to it (filtered), and the user's choice and notes.
    public class AddResourceViewModel
    {
        // display only (not posted back)
        [ValidateNever]
        public Section Section { get; set; } = null!;
        [ValidateNever]
        public List<Resource> Resources { get; set; } = new();

        // filters
        public ResourceType? Type { get; set; }
        public string? Search { get; set; }

        // the user's input
        public int? ResourceId { get; set; }
        public string? Notes { get; set; }
    }
}
