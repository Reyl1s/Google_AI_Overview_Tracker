namespace AiOverviewTracker.Domain.Entities;

public sealed class SiteEntity
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public string? Topic { get; set; }

    public RunEntity Run { get; set; } = default!;
    public ICollection<QueryEntity> Queries { get; set; } = new List<QueryEntity>();
    public ICollection<CheckEntity> Checks { get; set; } = new List<CheckEntity>();
}
