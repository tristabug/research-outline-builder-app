using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // for ValidateNever

namespace ResearchOutlineBuilder.Models
{
    // Links a resource to a section (many-to-many), with notes on how the
    // resource will be used in that section.
    public class SectionResource
    {
        public int SectionResourceId { get; set; }

        // foreign key properties
        public int SectionId { get; set; }
        public int ResourceId { get; set; }

        public string? Notes { get; set; }

        // resources in a section are listed in the order they were added
        public DateTime DateAdded { get; set; } = DateTime.Now;

        // navigation properties
        [ValidateNever]
        public Section Section { get; set; } = null!;
        [ValidateNever]
        public Resource Resource { get; set; } = null!;
    }
}
