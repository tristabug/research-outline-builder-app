using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureResourceChangeUsages : IEntityTypeConfiguration<ResourceChangeUsage>
    {
        public void Configure(EntityTypeBuilder<ResourceChangeUsage> entity)
        {
            // add-only: deleting a change can't take its usage rows with it
            entity.HasOne(u => u.ResourceChange)
                .WithMany(c => c.Usages)
                .HasForeignKey(u => u.ResourceChangeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Deleting an outline or section keeps its usage rows, with the ID cleared (the
            // title and name were copied in). For sections the database clears it. For outlines
            // it can't: deleting an outline also deletes its sections, which would give SQL
            // Server two cascade paths to this table ("multiple cascade paths"), so the database
            // only refuses to delete an outline that usage rows still point to, and the app
            // clears OutlineId first, in the same save (OutlineController.Delete).
            entity.HasOne(u => u.Outline)
                .WithMany()
                .HasForeignKey(u => u.OutlineId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(u => u.Section)
                .WithMany()
                .HasForeignKey(u => u.SectionId)
                .OnDelete(DeleteBehavior.SetNull);

            // the same lengths as Outline.Title and Section.Name
            entity.Property(u => u.OutlineTitle)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(u => u.SectionName)
                .IsRequired()
                .HasMaxLength(100);
        }
    }
}
