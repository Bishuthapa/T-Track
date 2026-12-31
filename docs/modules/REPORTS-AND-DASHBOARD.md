# Reports & Dashboard

**Status:** first part built (Phase 2, 2026-12-30): `GET /reports?from=&to=&scope=` returns totals by category and by day in the home currency; the Reports page shows the month summary, category breakdown with change, and 12 months; the dashboard shows the top 5 expense categories. Read through `money.VisibleLedger`. Added the same day: spending by tag and by member and top payees (same call), `GET /reports/net-worth?date=…` for the 12-month trend, and a date-range statement on the account page. The dashboard now has the saved figure, the doughnut (top 5 and everything else), daily spending against last month, and account balances. Finished 2026-12-30: the net worth change since last month (opening balances of accounts opened since are not counted as a gain), the 10 latest entries, and "This budget month" on the Reports page. That choice appears only when the household's budget month starts on a salary day: AD and BS months already have choices of their own. The app works out its dates, as it does for every other period (D2).

## Decisions (owner, pending)

| # | Decision |
|---|---|
| D1 | All reports read through Dapper over `money.vLedger` / `money.vMonthlyCategory`. No report logic in EF. |
| D2 | Every report takes a period: AD month, BS month, custom range, or "budget month" (per `HouseholdSettings.BudgetMonthMode`). The app turns it into an AD `[from, to]` range and sends that (changed 2026-12-30: first written as the server's job). |
| D3 | Transfers never count as income or expense. Adjustments are shown separately. |
| D4 | Every chart has its numbers in text or a table beside it (accessibility + export). The dashboard's two charts are drawn as SVG by the app; chart.js is added only when a chart needs more than that (changed 2026-12-30). |
| D5 | **Scope switch** on every report and the dashboard: **Household** (Shared accounts + my Private) or **Just me** (accounts I own). Default from `UserSettings.DefaultReportScope`. All queries go through `money.VisibleLedger` (CONVENTIONS Rule 2). |
| D7 | The dashboard's month figures leave out accounts that don't count in net worth, so all figures side by side are about the same accounts (2026-12-29). They follow the calendar on a page left open past midnight. |
| D6 | New report **Spending by member**: Shared-account spending grouped by "added by". Never includes Private rows. |

## Dashboard widgets
1. Net worth (+ change vs last month)
2. This month: income, expense, saved, savings rate
3. Top expense categories (doughnut, top 5 + "other")
4. Daily spend this month (line, with last month dashed)
5. Account balances (list)
6. Recent transactions (10)
7. *(Phase 3)* Budget left · *(Phase 4)* Bills due · *(Phase 5)* Owed to me / I owe · Goals progress

## Reports
| Report | Shows |
|---|---|
| Monthly summary | income, expense, net, savings rate; per category |
| Category breakdown | per category with parent roll-up, % of total, change vs previous period |
| Cash flow | 12 months income vs expense bars + net line |
| Account statement | ledger for one account and range with opening/closing |
| Net worth trend | month-end net worth, 12–24 months |
| Tag report | totals per tag |
| Payee report | top payees |

## API (`/api/v1/reports`, `/api/v1/dashboard`)
`GET /dashboard?asOf=` (one call, all widgets); `GET /reports/{name}?period=...`.

## Tests
Each report: totals equal the transaction-list totals for the same filter; household + private-account isolation (`FamilyFixture`, TESTING.md); BS month boundary test; transfer excluded from income/expense.
