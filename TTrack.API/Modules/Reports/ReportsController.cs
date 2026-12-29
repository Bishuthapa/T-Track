using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Modules.Reports.Queries;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Reports;

[ApiController]
[Authorize]
[Route("api/v1/reports")]
public sealed class ReportsController(IReportQueries reports) : ControllerBase
{
    /// <summary>Longest period one call covers: a little over a year, enough for twelve months in either calendar.</summary>
    private const int MaxDays = 400;

    [HttpGet]
    public Task<ReportDto> Get(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] ReportScope scope = ReportScope.Household, [FromQuery] bool netWorthOnly = false, CancellationToken ct = default)
    {
        if (to < from) throw new AppValidationException("to", "The end date is before the start date.");
        if (to.DayNumber - from.DayNumber >= MaxDays) throw new AppValidationException("to", $"Pick a period of at most {MaxDays} days.");
        return reports.ReportAsync(from, to, scope, netWorthOnly, ct);
    }
}
