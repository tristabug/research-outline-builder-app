using System.ComponentModel.DataAnnotations;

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

        // navigation property
        public ICollection<Section> Sections { get; set; } = new List<Section>();
    }
}
