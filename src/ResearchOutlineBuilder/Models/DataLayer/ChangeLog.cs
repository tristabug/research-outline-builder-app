using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace ResearchOutlineBuilder.Models
{
    // Records changes to resources in their change log (ResourceChange and its field and usage
    // rows). ResourceController calls it in every action that changes a resource, just before
    // saving, and the change is saved with the resource in the same SaveChanges. A guard test
    // (ChangeLogGuardTests) checks that every such action adds exactly one change, so a new
    // action that forgets to call it fails the tests.
    //
    // Every change gets a usage row for each section the resource is in at that moment, with
    // the outline's title and the section's name copied in, so the log still shows what was
    // affected after an outline or section is renamed or deleted.
    public class ChangeLog(ResearchOutlineContext context)
    {
        // A new resource, before it's saved. It isn't in any sections yet, so no usage rows.
        public ResourceChange Created(Resource resource) =>
            Add(resource, ResourceChangeAction.Created, resource.DateCreated);

        // An edited resource, after the form is applied to it and before it's saved: one field
        // row for each field whose value changed. Returns null, and adds nothing, if no field
        // changed.
        public ResourceChange? Edited(Resource resource)
        {
            var entry = context.Entry(resource);
            entry.DetectChanges();
            var fields = entry.Properties
                .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                .Select(p => new ResourceChangeField
                {
                    FieldName = p.Metadata.Name,
                    OldValue = Text(p.OriginalValue),
                    NewValue = Text(p.CurrentValue),
                })
                .ToList();
            if (fields.Count == 0) return null;

            var change = Add(resource, ResourceChangeAction.Edited, DateTime.Now);
            foreach (var field in fields) change.Fields.Add(field);
            return change;
        }

        public ResourceChange Archived(Resource resource) =>
            Add(resource, ResourceChangeAction.Archived, resource.DateArchived ?? DateTime.Now);

        public ResourceChange Restored(Resource resource) =>
            Add(resource, ResourceChangeAction.Restored, DateTime.Now);

        private ResourceChange Add(Resource resource, ResourceChangeAction action, DateTime when)
        {
            var change = new ResourceChange { Resource = resource, Action = action, DateChanged = when };
            foreach (var usage in UsagesOf(resource)) change.Usages.Add(usage);
            context.ResourceChanges.Add(change);
            return change;
        }

        // the sections the resource is in right now (none for a resource that isn't saved yet)
        private IEnumerable<ResourceChangeUsage> UsagesOf(Resource resource)
        {
            if (resource.ResourceId == 0) return [];
            return context.SectionResources
                .Where(sr => sr.ResourceId == resource.ResourceId)
                .OrderBy(sr => sr.Section.Outline.Title).ThenBy(sr => sr.Section.Position)
                .Select(sr => new ResourceChangeUsage
                {
                    OutlineId = sr.Section.OutlineId,
                    OutlineTitle = sr.Section.Outline.Title,
                    SectionId = sr.SectionId,
                    SectionName = sr.Section.Name,
                })
                .AsNoTracking()
                .ToList();
        }

        // A field's value as text, the same whatever the user's settings: dates as yyyy-MM-dd,
        // numbers without separators, and choices (like a Media Kind) by name. Blank stays empty.
        private static string? Text(object? value) => value switch
        {
            null => null,
            string s => s.Length == 0 ? null : s,
            DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
    }
}
