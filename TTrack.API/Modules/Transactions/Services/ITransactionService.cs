using TTrack.API.Modules.Transactions.Dtos;

namespace TTrack.API.Modules.Transactions.Services;

public interface ITransactionService
{
    Task<TransactionListDto> ListAsync(TransactionFilter filter, CancellationToken ct);
    Task<TransactionDto> GetAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<PayeeSuggestionDto>> PayeesAsync(string? q, CancellationToken ct);
    Task<IReadOnlyList<string>> TagsAsync(string? q, CancellationToken ct);

    Task<TransactionDto> CreateAsync(SaveTransactionRequest request, CancellationToken ct);
    Task<TransactionDto> UpdateAsync(int id, SaveTransactionRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<TransactionDto> RestoreAsync(int id, CancellationToken ct);
}
