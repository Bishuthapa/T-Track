using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Accounts.Queries;

public sealed class LedgerQueries(AppDbContext db, ICurrentMember current) : ILedgerQueries
{
    private const string Ledger = "money.VisibleLedger(@HouseholdId, @UserId, @Scope)";

    public async Task<IReadOnlyDictionary<int, decimal>> MovementsAsync(ReportScope scope, DateOnly? asOf, CancellationToken ct)
    {
        var p = Parameters(scope);
        AddDate(p, "AsOf", asOf);
        var rows = await QueryAsync<(int AccountId, decimal Total)>($"""
            SELECT AccountId, SUM(SignedAmount) AS Total
            FROM {Ledger}
            WHERE @AsOf IS NULL OR EntryDate <= @AsOf
            GROUP BY AccountId
            """, p, ct);
        return rows.ToDictionary(r => r.AccountId, r => r.Total);
    }

    public async Task<(IReadOnlyList<LedgerRow> Rows, int Total)> PageAsync(
        int accountId, decimal openingBalance, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct)
    {
        var p = Parameters(ReportScope.Household);
        p.Add("AccountId", accountId);
        p.Add("Opening", openingBalance, DbType.Decimal, precision: 19, scale: 4);
        AddDate(p, "From", from);
        AddDate(p, "To", to);
        p.Add("Skip", (page - 1) * pageSize);
        p.Add("Take", pageSize);

        // The running balance is computed over the WHOLE account first; the date filter and paging only pick rows from it.
        var rows = (await QueryAsync<LedgerRow>($"""
            WITH Movement AS (
                SELECT TransactionId, EntryDate, SignedAmount,
                       @Opening + SUM(SignedAmount) OVER (ORDER BY EntryDate, TransactionId ROWS UNBOUNDED PRECEDING) AS Balance
                FROM {Ledger}
                WHERE AccountId = @AccountId
            )
            SELECT TransactionId, SignedAmount, CAST(Balance AS decimal(19, 4)) AS Balance
            FROM Movement
            WHERE (@From IS NULL OR EntryDate >= @From) AND (@To IS NULL OR EntryDate <= @To)
            ORDER BY EntryDate DESC, TransactionId DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
            """, p, ct)).ToList();
        var total = (await QueryAsync<int>($"""
            SELECT COUNT(*) FROM {Ledger}
            WHERE AccountId = @AccountId AND (@From IS NULL OR EntryDate >= @From) AND (@To IS NULL OR EntryDate <= @To)
            """, p, ct)).Single();
        return (rows, total);
    }

    public async Task<MoneyInOut> InOutAsync(int accountId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var p = Parameters(ReportScope.Household);
        p.Add("AccountId", accountId);
        AddDate(p, "From", from);
        AddDate(p, "To", to);
        var (moneyIn, moneyOut) = (await QueryAsync<(decimal, decimal)>($"""
            SELECT COALESCE(SUM(CASE WHEN SignedAmount > 0 THEN SignedAmount END), 0) AS MoneyIn,
                   COALESCE(SUM(CASE WHEN SignedAmount < 0 THEN -SignedAmount END), 0) AS MoneyOut
            FROM {Ledger}
            WHERE AccountId = @AccountId AND EntryDate >= @From AND EntryDate <= @To
            """, p, ct)).Single();
        return new MoneyInOut(moneyIn, moneyOut);
    }

    private DynamicParameters Parameters(ReportScope scope)
    {
        var p = new DynamicParameters();
        p.Add("HouseholdId", current.RequireHouseholdId());
        p.Add("UserId", current.RequireUserId(), DbType.String, size: 450);
        p.Add("Scope", (int)scope);
        return p;
    }

    private static void AddDate(DynamicParameters p, string name, DateOnly? value) =>
        p.Add(name, value?.ToDateTime(TimeOnly.MinValue), DbType.Date);

    private Task<IEnumerable<T>> QueryAsync<T>(string sql, DynamicParameters p, CancellationToken ct) =>
        db.Database.GetDbConnection().QueryAsync<T>(new CommandDefinition(
            sql, p, db.Database.CurrentTransaction?.GetDbTransaction(), cancellationToken: ct));
}
