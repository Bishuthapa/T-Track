namespace TTrack.API.Modules.Reports.Dtos;

/// <summary>Income or expense under one category (subcategories are separate rows; the screen rolls them up).</summary>
public sealed record CategoryTotalDto(int CategoryId, decimal Total);

public sealed record DayTotalDto(DateOnly Date, decimal Income, decimal Expense);

public sealed record NameTotalDto(string Name, decimal Total);

/// <summary>Net worth at the end of <paramref name="Date"/>, home currency.</summary>
public sealed record NetWorthPointDto(DateOnly Date, decimal Total);

/// <param name="SharedByMember">Spending from Shared accounts only, by who added it (REPORTS-AND-DASHBOARD D6).</param>
/// <param name="TopPayees">The ten payees spent the most with.</param>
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
    IReadOnlyList<DayTotalDto> Days,
    IReadOnlyList<NameTotalDto> SharedByMember,
    IReadOnlyList<NameTotalDto> TopPayees,
    IReadOnlyList<NameTotalDto> SpendingByTag,
    decimal Adjustments);
