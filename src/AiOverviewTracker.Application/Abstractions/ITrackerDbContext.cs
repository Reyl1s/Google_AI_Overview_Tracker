using AiOverviewTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiOverviewTracker.Application.Abstractions;

public interface ITrackerDbContext
{
    DbSet<RunEntity> Runs { get; }
    DbSet<SiteEntity> Sites { get; }
    DbSet<QueryEntity> Queries { get; }
    DbSet<CheckEntity> Checks { get; }
    DbSet<ArtifactEntity> Artifacts { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
