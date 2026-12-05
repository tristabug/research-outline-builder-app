namespace ResearchOutlineBuilder.Models
{
    // Resource Library page: the filtered list plus the current filter settings.
    public class ResourceLibraryViewModel
    {
        public List<ResourceListItem> Items { get; set; } = new();

        public bool ShowArchived { get; set; }
        public ResourceType? Type { get; set; }
        public string? Search { get; set; }

        public int ActiveCount { get; set; }
        public int ArchivedCount { get; set; }
    }

    public class ResourceListItem
    {
        public Resource Resource { get; set; } = null!;

        // how many sections (across all outlines) link to the resource
        public int SectionCount { get; set; }
    }
}
