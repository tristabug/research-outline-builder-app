namespace ResearchOutlineBuilder.Models
{
    // A section the resource was in when a change happened. The outline's title and the
    // section's name are copied in, so the log still shows what was affected after an outline
    // or section is renamed or deleted. Deleting one clears its ID here and keeps the copy.
    public class ResourceChangeUsage
    {
        public int ResourceChangeUsageId { get; set; }

        public int ResourceChangeId { get; set; }

        // cleared when the outline is deleted
        public int? OutlineId { get; set; }

        // the outline's title at the time of the change
        public string OutlineTitle { get; set; } = string.Empty;

        // cleared when the section (or its outline) is deleted
        public int? SectionId { get; set; }

        // the section's name at the time of the change
        public string SectionName { get; set; } = string.Empty;

        // navigation properties
        public ResourceChange ResourceChange { get; set; } = null!;
        public Outline? Outline { get; set; }
        public Section? Section { get; set; }
    }
}
