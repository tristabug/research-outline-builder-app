using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;

namespace ResearchOutlineBuilder.Models
{
    // Resource Details page (README page 7): the resource, the sections that use it now, and
    // its change log, newest first.
    public class ResourceDetailsViewModel
    {
        public Resource Resource { get; set; } = null!;

        // the sections that use the resource now, grouped by outline
        public List<OutlineUsage> UsedIn { get; set; } = new();

        // newest first
        public List<ChangeEntry> Changes { get; set; } = new();

        // Builds the page from the resource (with its sections and their outlines loaded) and its
        // change log entries (with their field and usage rows loaded).
        public static ResourceDetailsViewModel From(Resource resource, IEnumerable<ResourceChange> changes) => new()
        {
            Resource = resource,
            UsedIn = resource.SectionResources
                .GroupBy(sr => sr.Section.OutlineId)
                .Select(g => new OutlineUsage
                {
                    OutlineId = g.Key,
                    OutlineTitle = g.First().Section.Outline.Title,
                    Sections = g.OrderBy(sr => sr.Section.Position)
                        .Select(sr => new SectionUsage { SectionId = sr.SectionId, SectionName = sr.Section.Name })
                        .ToList(),
                })
                .OrderBy(o => o.OutlineTitle)
                .ToList(),
            Changes = changes
                .OrderByDescending(c => c.DateChanged).ThenByDescending(c => c.ResourceChangeId)
                .Select(c => new ChangeEntry
                {
                    DateChanged = c.DateChanged,
                    Action = c.Action,
                    Fields = c.Fields
                        .OrderBy(f => f.ResourceChangeFieldId)
                        .Select(f => new FieldChange
                        {
                            Label = FieldLabel(resource, f.FieldName),
                            OldValue = FieldValue(resource, f.FieldName, f.OldValue),
                            NewValue = FieldValue(resource, f.FieldName, f.NewValue),
                        })
                        .ToList(),
                    Usages = GroupUsages(c.Usages),
                })
                .ToList(),
        };

        // A changed field's label, the same one the resource's form shows: its [Display] name if it
        // has one (JournalName → "Journal Name"), otherwise the field's name (Title). Field rows
        // store the name in the code (ChangeLog.Edited), and the label depends on the resource's
        // type (a news article's Authors is "Author(s)").
        public static string FieldLabel(Resource resource, string fieldName) =>
            resource.GetType().GetProperty(fieldName)?.GetCustomAttribute<DisplayAttribute>()?.GetName()
            ?? fieldName;

        // A logged value for display. Values are stored as text (ChangeLog.Text); dates are stored
        // as yyyy-MM-dd and shown the way the page shows the current date.
        public static string? FieldValue(Resource resource, string fieldName, string? value)
        {
            var type = resource.GetType().GetProperty(fieldName)?.PropertyType;
            if (value != null && (type == typeof(DateTime) || type == typeof(DateTime?))
                && DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return FormatDate(date);
            return value;
        }

        public static string FormatDate(DateTime date) => date.ToString("MMM d, yyyy");

        // A change's sections, grouped by outline. An outline that's been deleted has no OutlineId
        // any more, so those are grouped by the title copied in at the time.
        private static List<OutlineUsage> GroupUsages(IEnumerable<ResourceChangeUsage> usages) => usages
            .GroupBy(u => (u.OutlineId, Title: u.OutlineId == null ? u.OutlineTitle : null))
            .Select(g => new OutlineUsage
            {
                OutlineId = g.Key.OutlineId,
                OutlineTitle = g.First().OutlineTitle,
                Sections = g.OrderBy(u => u.ResourceChangeUsageId)
                    .Select(u => new SectionUsage { SectionId = u.SectionId, SectionName = u.SectionName })
                    .ToList(),
            })
            .OrderBy(o => o.OutlineTitle)
            .ToList();
    }

    // An outline and the sections of it that use (or used) the resource. In the change log, an
    // outline or section that's been deleted has no ID and shows its old name with "(deleted)".
    public class OutlineUsage
    {
        public int? OutlineId { get; set; }
        public string OutlineTitle { get; set; } = string.Empty;
        public List<SectionUsage> Sections { get; set; } = new();

        public bool IsDeleted => OutlineId == null;
    }

    public class SectionUsage
    {
        public int? SectionId { get; set; }
        public string SectionName { get; set; } = string.Empty;

        public bool IsDeleted => SectionId == null;
    }

    // One entry in the change log, as the page shows it.
    public class ChangeEntry
    {
        public DateTime DateChanged { get; set; }
        public ResourceChangeAction Action { get; set; }

        // only edits have fields
        public List<FieldChange> Fields { get; set; } = new();

        // the sections the resource was in at the time, grouped by outline
        public List<OutlineUsage> Usages { get; set; } = new();
    }

    // A field an edit changed, by its label; a value is null when the field was blank.
    public class FieldChange
    {
        public string Label { get; set; } = string.Empty;
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
    }
}
