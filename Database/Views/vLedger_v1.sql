-- One row per account movement: the single source of every balance and report (CONVENTIONS Rule 3).
-- A transfer is one stored row and becomes two movements here: out of AccountId, into ToAccountId.
-- Applied by a migration. NEVER edit this file once merged; add vLedger_v2.sql and a new migration.
--
-- Type: 0 Income, 1 Expense, 2 Transfer, 3 Adjustment. AdjustmentDirection: 0 Increase, 1 Decrease.
CREATE VIEW money.vLedger AS
SELECT
    t.Id AS TransactionId,
    t.HouseholdId,
    t.AccountId,
    t.Date AS EntryDate,
    t.Type AS EntryType,
    t.CategoryId,
    t.CreatedByUserId,
    CASE
        WHEN t.Type = 0 THEN t.Amount
        WHEN t.Type = 3 AND t.AdjustmentDirection = 0 THEN t.Amount
        ELSE -t.Amount
    END AS SignedAmount,
    a.Currency,
    a.OwnerUserId,
    a.Visibility
FROM money.Transactions t
INNER JOIN money.Account a ON a.Id = t.AccountId
WHERE t.IsDeleted = 0 AND a.IsDeleted = 0
UNION ALL
SELECT
    t.Id,
    t.HouseholdId,
    t.ToAccountId,
    t.Date,
    t.Type,
    t.CategoryId,
    t.CreatedByUserId,
    COALESCE(t.ToAmount, t.Amount),
    a.Currency,
    a.OwnerUserId,
    a.Visibility
FROM money.Transactions t
INNER JOIN money.Account a ON a.Id = t.ToAccountId
WHERE t.Type = 2 AND t.IsDeleted = 0 AND a.IsDeleted = 0
