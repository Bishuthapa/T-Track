using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Reports.Queries;

public interface IReportQueries
{
    Task<ReportDto> ReportAsync(DateOnly from, DateOnly to, ReportScope scope, bool netWorthOnly, CancellationToken ct);
}
