using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Transactions.Entities;

/// <summary>The numbers are stored and used by <c>money.vLedger</c> — never renumber them.</summary>
public enum TransactionType
{
    Income = 0,
    Expense = 1,
    Transfer = 2,
    Adjustment = 3,
}

/// <summary>Stored and used by <c>money.vLedger</c> — never renumber.</summary>
public enum AdjustmentDirection
{
    Increase = 0,
    Decrease = 1,
}

/// <summary>
/// One entry. <see cref="Amount"/> is always positive; <see cref="Type"/> decides the direction. A transfer is ONE row
/// (CONVENTIONS Rule 4): <see cref="AccountId"/> is "from", <see cref="ToAccountId"/> is "to".
/// </summary>
public class Transaction : HouseholdEntity
{
    public TransactionType Type { get; set; }

    /// <summary>AD calendar day (CONVENTIONS Rule 6).</summary>
    public DateOnly Date { get; set; }

    /// <summary>In the currency of <see cref="AccountId"/>.</summary>
    public decimal Amount { get; set; }

    public int AccountId { get; set; }
    public int? ToAccountId { get; set; }

    /// <summary>What arrived, in the to-account's currency. Only when the two currencies differ.</summary>
    public decimal? ToAmount { get; set; }

    public AdjustmentDirection? AdjustmentDirection { get; set; }
    public int? CategoryId { get; set; }
    public string? Payee { get; set; }
    public string? Note { get; set; }

    /// <summary>Set on the fee row of a transfer: the transfer it belongs to (TRANSACTIONS D11).</summary>
    public int? FeeForTransactionId { get; set; }

    /// <summary>Client-made id so a retried "add" doesn't record the money twice.</summary>
    public Guid? ClientRequestId { get; set; }
}
