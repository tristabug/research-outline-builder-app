using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;    // for ValidateNever

namespace ResearchOutlineBuilder.Models
{
    // A source in the Resource Library. All four types are stored in one Resources table
    // (table-per-hierarchy), with ResourceType recording which type each row is.
    // Resources are never deleted, only archived.
    public abstract class Resource
    {
        public int ResourceId { get; set; }

        // set by each subclass; can't be changed after the resource is created
        public ResourceType ResourceType { get; protected set; }

        [Required(ErrorMessage = "Please enter a title.")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a description.")]
        [MaxLength(2000, ErrorMessage = "Description can't be longer than 2,000 characters.")]
        public string Description { get; set; } = string.Empty;

        public bool IsArchived { get; set; }

        public DateTime DateCreated { get; set; } = DateTime.Now;

        // set when archived, cleared when restored
        public DateTime? DateArchived { get; set; }

        // the account that owns this resource; set by the app, never by a posted form.
        // Empty only for resources from before accounts (sample data, or a database made
        // before v1.1) until the first account claims them (see OwnerlessDataClaim).
        public string? UserId { get; set; }

        // navigation properties
        [ValidateNever]
        public ApplicationUser? User { get; set; }
        public ICollection<SectionResource> SectionResources { get; set; } = new List<SectionResource>();
        public ICollection<ResourceChange> Changes { get; set; } = new List<ResourceChange>();

        // display helpers (read-only, not stored in the database)
        public string TypeName => ResourceType switch
        {
            ResourceType.JournalArticle => "Journal Article",
            ResourceType.NewsArticle => "News Article",
            _ => ResourceType.ToString()
        };

        // one-line summary shown under the title, e.g. "Smith, J. & Lee, K. (2021)"
        public virtual string Summary => string.Empty;

        protected static string WithYear(string? text, int? year) =>
            string.Join(" ", new[] { text, year.HasValue ? $"({year})" : null }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
    }
}
