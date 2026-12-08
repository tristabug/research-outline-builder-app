using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ResearchOutlineBuilder.Models
{
    // IdentityDbContext adds the account tables (AspNetUsers, AspNetRoles, and so on)
    // to the same database as the app's own tables.
    public class ResearchOutlineContext : IdentityDbContext<ApplicationUser>
    {
        public ResearchOutlineContext(DbContextOptions<ResearchOutlineContext> options)
            : base(options)
        { }

        public DbSet<Outline> Outlines { get; set; } = null!;
        public DbSet<Section> Sections { get; set; } = null!;
        public DbSet<Resource> Resources { get; set; } = null!;
        public DbSet<SectionResource> SectionResources { get; set; } = null!;

        // the change log (add-only; see ResourceChange)
        public DbSet<ResourceChange> ResourceChanges { get; set; } = null!;
        public DbSet<ResourceChangeField> ResourceChangeFields { get; set; } = null!;
        public DbSet<ResourceChangeUsage> ResourceChangeUsages { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // configure the Identity tables first
            base.OnModelCreating(modelBuilder);

            // configure entities
            modelBuilder.ApplyConfiguration(new ConfigureOutlines());
            modelBuilder.ApplyConfiguration(new ConfigureSections());
            modelBuilder.ApplyConfiguration(new ConfigureResources());
            modelBuilder.ApplyConfiguration(new ConfigureJournalArticles());
            modelBuilder.ApplyConfiguration(new ConfigureNewsArticles());
            modelBuilder.ApplyConfiguration(new ConfigureMedia());
            modelBuilder.ApplyConfiguration(new ConfigurePlaceholders());
            modelBuilder.ApplyConfiguration(new ConfigureSectionResources());
            modelBuilder.ApplyConfiguration(new ConfigureResourceChanges());
            modelBuilder.ApplyConfiguration(new ConfigureResourceChangeFields());
            modelBuilder.ApplyConfiguration(new ConfigureResourceChangeUsages());
        }
    }
}
