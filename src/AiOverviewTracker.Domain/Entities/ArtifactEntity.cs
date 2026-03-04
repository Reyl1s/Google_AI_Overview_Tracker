using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Entities;

public sealed class ArtifactEntity
{
    public Guid Id { get; set; }
    public Guid CheckId { get; set; }
    public ArtifactType Type { get; set; }
    public string Path { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public CheckEntity Check { get; set; } = default!;
}
