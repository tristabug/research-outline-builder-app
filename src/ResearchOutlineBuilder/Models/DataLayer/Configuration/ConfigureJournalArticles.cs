using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureJournalArticles : IEntityTypeConfiguration<JournalArticle>
    {
        public void Configure(EntityTypeBuilder<JournalArticle> entity)
        {
            // share one column with the other types that have the same field
            entity.Property(j => j.Authors).HasColumnName("Authors");
            entity.Property(j => j.Year).HasColumnName("Year");
            entity.Property(j => j.Url).HasColumnName("Url");

            // seed initial data (sample records for the prototype, not real citations)
            entity.HasData(
                new JournalArticle
                {
                    ResourceId = 1,
                    Title = "Productivity Effects of Hybrid Work Schedules",
                    Description = "Compares output of employees on two-day, three-day, and fully in-office schedules over one year.",
                    Authors = "Morgan, T.; Patel, R.",
                    Year = 2022,
                    JournalName = "Journal of Workplace Studies",
                    Volume = "14",
                    Issue = "2",
                    Pages = "45-67",
                    Doi = "10.5555/jws.2022.0142",
                    Url = "https://example.org/jws/2022/0142",
                    DateCreated = new DateTime(2026, 11, 10)
                },
                new JournalArticle
                {
                    ResourceId = 2,
                    Title = "Commute Time and Job Satisfaction",
                    Description = "Survey of office workers linking longer commutes to lower job satisfaction.",
                    Authors = "Nguyen, H.",
                    Year = 2019,
                    JournalName = "Journal of Workplace Studies",
                    Volume = "11",
                    Issue = "4",
                    Pages = "301-318",
                    Doi = "10.5555/jws.2019.0417",
                    IsArchived = true,
                    DateCreated = new DateTime(2026, 11, 10),
                    DateArchived = new DateTime(2026, 11, 20)
                },
                new JournalArticle
                {
                    ResourceId = 6,
                    Title = "Tree Canopy Cover and Summer Surface Temperatures",
                    Description = "Measures how neighborhood tree cover relates to afternoon surface temperatures in three cities.",
                    Authors = "Alvarez, M.; Okafor, D.",
                    Year = 2021,
                    JournalName = "Urban Climate Review",
                    Doi = "10.5555/ucr.2021.0088",
                    DateCreated = new DateTime(2026, 11, 18)
                }
            );
        }
    }
}
