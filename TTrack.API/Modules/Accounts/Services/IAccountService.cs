using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Platform;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Accounts.Services;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> ListAsync(bool includeArchived, CancellationToken ct);
    Task<AccountDetailDto> GetAsync(int id, CancellationToken ct);
    Task<Paged<LedgerEntryDto>> LedgerAsync(int id, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);
    Task<BalanceDto> BalanceAsync(int id, DateOnly? asOf, CancellationToken ct);
    Task<NetWorthDto> NetWorthAsync(ReportScope scope, DateOnly? asOf, CancellationToken ct);
    Task<AccountDto> CreateAsync(SaveAccountRequest request, CancellationToken ct);
    Task<AccountDto> UpdateAsync(int id, SaveAccountRequest request, CancellationToken ct);
    Task<AccountDto> ArchiveAsync(int id, bool adjustToZero, CancellationToken ct);
    Task<AccountDto> UnarchiveAsync(int id, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}
