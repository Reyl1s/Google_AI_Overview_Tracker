using AiOverviewTracker.Domain.Enums;

namespace AiOverviewTracker.Domain.Entities;

public sealed class QueryEntity
{
    public Guid Id { get; set; }
    public Guid SiteId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? RequestId { get; set; }
    public QuerySource Source { get; set; }

    public SiteEntity Site { get; set; } = default!;
    public ICollection<CheckEntity> Checks { get; set; } = new List<CheckEntity>();
}
