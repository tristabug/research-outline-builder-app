using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureResourceChanges : IEntityTypeConfiguration<ResourceChange>
    {
        public void Configure(EntityTypeBuilder<ResourceChange> entity)
        {
            // a resource with a change log can't be deleted, and deleting can't remove the log
            // (resources are only archived; deleting an account deletes the log first, in order)
            entity.HasOne(c => c.Resource)
                .WithMany(r => r.Changes)
                .HasForeignKey(c => c.ResourceId)
                .OnDelete(DeleteBehavior.Restrict);

            // stored as text ("Created", "Edited", ...), like ResourceType
            entity.Property(c => c.Action)
                .HasConversion<string>()
                .HasMaxLength(20);

            // a resource's log is read newest first
            entity.HasIndex(c => new { c.ResourceId, c.DateChanged });

            // seed data: every sample resource starts with a Created change, dated when it was
            // created, so it has a history. Databases made before the change log get these (and
            // a Created change for every other resource) from the AddCreatedChanges migration,
            // which skips any sample resource that no longer exists.
            entity.HasData(
                Created(1, new DateTime(2026, 11, 10)),
                Created(2, new DateTime(2026, 11, 10)),
                Created(3, new DateTime(2026, 11, 12)),
                Created(4, new DateTime(2026, 11, 14)),
                Created(5, new DateTime(2026, 11, 15)),
                Created(6, new DateTime(2026, 11, 18)),
                Created(7, new DateTime(2026, 11, 18))
            );
        }

        // the sample resource with this id was created on this date; its change has the same id
        private static ResourceChange Created(int resourceId, DateTime dateCreated) => new()
        {
            ResourceChangeId = resourceId,
            ResourceId = resourceId,
            Action = ResourceChangeAction.Created,
            DateChanged = dateCreated,
        };
    }
}
