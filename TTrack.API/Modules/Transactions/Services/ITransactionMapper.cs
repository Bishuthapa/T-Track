using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;

namespace TTrack.API.Modules.Transactions.Services;

public interface ITransactionMapper
{
    /// <summary>
    /// The ONLY way an entry leaves the API. Hides the private side of transfers (TRANSACTIONS D9), so no caller can
    /// forget to. Keeps the input order. Leaves out entries that touch no account the caller can see.
    /// </summary>
    Task<IReadOnlyList<TransactionDto>> ToDtosAsync(IReadOnlyCollection<Transaction> entries, CancellationToken ct);
}
