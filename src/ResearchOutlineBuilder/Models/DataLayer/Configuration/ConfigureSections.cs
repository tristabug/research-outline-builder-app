using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureSections : IEntityTypeConfiguration<Section>
    {
        public void Configure(EntityTypeBuilder<Section> entity)
        {
            // deleting an outline deletes its sections
            entity.HasOne(s => s.Outline)
                .WithMany(o => o.Sections)
                .HasForeignKey(s => s.OutlineId)
                .OnDelete(DeleteBehavior.Cascade);

            // seed initial data
            entity.HasData(
                new Section { SectionId = 1, OutlineId = 1, Name = "Introduction", Position = 1,
                    Notes = "Set up the shift to hybrid work and why productivity is the open question." },
                new Section { SectionId = 2, OutlineId = 1, Name = "Literature Review", Position = 2 },
                new Section { SectionId = 3, OutlineId = 1, Name = "Methodology", Position = 3 },
                new Section { SectionId = 4, OutlineId = 1, Name = "Discussion", Position = 4 },
                new Section { SectionId = 5, OutlineId = 2, Name = "Introduction", Position = 1 },
                new Section { SectionId = 6, OutlineId = 2, Name = "Literature Review", Position = 2 }
            );
        }
    }
}
