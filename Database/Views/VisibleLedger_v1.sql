-- The ONLY way application SQL reads the ledger (CONVENTIONS Rule 2): one household, minus other members' Private
-- accounts. Scope 0 = Household (Shared accounts + my Private ones), 1 = Me (accounts I own).
-- Applied by a migration. NEVER edit this file once merged; add VisibleLedger_v2.sql and a new migration.
CREATE FUNCTION money.VisibleLedger (@HouseholdId int, @UserId nvarchar(450), @Scope int)
RETURNS TABLE
AS
RETURN
    SELECT l.TransactionId, l.AccountId, l.EntryDate, l.EntryType, l.CategoryId, l.CreatedByUserId, l.SignedAmount, l.Currency
    FROM money.vLedger l
    WHERE l.HouseholdId = @HouseholdId
      AND (l.Visibility = 0 OR l.OwnerUserId = @UserId)
      AND (@Scope = 0 OR l.OwnerUserId = @UserId)
