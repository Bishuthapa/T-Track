# Budgets

**Status:** built (Phase 3, 2026-12-31): household and personal budgets, category limits, overall cap, carry-over, copy from last month, the Budgets page and the dashboard card. Reviewed 2026-12-31; all 12 findings fixed. D2–D5 were built as drafted; the owner has not confirmed them separately.

## Decisions

| # | Decision |
|---|---|
| D1 | One budget per budget-month and scope. Month boundaries from `HouseholdSettings.BudgetMonthMode`: **AD calendar month (default)**, BS month, or from a salary day (owner decision Q6, 2026-11-25). |
| D1a | Two scopes: **Household** (counts spending on Shared accounts; any member can view, Owner edits) and **Personal** (counts what I spend from my own accounts; only I see it). |
| D2 | Lines per expense category (parent or child). A parent line covers all its children's spending; a child cannot also have a line if its parent has one (no double count). |
| D3 | Optional overall cap. |
| D4 | Rollover opt-in per line: unspent (or overspent) carries into next month's limit. |
| D5 | "Copy from last month" creates next month's budget; no auto-create. |
| D6 | (2026-12-31) Only expenses in the home currency count, fees included; transfers and balance corrections don't. |
| D7 | (2026-12-31) Carry-over is opted into on the month that receives it, and follows earlier months for as long as their lines carry too, at most 24. |
| D8 | (2026-12-31) Merging categories moves their limits to the one kept, adding them where both had one. An expense is never counted on two lines: its own category's line wins over the parent's. |
| D9 | (2026-12-31) A budget is found by any day in its month, so changing the budget month setting does not hide what was planned. |

## API (`/api/v1/budgets`)
`GET /budgets/{date}?scope=Household|Personal` (the month containing `date`, with spent and left per line, and unbudgeted spending) · `PUT /budgets/{date}?scope=` (replace cap and lines) · `POST /budgets/{date}/copy-from-previous?scope=`.

## Screens
Budget page: month switcher, overall bar, one row per line (spent / limit / left, bar turns amber at 80%, red at 100%), unbudgeted spending list ("spent on categories without a budget").

## Tests
Spent equals category report for the same period; parent+child conflict rejected; rollover adds the right carry; month-start-day 25 handles Feb.
