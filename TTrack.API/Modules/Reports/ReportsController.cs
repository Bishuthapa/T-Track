using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Accounts.Services;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Modules.Reports.Queries;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Reports;

[ApiController]
[Authorize]
[Route("api/v1/reports")]
public sealed class ReportsController(IReportQueries reports, IAccountService accounts) : ControllerBase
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

    /// <summary>
    /// Net worth on each date asked for, usually month ends. The caller picks them because it knows whether a month is
    /// an AD or a BS one. Worked out exactly like the figure on the dashboard.
    /// </summary>
    [HttpGet("net-worth")]
    public async Task<IReadOnlyList<NetWorthPointDto>> NetWorth(
        [FromQuery] DateOnly[] date, [FromQuery] ReportScope scope = ReportScope.Household, CancellationToken ct = default)
    {
        if (date.Length is 0 or > 24) throw new AppValidationException("date", "Ask for 1 to 24 dates.");
        var points = new List<NetWorthPointDto>(date.Length);
        foreach (var day in date) points.Add(new(day, (await accounts.NetWorthAsync(scope, day, ct)).Total));
        return points;
    }
}
