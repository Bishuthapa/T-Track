using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Accounts.Entities;

public enum AccountType
{
    Cash = 0,
    Bank = 1,
    DigitalWallet = 2,
    CreditCard = 3,
    Loan = 4,
    Other = 5,
}

/// <summary>
/// Anywhere money sits. There is no balance column on purpose (CONVENTIONS Rule 3): the balance is
/// <see cref="OpeningBalance"/> plus every movement in <c>money.vLedger</c>. Money owed is a negative balance.
/// </summary>
public class Account : HouseholdEntity, IVisibleEntity
{
    public string Name { get; set; } = "";
    public AccountType Type { get; set; }
    public string? Institution { get; set; }
    public string Currency { get; set; } = "NPR";
    public decimal OpeningBalance { get; set; }
    public DateOnly OpeningDate { get; set; }
    public bool IncludeInNetWorth { get; set; } = true;
    public bool IsArchived { get; set; }
    public string OwnerUserId { get; set; } = "";
    public Visibility Visibility { get; set; } = Visibility.Private;
}
