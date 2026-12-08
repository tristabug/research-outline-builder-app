using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureResourceChangeFields : IEntityTypeConfiguration<ResourceChangeField>
    {
        public void Configure(EntityTypeBuilder<ResourceChangeField> entity)
        {
            // add-only: deleting a change can't take its field rows with it
            entity.HasOne(f => f.ResourceChange)
                .WithMany(c => c.Fields)
                .HasForeignKey(f => f.ResourceChangeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(f => f.FieldName)
                .IsRequired()
                .HasMaxLength(100);
        }
    }
}
