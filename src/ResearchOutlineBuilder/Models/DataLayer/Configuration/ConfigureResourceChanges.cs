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
        }
    }
}
