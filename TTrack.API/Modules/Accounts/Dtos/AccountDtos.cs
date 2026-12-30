using TTrack.API.Modules.Accounts.Entities;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Accounts.Dtos;

/// <summary>Create and update. A debt is a negative opening balance.</summary>
/// <param name="ConfirmShare">Must be true to turn a Private account with entries into a Shared one (ACCOUNTS D7).</param>
public sealed record SaveAccountRequest(
    string Name,
    AccountType Type,
    string? Institution,
    string Currency,
    decimal OpeningBalance,
    DateOnly OpeningDate,
    bool IncludeInNetWorth = true,
    Visibility Visibility = Visibility.Private,
    bool ConfirmShare = false);

public sealed record ArchiveAccountRequest(bool AdjustToZero);

public sealed record AccountDto(
    int Id,
    string Name,
    AccountType Type,
    string? Institution,
    string Currency,
    decimal OpeningBalance,
    DateOnly OpeningDate,
    bool IncludeInNetWorth,
    bool IsArchived,
    Visibility Visibility,
    string OwnerName,
    bool IsMine,
    bool CanManage,
    decimal Balance);

/// <param name="CanDelete">I may, and it never had an entry (deleted ones count: they can be restored). Otherwise it can only be archived.</param>
public sealed record AccountDetailDto(AccountDto Account, decimal MonthIn, decimal MonthOut, bool CanDelete);

public sealed record BalanceDto(decimal Balance, string Currency, DateOnly? AsOf);

public sealed record CurrencyTotalDto(string Currency, decimal Total);

/// <param name="Total">Home-currency accounts only. Other currencies are listed, never converted (ACCOUNTS D3a).</param>
/// <param name="OpenedSince">Opening balances in <paramref name="Total"/>'s currency of accounts opened after the asked date.
/// A change over time must leave them out: that money was not gained, only written down.</param>
public sealed record NetWorthDto(string Currency, decimal Total, decimal Owned, decimal Owed, IReadOnlyList<CurrencyTotalDto> OtherCurrencies, decimal OpenedSince);

/// <param name="SignedAmount">Effect on this account: positive in, negative out.</param>
/// <param name="Balance">Balance right after this entry.</param>
public sealed record LedgerEntryDto(TransactionDto Entry, decimal SignedAmount, decimal Balance);
