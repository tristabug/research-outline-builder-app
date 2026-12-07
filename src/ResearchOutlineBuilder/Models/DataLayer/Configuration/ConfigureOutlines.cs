using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ResearchOutlineBuilder.Models
{
    internal class ConfigureOutlines : IEntityTypeConfiguration<Outline>
    {
        public void Configure(EntityTypeBuilder<Outline> entity)
        {
            // each outline belongs to one account. Accounts are never deleted (the app has no
            // way to), so deleting one is blocked rather than deleting its outlines.
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.UserId);

            // seed initial data (sample data for the prototype)
            entity.HasData(
                new Outline
                {
                    OutlineId = 1,
                    Title = "Remote Work and Employee Productivity",
                    Description = "How hybrid and fully remote schedules affect output, job satisfaction, and office use.",
                    DateCreated = new DateTime(2026, 11, 10),
                    DateModified = new DateTime(2026, 11, 24)
                },
                new Outline
                {
                    OutlineId = 2,
                    Title = "Urban Heat Islands and Public Health",
                    Description = "Early plan for a paper on city heat, tree cover, and heat-related illness.",
                    DateCreated = new DateTime(2026, 11, 18),
                    DateModified = new DateTime(2026, 11, 18)
                }
            );
        }
    }
}
