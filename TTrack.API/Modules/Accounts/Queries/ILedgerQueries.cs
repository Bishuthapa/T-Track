using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Accounts.Queries;

public sealed record LedgerRow(int TransactionId, decimal SignedAmount, decimal Balance);

public sealed record MoneyInOut(decimal In, decimal Out);

/// <summary>Dapper reads over <c>money.VisibleLedger</c> — the only place balances are computed.</summary>
public interface ILedgerQueries
{
    /// <summary>Σ movements per visible account up to and including <paramref name="asOf"/> (null = all). Opening balances are not included.</summary>
    Task<IReadOnlyDictionary<int, decimal>> MovementsAsync(ReportScope scope, DateOnly? asOf, CancellationToken ct);

    /// <summary>One page, newest first, each row with the balance right after it.</summary>
    Task<(IReadOnlyList<LedgerRow> Rows, int Total)> PageAsync(
        int accountId, decimal openingBalance, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);

    Task<MoneyInOut> InOutAsync(int accountId, DateOnly from, DateOnly to, CancellationToken ct);
}
