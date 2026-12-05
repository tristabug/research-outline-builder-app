using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigurePlaceholders : IEntityTypeConfiguration<Placeholder>
    {
        public void Configure(EntityTypeBuilder<Placeholder> entity)
        {
            // seed initial data
            entity.HasData(
                new Placeholder
                {
                    ResourceId = 5,
                    Title = "Need a chart comparing output before and after hybrid schedules",
                    Description = "Bar chart with one pair of bars per team. Look for a dataset or build it from the hybrid schedules article.",
                    DateCreated = new DateTime(2026, 11, 15)
                }
            );
        }
    }
}
