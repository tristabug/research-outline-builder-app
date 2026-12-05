using Microsoft.EntityFrameworkCore;

namespace ResearchOutlineBuilder.Models
{
    public class ResearchOutlineContext : DbContext
    {
        public ResearchOutlineContext(DbContextOptions<ResearchOutlineContext> options)
            : base(options)
        { }

        public DbSet<Outline> Outlines { get; set; } = null!;
        public DbSet<Section> Sections { get; set; } = null!;
        public DbSet<Resource> Resources { get; set; } = null!;
        public DbSet<SectionResource> SectionResources { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // configure entities
            modelBuilder.ApplyConfiguration(new ConfigureOutlines());
            modelBuilder.ApplyConfiguration(new ConfigureSections());
            modelBuilder.ApplyConfiguration(new ConfigureResources());
            modelBuilder.ApplyConfiguration(new ConfigureJournalArticles());
            modelBuilder.ApplyConfiguration(new ConfigureNewsArticles());
            modelBuilder.ApplyConfiguration(new ConfigureMedia());
            modelBuilder.ApplyConfiguration(new ConfigurePlaceholders());
            modelBuilder.ApplyConfiguration(new ConfigureSectionResources());
        }
    }
}
