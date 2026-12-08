namespace ResearchOutlineBuilder.Models
{
    // One entry in a resource's change log: the resource was created, edited, archived, or
    // restored. An edit also has a field row for each field that changed, and every change
    // has a usage row for each section the resource was in at that moment.
    //
    // The change log is add-only: nothing in the app edits or deletes its rows, and the
    // database won't delete them through a resource (see ConfigureResourceChanges). The one
    // exception is deleting an account, which deletes everything the account owns
    // (AccountDeletion). It has no owner of its own: it's yours when its resource is (OwnedBy).
    public class ResourceChange
    {
        public int ResourceChangeId { get; set; }

        public int ResourceId { get; set; }

        public DateTime DateChanged { get; set; } = DateTime.Now;

        public ResourceChangeAction Action { get; set; }

        // navigation properties
        public Resource Resource { get; set; } = null!;
        public ICollection<ResourceChangeField> Fields { get; set; } = new List<ResourceChangeField>();
        public ICollection<ResourceChangeUsage> Usages { get; set; } = new List<ResourceChangeUsage>();
    }
}
