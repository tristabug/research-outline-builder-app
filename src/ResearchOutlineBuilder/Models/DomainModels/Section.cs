using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // for ValidateNever

namespace ResearchOutlineBuilder.Models
{
    // One part of an outline (Introduction, Literature Review, or a custom name).
    public class Section
    {
        public int SectionId { get; set; }

        // foreign key property
        public int OutlineId { get; set; }

        [Required(ErrorMessage = "Please enter a section name.")]
        [MaxLength(100, ErrorMessage = "Section name can't be longer than 100 characters.")]
        public string Name { get; set; } = string.Empty;

        public string? Notes { get; set; }

        // the section's order in the outline (1, 2, 3...)
        public int Position { get; set; }

        // navigation properties
        [ValidateNever]
        public Outline Outline { get; set; } = null!;
        public ICollection<SectionResource> SectionResources { get; set; } = new List<SectionResource>();
    }
}
