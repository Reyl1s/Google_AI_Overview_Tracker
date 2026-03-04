using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Entities;

public sealed class RunEntity
{
    public Guid Id { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public string ParamsJson { get; set; } = string.Empty;
    public RunStatus Status { get; set; }

    public ICollection<SiteEntity> Sites { get; set; } = new List<SiteEntity>();
    public ICollection<CheckEntity> Checks { get; set; } = new List<CheckEntity>();
}
