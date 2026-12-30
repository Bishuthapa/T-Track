# Accounts (wallets)

**Status:** built 2026-12-29 (Phase 1); statement for any dates added 2026-12-30 (Phase 2), on `feature/integration`. Code: `TTrack.API/Modules/Accounts/`, `Database/Views/`; screens: `AccountsView.vue`, `AccountView.vue`, `AccountDialog.vue`. Tests: `Integration/Money/AccountTests.cs`, `LedgerTests.cs`, `PrivateMoneyTests.cs`.

An account is anywhere money sits: cash in pocket, a bank account, an eSewa/Khalti wallet, a credit card. Its balance is always computed from its transactions.

## Decisions (owner, 2026-12-29)

| # | Decision |
|---|---|
| D1 | Types: Cash, Bank, DigitalWallet, CreditCard, Loan, Other. Type only changes icon, sign in net worth (CreditCard/Loan count negative when the balance is owed) and default sort. |
| D2 | Opening balance + opening date set at creation. Transactions before the opening date are rejected. |
| D3 | Currency per account, default = home currency. Changing currency is not allowed once the account has transactions. |
| D4 | Archive, never delete, once it has transactions. Archived accounts are hidden from pickers and shown in reports. |
| D5 | Archiving needs balance = 0 (or a confirm that creates an Adjustment to zero). |
| D6 | **Shared or Private** (owner decision Q1, 2026-11-25). Every account has an `OwnerUserId`. Shared: every household member sees it and can record on it. Private: only the owner sees it, its transactions and its balance. **A new account always starts Private** (owner, 2026-12-29) — sharing is a deliberate choice in the form. |
| D7 | Changing Private → Shared reveals its whole history; the screen warns before saving. Shared → Private only by its owner and only if no other member has recorded on it. |
| D8 | Net worth: **Household** = all Shared accounts + my Private ones; **Just me** = accounts I own. Money lent counts as a receivable when the household setting `IncludeLoansInNetWorth` is on (default on — decision Q5). |
| D3a | Per-account currency confirmed (decision Q7). Net worth in v1 sums only home-currency accounts and lists foreign-currency balances separately (no FX). |
| D9 | **Who manages a Shared account:** the person who owns the account or the household Owner can rename, edit or archive it. Only the account's own owner can change Shared/Private. Other members record on it but get 403 on its settings. |
| D10 | Opening balance and date can be corrected later (they are inputs, not a derived balance). The date can't be moved past the first recorded entry. A debt (credit card, loan) is a **negative** balance; the form asks "How much do you owe?" and stores the minus. |
| D11 | An account with no entries at all can be deleted (soft); with entries it can only be archived. Entries touching an archived account can't be added, changed, deleted or restored — unarchive first. |

## Data
`money.Account` — see [DATA-MODEL.md](../architecture/DATA-MODEL.md#moneyaccount).

## API (`/api/v1/accounts`)
| Method | Path | Notes |
|---|---|---|
| GET | `/accounts?includeArchived=` | with `currentBalance` |
| GET | `/accounts/{id}` | this month in/out, and `canDelete` (false once it ever had an entry, deleted ones included) |
| GET | `/accounts/{id}/ledger?from&to&page` | running balance per row |
| GET | `/accounts/{id}/balance?asOf=` | |
| POST | `/accounts` | |
| PUT | `/accounts/{id}` | same fields as create; Private → Shared needs `confirmShare: true` (400 on `confirmShare` otherwise, with the number of entries it reveals) |
| POST | `/accounts/{id}/archive` / `/unarchive` | archive body `{ adjustToZero }`; 400 on `balance` when not zero and not asked to adjust |
| DELETE | `/accounts/{id}` | only when it never had an entry |
| GET | `/accounts/net-worth?scope=&asOf=` | scope Household / Me |

## Screens
- **Accounts list:** grouped by type, balance per account, net worth at top, archived toggle.
- **Account form:** dialog.
- **Account view:** header (balance, this-month in/out), ledger table with running balance, quick-add pre-filled with this account.

## Rules
- Name unique per person among active accounts, checked separately for Shared and Private in the database: when the household owner renames a member's Shared account, a Private one with that name must not cause an error, because the error would reveal it.
- Running balance is computed by a window function over `vLedger` (`SUM(...) OVER (ORDER BY Date, Id)`), not in C# loops.

## Tests
Member B gets 404 on member A's Private account, its ledger and its balance; Owner too. Private→Shared warning flag returned by API. Balance = opening + movements (Bogus ledger, 1,000 rows); transfer between two accounts leaves net worth unchanged; archived account still appears in a report for its old dates; cannot change currency with transactions.

## Not done / follow-ups
Drag-to-reorder and custom colour/icon (accounts sort by type, then name). Loans in net worth arrive with Phase 5.
Credit-card statement cycle and due date (Later). Bank reconciliation (tick-off against statement) — Phase 6 candidate.
