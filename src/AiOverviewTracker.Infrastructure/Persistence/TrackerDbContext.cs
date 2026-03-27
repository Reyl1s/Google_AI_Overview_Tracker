using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiOverviewTracker.Infrastructure.Persistence;

public sealed class TrackerDbContext(DbContextOptions<TrackerDbContext> options) : DbContext(options), ITrackerDbContext
{
    public DbSet<RunEntity> Runs => Set<RunEntity>();
    public DbSet<SiteEntity> Sites => Set<SiteEntity>();
    public DbSet<QueryEntity> Queries => Set<QueryEntity>();
    public DbSet<CheckEntity> Checks => Set<CheckEntity>();
    public DbSet<ArtifactEntity> Artifacts => Set<ArtifactEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RunEntity>(cfg =>
        {
            cfg.ToTable("runs");
            cfg.HasKey(x => x.Id);
            cfg.Property(x => x.ParamsJson).IsRequired();
        });

        modelBuilder.Entity<SiteEntity>(cfg =>
        {
            cfg.ToTable("sites");
            cfg.HasKey(x => x.Id);
            cfg.Property(x => x.Url).IsRequired();
            cfg.Property(x => x.Host).IsRequired();
            cfg.HasOne(x => x.Run)
                .WithMany(x => x.Sites)
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QueryEntity>(cfg =>
        {
            cfg.ToTable("queries");
            cfg.HasKey(x => x.Id);
            cfg.Property(x => x.Text).IsRequired();
            cfg.Property(x => x.RequestId);
            cfg.Property(x => x.Source).HasConversion<int>();
            cfg.HasOne(x => x.Site)
                .WithMany(x => x.Queries)
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CheckEntity>(cfg =>
        {
            cfg.ToTable("checks");
            cfg.HasKey(x => x.Id);
            cfg.Property(x => x.Status).HasConversion<int>();
            cfg.HasOne(x => x.Run)
                .WithMany(x => x.Checks)
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);
            cfg.HasOne(x => x.Site)
                .WithMany(x => x.Checks)
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
            cfg.HasOne(x => x.Query)
                .WithMany(x => x.Checks)
                .HasForeignKey(x => x.QueryId)
                .OnDelete(DeleteBehavior.Cascade);

            cfg.HasIndex(x => x.RunId);
            cfg.HasIndex(x => x.SiteId);
            cfg.HasIndex(x => new { x.RunId, x.SiteId });
            cfg.HasIndex(x => new { x.RunId, x.HasDomainInAiBlock });
        });

        modelBuilder.Entity<ArtifactEntity>(cfg =>
        {
            cfg.ToTable("artifacts");
            cfg.HasKey(x => x.Id);
            cfg.Property(x => x.Path).IsRequired();
            cfg.Property(x => x.Type).HasConversion<int>();
            cfg.HasOne(x => x.Check)
                .WithMany(x => x.Artifacts)
                .HasForeignKey(x => x.CheckId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
