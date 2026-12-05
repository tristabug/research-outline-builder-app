using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureMedia : IEntityTypeConfiguration<Media>
    {
        public void Configure(EntityTypeBuilder<Media> entity)
        {
            entity.Property(m => m.MediaKind)
                .HasConversion<string>()
                .HasMaxLength(20);

            // share one column with the other types that have the same field
            entity.Property(m => m.Year).HasColumnName("Year");
            entity.Property(m => m.Url).HasColumnName("Url");

            // seed initial data (sample records for the prototype)
            entity.HasData(
                new Media
                {
                    ResourceId = 4,
                    Title = "Share of Remote Workers by Industry, 2020-2024",
                    Description = "Yearly percentage of employees working remotely at least part of the week, by industry.",
                    MediaKind = MediaKind.Dataset,
                    Creator = "Example Labor Statistics Office",
                    SourcePublisher = "Example Open Data Portal",
                    Year = 2024,
                    Url = "https://example.gov/data/remote-work-by-industry",
                    DateCreated = new DateTime(2026, 11, 14)
                },
                new Media
                {
                    ResourceId = 7,
                    Title = "Thermal Map of Downtown Heat Islands",
                    Description = "Satellite thermal image showing surface temperature differences across a downtown area.",
                    MediaKind = MediaKind.Image,
                    Creator = "Example Earth Imaging Lab",
                    Year = 2023,
                    DateCreated = new DateTime(2026, 11, 18)
                }
            );
        }
    }
}
