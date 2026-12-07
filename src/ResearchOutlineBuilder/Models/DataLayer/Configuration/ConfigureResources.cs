using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureResources : IEntityTypeConfiguration<Resource>
    {
        public void Configure(EntityTypeBuilder<Resource> entity)
        {
            // each resource belongs to one account. Accounts are never deleted (the app has no
            // way to), so deleting one is blocked rather than deleting its resources.
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.UserId);

            // table-per-hierarchy: all four resource types share the Resources table,
            // and the ResourceType column records which type each row is
            entity.Property(r => r.ResourceType)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasDiscriminator(r => r.ResourceType)
                .HasValue<JournalArticle>(ResourceType.JournalArticle)
                .HasValue<NewsArticle>(ResourceType.NewsArticle)
                .HasValue<Media>(ResourceType.Media)
                .HasValue<Placeholder>(ResourceType.Placeholder);

            entity.Property(r => r.Title).IsRequired();
            entity.Property(r => r.Description).IsRequired().HasMaxLength(2000);
        }
    }
}
