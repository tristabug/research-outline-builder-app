using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureNewsArticles : IEntityTypeConfiguration<NewsArticle>
    {
        public void Configure(EntityTypeBuilder<NewsArticle> entity)
        {
            // share one column with the other types that have the same field
            entity.Property(n => n.Authors).HasColumnName("Authors");
            entity.Property(n => n.Url).HasColumnName("Url");

            // seed initial data (sample record for the prototype)
            entity.HasData(
                new NewsArticle
                {
                    ResourceId = 3,
                    Title = "Companies Rethink Office Space as Hybrid Work Holds Steady",
                    Description = "News coverage of employers shrinking or redesigning offices after hybrid schedules stuck.",
                    Authors = "Lee, J.",
                    Publication = "The Example Times",
                    DatePublished = new DateTime(2025, 3, 14),
                    Url = "https://example.com/news/hybrid-office-space",
                    DateCreated = new DateTime(2026, 11, 12)
                }
            );
        }
    }
}
