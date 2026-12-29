using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Transactions.Dtos;

/// <summary>Create and update. Fields that don't belong to the type are ignored, so switching type in a form is safe.</summary>
/// <param name="ToAmount">Transfer between different currencies only: what arrived.</param>
/// <param name="FeeAmount">Transfer only: fee taken from the from-account.</param>
/// <param name="ClientRequestId">Create only. Sending the same id again returns the first entry instead of adding another.</param>
public sealed record SaveTransactionRequest(
    TransactionType Type,
    DateOnly Date,
    decimal Amount,
    int AccountId,
    int? ToAccountId = null,
    decimal? ToAmount = null,
    int? CategoryId = null,
    string? Payee = null,
    string? Note = null,
    AdjustmentDirection? AdjustmentDirection = null,
    decimal? FeeAmount = null,
    Guid? ClientRequestId = null,
    IReadOnlyList<string>? Tags = null);

/// <summary>
/// One entry as the caller may see it. When <paramref name="IsPartlyHidden"/>, one side is another member's Private
/// account: that side's id/name is null, and the note is withheld (TRANSACTIONS D9).
/// </summary>
public sealed record TransactionDto(
    int Id,
    TransactionType Type,
    DateOnly Date,
    decimal Amount,
    string Currency,
    int? AccountId,
    string? AccountName,
    int? ToAccountId,
    string? ToAccountName,
    decimal? ToAmount,
    string? ToCurrency,
    int? CategoryId,
    string? CategoryName,
    string? Payee,
    string? Note,
    AdjustmentDirection? AdjustmentDirection,
    decimal? FeeAmount,
    int? FeeForTransactionId,
    string AddedBy,
    bool IsPartlyHidden,
    bool CanEdit,
    IReadOnlyList<string> Tags);

public sealed record TransactionListDto(IReadOnlyList<TransactionDto> Items, int Total, decimal SumIncome, decimal SumExpense, string Currency);

/// <param name="Scope">Me = only entries touching an account I own.</param>
public sealed record TransactionFilter(
    DateOnly? From = null,
    DateOnly? To = null,
    int? AccountId = null,
    int? CategoryId = null,
    TransactionType? Type = null,
    string? Q = null,
    ReportScope Scope = ReportScope.Household,
    bool NetWorthOnly = false,
    int Page = 1,
    int PageSize = 50,
    string? Tag = null);

public sealed record PayeeSuggestionDto(string Name, TransactionType Type, int? CategoryId);
