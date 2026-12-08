namespace ResearchOutlineBuilder.Models
{
    // One field that an edit changed, with its value before and after. Only edits have field
    // rows, and only for fields that actually changed.
    public class ResourceChangeField
    {
        public int ResourceChangeFieldId { get; set; }

        public int ResourceChangeId { get; set; }

        // the field that changed, e.g. "Title"
        public string FieldName { get; set; } = string.Empty;

        // empty when the field was blank before or after the edit
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }

        // navigation property
        public ResourceChange ResourceChange { get; set; } = null!;
    }
}
