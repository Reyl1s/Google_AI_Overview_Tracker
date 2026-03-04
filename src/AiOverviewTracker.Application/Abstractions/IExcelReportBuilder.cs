using AiOverviewTracker.Domain.Entities;

namespace AiOverviewTracker.Application.Abstractions;

public interface IExcelReportBuilder
{
    byte[] Build(Guid runId, IReadOnlyCollection<CheckEntity> checks);
}
