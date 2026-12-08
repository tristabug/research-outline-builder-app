using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // for ValidateNever

namespace ResearchOutlineBuilder.Models
{
    // The paper being planned. An outline has many ordered sections.
    public class Outline
    {
        public int OutlineId { get; set; }

        [Required(ErrorMessage = "Please enter a title.")]
        [MaxLength(200, ErrorMessage = "Title can't be longer than 200 characters.")]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public DateTime DateCreated { get; set; } = DateTime.Now;

        // updated whenever anything in the outline changes
        public DateTime DateModified { get; set; } = DateTime.Now;

        // the account that owns this outline; set by the app, never by a posted form.
        // Empty only for outlines from before accounts (sample data, or a database made
        // before v1.1) until the first account claims them (see OwnerlessDataClaim).
        public string? UserId { get; set; }

        // navigation properties
        [ValidateNever]
        public ApplicationUser? User { get; set; }
        public ICollection<Section> Sections { get; set; } = new List<Section>();
    }
}
