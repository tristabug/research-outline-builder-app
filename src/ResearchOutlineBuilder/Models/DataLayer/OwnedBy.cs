namespace ResearchOutlineBuilder.Models
{
    // Narrows a query to the records a user owns. Every page uses these, so a record that
    // belongs to someone else behaves exactly like one that doesn't exist (Not Found),
    // and lists and counts only include your own.
    //
    // Outlines and resources have an owner (UserId). Sections and section-resource links
    // belong to an outline, so they're yours when their outline is. A resource's change log
    // is yours when the resource is. A null user (no one
    // signed in) owns nothing; records with no owner yet belong to no one until the first
    // account claims them (see OwnerlessDataClaim).
    public static class OwnedByExtensions
    {
        public static IQueryable<Outline> OwnedBy(this IQueryable<Outline> outlines, string? userId) =>
            userId == null ? outlines.Where(_ => false) : outlines.Where(o => o.UserId == userId);

        public static IQueryable<Resource> OwnedBy(this IQueryable<Resource> resources, string? userId) =>
            userId == null ? resources.Where(_ => false) : resources.Where(r => r.UserId == userId);

        public static IQueryable<Section> OwnedBy(this IQueryable<Section> sections, string? userId) =>
            userId == null ? sections.Where(_ => false) : sections.Where(s => s.Outline.UserId == userId);

        // a link is yours when its section's outline is; links are only ever made between
        // your own section and your own resource (SectionResourceController.Add)
        public static IQueryable<SectionResource> OwnedBy(this IQueryable<SectionResource> links, string? userId) =>
            userId == null ? links.Where(_ => false) : links.Where(sr => sr.Section.Outline.UserId == userId);

        // a change log entry is yours when its resource is
        public static IQueryable<ResourceChange> OwnedBy(this IQueryable<ResourceChange> changes, string? userId) =>
            userId == null ? changes.Where(_ => false) : changes.Where(c => c.Resource.UserId == userId);
    }
}
