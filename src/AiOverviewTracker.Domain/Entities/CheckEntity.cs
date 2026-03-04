using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Entities;

public sealed class CheckEntity
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public Guid SiteId { get; set; }
    public Guid QueryId { get; set; }
    public DateTime CheckedAtUtc { get; set; }
    public bool HasAiBlock { get; set; }
    public bool HasDomainInAiBlock { get; set; }
    public CheckStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public string? DetectorVersion { get; set; }

    public RunEntity Run { get; set; } = default!;
    public SiteEntity Site { get; set; } = default!;
    public QueryEntity Query { get; set; } = default!;
    public ICollection<ArtifactEntity> Artifacts { get; set; } = new List<ArtifactEntity>();
}
