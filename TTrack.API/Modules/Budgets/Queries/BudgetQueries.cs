using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Budgets.Dtos;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;

namespace TTrack.API.Modules.Budgets.Queries;

public sealed class BudgetQueries(AppDbContext db, ICurrentMember current) : IBudgetQueries
{
    private sealed record Row(DateTime EntryDate, int CategoryId, decimal Total);

    public async Task<IReadOnlyList<DaySpend>> SpendingAsync(DateOnly from, DateOnly to, BudgetScope scope, string currency, CancellationToken ct)
    {
        var p = new DynamicParameters();
        p.Add("HouseholdId", current.RequireHouseholdId());
        p.Add("UserId", current.RequireUserId(), DbType.String, size: 450);
        // Personal = accounts I own. Household = Shared accounts only, so it reads the same for every member.
        p.Add("Scope", scope == BudgetScope.Personal ? 1 : 0);
        p.Add("SharedOnly", scope == BudgetScope.Household);
        p.Add("From", from.ToDateTime(TimeOnly.MinValue), DbType.Date);
        p.Add("To", to.ToDateTime(TimeOnly.MinValue), DbType.Date);
        p.Add("Currency", currency, DbType.StringFixedLength, size: 3);

        // EntryType 1 is expense; the ledger signs it negative. Shared accounts have Visibility 0.
        var rows = await db.Database.GetDbConnection().QueryAsync<Row>(new CommandDefinition("""
            SELECT l.EntryDate, l.CategoryId, -SUM(l.SignedAmount) AS Total
            FROM money.VisibleLedger(@HouseholdId, @UserId, @Scope) l
            INNER JOIN money.Account a ON a.Id = l.AccountId
            WHERE l.EntryType = 1 AND l.CategoryId IS NOT NULL AND l.Currency = @Currency
              AND l.EntryDate >= @From AND l.EntryDate <= @To
              AND (@SharedOnly = 0 OR a.Visibility = 0)
            GROUP BY l.EntryDate, l.CategoryId
            """, p, cancellationToken: ct));
        return rows.Select(r => new DaySpend(DateOnly.FromDateTime(r.EntryDate), r.CategoryId, r.Total)).ToList();
    }
}
