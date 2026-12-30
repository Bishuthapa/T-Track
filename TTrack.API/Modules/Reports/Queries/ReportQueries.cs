using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Reports.Queries;

public sealed class ReportQueries(AppDbContext db, ICurrentMember current, IHouseholdInfo household) : IReportQueries
{
    private sealed record Row(DateTime EntryDate, int EntryType, int CategoryId, decimal Total);

    public async Task<ReportDto> ReportAsync(DateOnly from, DateOnly to, ReportScope scope, bool netWorthOnly, CancellationToken ct)
    {
        var home = (await household.GetAsync(ct)).HomeCurrency;
        var p = new DynamicParameters();
        p.Add("HouseholdId", current.RequireHouseholdId());
        p.Add("UserId", current.RequireUserId(), DbType.String, size: 450);
        p.Add("Scope", (int)scope);
        p.Add("From", from.ToDateTime(TimeOnly.MinValue), DbType.Date);
        p.Add("To", to.ToDateTime(TimeOnly.MinValue), DbType.Date);
        p.Add("Home", home, DbType.StringFixedLength, size: 3);
        p.Add("NetWorthOnly", netWorthOnly);

        // EntryType 0 income, 1 expense. The ledger signs expenses negative; reports show them as amounts spent.
        var rows = (await db.Database.GetDbConnection().QueryAsync<Row>(new CommandDefinition("""
            SELECT l.EntryDate, l.EntryType, l.CategoryId,
                   SUM(CASE WHEN l.EntryType = 1 THEN -l.SignedAmount ELSE l.SignedAmount END) AS Total
            FROM money.VisibleLedger(@HouseholdId, @UserId, @Scope) l
            INNER JOIN money.Account a ON a.Id = l.AccountId
            WHERE l.EntryType IN (0, 1) AND l.CategoryId IS NOT NULL AND l.Currency = @Home
              AND l.EntryDate >= @From AND l.EntryDate <= @To
              AND (@NetWorthOnly = 0 OR a.IncludeInNetWorth = 1)
            GROUP BY l.EntryDate, l.EntryType, l.CategoryId
            """, p, cancellationToken: ct))).ToList();

        // Balance corrections are neither income nor expense; shown on their own, signed (D3). Adjustment is type 3.
        var adjustments = await db.Database.GetDbConnection().ExecuteScalarAsync<decimal>(new CommandDefinition("""
            SELECT COALESCE(SUM(l.SignedAmount), 0)
            FROM money.VisibleLedger(@HouseholdId, @UserId, @Scope) l
            INNER JOIN money.Account a ON a.Id = l.AccountId
            WHERE l.EntryType = 3 AND l.Currency = @Home AND l.EntryDate >= @From AND l.EntryDate <= @To
              AND (@NetWorthOnly = 0 OR a.IncludeInNetWorth = 1)
            """, p, cancellationToken: ct));

        // Spending under the same filter, split two more ways. Shared accounts have Visibility 0.
        const string spending = """
            FROM money.VisibleLedger(@HouseholdId, @UserId, @Scope) l
            INNER JOIN money.Account a ON a.Id = l.AccountId
            WHERE l.EntryType = 1 AND l.Currency = @Home AND l.EntryDate >= @From AND l.EntryDate <= @To
              AND (@NetWorthOnly = 0 OR a.IncludeInNetWorth = 1)
            """;
        var members = (await db.Database.GetDbConnection().QueryAsync<(string UserId, decimal Total)>(new CommandDefinition(
            $"SELECT l.CreatedByUserId AS UserId, -SUM(l.SignedAmount) AS Total {spending} AND a.Visibility = 0 GROUP BY l.CreatedByUserId",
            p, cancellationToken: ct))).ToList();
        var names = await db.HouseholdMembers.AsNoTracking().ToDictionaryAsync(m => m.UserId, m => m.DisplayName, ct);
        // The payee is not in the ledger view; join back to the entry, which the ledger has already filtered.
        var payees = (await db.Database.GetDbConnection().QueryAsync<NameTotalDto>(new CommandDefinition($"""
            SELECT t.Payee AS Name, -SUM(x.SignedAmount) AS Total
            FROM (SELECT l.TransactionId, l.SignedAmount {spending}) x
            INNER JOIN money.Transactions t ON t.Id = x.TransactionId
            WHERE t.Payee IS NOT NULL
            GROUP BY t.Payee
            ORDER BY Total DESC, Name
            OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY
            """, p, cancellationToken: ct))).ToList();

        // An entry with two tags counts under both, so these do not add up to the total.
        var tags = (await db.Database.GetDbConnection().QueryAsync<NameTotalDto>(new CommandDefinition($"""
            SELECT MIN(g.Name) AS Name, -SUM(x.SignedAmount) AS Total
            FROM (SELECT l.TransactionId, l.SignedAmount {spending}) x
            INNER JOIN money.TransactionTag g ON g.TransactionId = x.TransactionId
            GROUP BY UPPER(g.Name)
            ORDER BY Total DESC, Name
            """, p, cancellationToken: ct))).ToList();

        List<CategoryTotalDto> ByCategory(int type) => rows.Where(r => r.EntryType == type)
            .GroupBy(r => r.CategoryId)
            .Select(g => new CategoryTotalDto(g.Key, g.Sum(r => r.Total)))
            .OrderByDescending(c => c.Total).ToList();

        var days = rows.GroupBy(r => r.EntryDate)
            .Select(g => new DayTotalDto(DateOnly.FromDateTime(g.Key),
                g.Where(r => r.EntryType == 0).Sum(r => r.Total),
                g.Where(r => r.EntryType == 1).Sum(r => r.Total)))
            .OrderBy(d => d.Date).ToList();

        return new ReportDto(home,
            rows.Where(r => r.EntryType == 0).Sum(r => r.Total),
            rows.Where(r => r.EntryType == 1).Sum(r => r.Total),
            ByCategory(0), ByCategory(1), days,
            members.Select(m => new NameTotalDto(names.GetValueOrDefault(m.UserId, ""), m.Total)).OrderByDescending(m => m.Total).ToList(),
            payees, tags, adjustments);
    }
}
