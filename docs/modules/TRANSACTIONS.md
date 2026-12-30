# Transactions

**Status:** built 2026-12-29 (Phase 1); tags added 2026-12-30 (Phase 2), on `feature/integration`. The heart of T-Track. Code: `TTrack.API/Modules/Transactions/`; screens: `TransactionsView.vue`, `EntryDialog.vue`, `EntryList.vue`. Tests: `Integration/Money/TransactionTests.cs`, `LedgerTests.cs`, `PrivateMoneyTests.cs`.

## Decisions (owner, 2026-12-29)

| # | Decision |
|---|---|
| D1 | Four types: **Income**, **Expense**, **Transfer**, **Adjustment** (balance correction, signed via `AdjustmentDirection`). |
| D2 | Amount always > 0; type decides direction. |
| D3 | Transfer = one row with `AccountId` (from) + `ToAccountId` (to). Optional transfer fee creates a second linked Expense row on the from-account (category "Bank & wallet fees"). |
| D4 | Date: any date ≥ account opening date and ≤ user-today + 1 day. Future dates belong to Recurring. |
| D5 | Category required for Income/Expense, must match the kind (an Expense can't use an Income category). |
| D6 | Payee optional, free text on the entry (income/expense only). **No shared payee table:** suggestions and the remembered category come only from entries the person can see, so a name typed on a Private account never shows up in someone else's autocomplete. |
| D7 | Delete = soft delete with a 10-second undo toast. |
| D8 | **Family mode.** Any member can add, edit or delete transactions on a Shared account; each row shows "added by". Rows on a Private account exist only for its owner. A transfer between a Private and a Shared account appears to others on the Shared side only, with the other side labelled "Private account". |
| D9 | **What others see of a private move** (owner, 2026-12-29): date, amount on the visible side, who added it. Never the note, the private account or its currency. **A fee is shown when a Shared account paid it** (corrected 2026-12-29): that money left the Shared account, so hiding it would leave a balance that doesn't add up. A fee paid by the private account stays hidden with it. Text search skips such entries, and filtering by an account you can't see is 404 — both would otherwise leak what is hidden. |
| D10 | An entry can be changed, deleted or restored only by someone who can see **every** account it touches (else 403): changing a private move would change a balance they can't see. |
| D11 | The fee row belongs to its transfer: created, changed, deleted and restored with it. It can't be edited on its own. |

## Data
`money.Transactions` — see DATA-MODEL. (Tags arrive with Phase 2.)

## API (`/api/v1/transactions`)
| Method | Path | Notes |
|---|---|---|
| GET | `/transactions?from&to&accountId&categoryId&type&q&scope&netWorthOnly&page&pageSize` | newest first; `{ items, total, sumIncome, sumExpense }`, sums in home currency only; `scope=Me` = entries touching an account I own; `netWorthOnly` = leave out accounts that don't count in net worth |
| GET | `/transactions/{id}` | |
| POST | `/transactions` | `clientRequestId` optional (idempotent) |
| PUT | `/transactions/{id}` | |
| DELETE | `/transactions/{id}` | soft |
| POST | `/transactions/{id}/restore` | undo |
| GET | `/transactions/payees?q=` | suggestions with the last category used |

## Screens
- **Transaction list:** date-grouped rows (date header shows AD + BS), colour by type, filters bar (date range presets: this month / last month / this BS month / custom; account; category; type; search), totals above the list. (Bulk actions: Phase 2.)
- **Quick-add dialog** (global shortcut `N`, and `+` button everywhere): type tabs → amount (autofocus) → account (remembers last) → category (type to find) → date (today) → payee/note → Enter saves, Shift+Enter saves and opens another.

## Rules
- Ownership: `AccountId`, `ToAccountId`, `CategoryId`, tags all belong to the user (Rule 2).
- **Changes take turns per account** (Round 3 review). Adding, changing, deleting or restoring an entry first locks its accounts (`Platform/Data/RowLocks.cs`, always in id order), then checks the rules, then saves; changing an account locks it the same way. So an account can't be archived or made private while an entry is being saved in it. Swapping the same entry at the same moment → 409 "retry".
- **One live fee per transfer**, also enforced by a unique index.
- **Retry protection lasts as long as the open form:** the same content saved again there reuses the request id and is recorded once. Opening the form again gets a new id, because two identical teas are two entries.
- Transfer: `AccountId ≠ ToAccountId`; `ToAmount` required only when currencies differ.
- Editing a transfer into an expense (or back) is allowed; the service clears/sets fields consistently.

## Tests
Validation matrix (each rule above); idempotent create with same `clientRequestId`; list filters return correct totals; editing an old row changes later running balances; soft-deleted rows excluded from balances and reports; restore brings them back.

## Not done / follow-ups
Most-used categories first in the picker. Tags and multi-select bulk actions — Phase 2. Split transaction (one payment, several categories) — Phase 2 candidate. Attachments (receipt photo) — Later.
