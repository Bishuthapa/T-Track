namespace TTrack.API.Modules.Reports.Dtos;

/// <summary>Income or expense under one category (subcategories are separate rows; the screen rolls them up).</summary>
public sealed record CategoryTotalDto(int CategoryId, decimal Total);

public sealed record DayTotalDto(DateOnly Date, decimal Income, decimal Expense);

/// <summary>
/// Home currency only, like the transaction list's sums. Transfers and balance corrections are neither income nor
/// expense (REPORTS-AND-DASHBOARD D3).
/// </summary>
public sealed record ReportDto(
    string Currency,
    decimal Income,
    decimal Expense,
    IReadOnlyList<CategoryTotalDto> IncomeByCategory,
    IReadOnlyList<CategoryTotalDto> ExpenseByCategory,
    IReadOnlyList<DayTotalDto> Days);
