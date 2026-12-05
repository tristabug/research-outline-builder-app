using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureSectionResources : IEntityTypeConfiguration<SectionResource>
    {
        public void Configure(EntityTypeBuilder<SectionResource> entity)
        {
            // deleting a section deletes its links to resources
            entity.HasOne(sr => sr.Section)
                .WithMany(s => s.SectionResources)
                .HasForeignKey(sr => sr.SectionId)
                .OnDelete(DeleteBehavior.Cascade);

            // a resource can never be deleted through a link (resources are only archived)
            entity.HasOne(sr => sr.Resource)
                .WithMany(r => r.SectionResources)
                .HasForeignKey(sr => sr.ResourceId)
                .OnDelete(DeleteBehavior.Restrict);

            // the same resource can't be added to the same section twice
            entity.HasIndex(sr => new { sr.SectionId, sr.ResourceId }).IsUnique();

            // seed initial data
            entity.HasData(
                new SectionResource { SectionResourceId = 1, SectionId = 1, ResourceId = 3,
                    Notes = "Opening hook about where office work stands now.", DateAdded = new DateTime(2026, 11, 12) },
                new SectionResource { SectionResourceId = 2, SectionId = 2, ResourceId = 1,
                    Notes = "Main study for the productivity numbers.", DateAdded = new DateTime(2026, 11, 10) },
                new SectionResource { SectionResourceId = 3, SectionId = 2, ResourceId = 2,
                    DateAdded = new DateTime(2026, 11, 11) },
                new SectionResource { SectionResourceId = 4, SectionId = 3, ResourceId = 4,
                    Notes = "Source for the industry breakdown.", DateAdded = new DateTime(2026, 11, 14) },
                new SectionResource { SectionResourceId = 5, SectionId = 4, ResourceId = 5,
                    DateAdded = new DateTime(2026, 11, 15) },
                new SectionResource { SectionResourceId = 6, SectionId = 4, ResourceId = 1,
                    Notes = "Come back to the limits of this study.", DateAdded = new DateTime(2026, 11, 16) },
                new SectionResource { SectionResourceId = 7, SectionId = 5, ResourceId = 7,
                    DateAdded = new DateTime(2026, 11, 18) },
                new SectionResource { SectionResourceId = 8, SectionId = 6, ResourceId = 6,
                    DateAdded = new DateTime(2026, 11, 18) }
            );
        }
    }
}
