# T-Track — Project Reference

Personal money tracker: where my money is, where it went, and whether I am on plan. Built on the same stack and the same documentation process as BISage (`bisage-new`).

## New to this project? Start here

1. [docs/architecture/BUILD-PLAN.md](docs/architecture/BUILD-PLAN.md) — the phased plan. What we build, in what order, and when a phase counts as done.
2. [docs/architecture/CONVENTIONS.md](docs/architecture/CONVENTIONS.md) — non-negotiable rules. Every PR is reviewed against them.
3. [docs/architecture/MODULE-STATUS.md](docs/architecture/MODULE-STATUS.md) — the live state of every module.
4. [docs/architecture/TECH-STACK.md](docs/architecture/TECH-STACK.md) — every runtime and package, pinned.
5. [docs/README.md](docs/README.md) — index of every doc.

## Project identity

| | |
|---|---|
| Name | T-Track |
| Purpose | Track personal money: accounts, income, expenses, transfers, budgets, recurring bills, money lent/borrowed, savings goals |
| Users | **Family.** One household, several members. Each account is Shared (all members) or Private (its owner only). Every row is scoped by `HouseholdId` |
| Home currency | NPR (each account may hold another currency) |
| Calendar | Stored in AD, shown in AD or BS (Bikram Sambat) per user setting |
| Time zone | `Asia/Kathmandu` default, per-user setting |

## Solution layout (target)

```
T-Track/
├── CLAUDE.md                  ← this file
├── README.md
├── TTrack.slnx
├── TTrack.API/                ← ASP.NET Core (.NET 10) Web API
├── TTrack.API.Tests/          ← xunit integration + unit tests
├── TTrack.Frontend/           ← Vue 3 + Vite + PrimeVue 4 + Pinia
├── TTrack.Mobile/             ← (Phase 7) Vue 3 + Capacitor 8 quick-add app
├── TTrack.NepaliCalendar/     ← AD ⇄ BS conversion (own code)
├── Database/                  ← seed data, SQL views used by reports
├── e2e/                       ← Playwright
└── docs/                      ← all engineering docs (see docs/README.md)
```

## Local dev environment

```bash
# API (migrates TTrack_Dev on start in Development)
cd TTrack.API && dotnet run                     # https://localhost:7180 + http://localhost:5180, Scalar UI at /scalar/v1
# Frontend (proxies /api to http://localhost:5180 — same origin, no CORS)
cd TTrack.Frontend && npm install && npm run dev # http://localhost:5173
# Tests
dotnet test TTrack.slnx                         # LocalDB TTrack_Test / TTrack_Test_Filters, or set TTRACK_TEST_SQL
cd TTrack.Frontend && npm run test:run && npm run typecheck
# Build the frontend into the API (production shape: one origin, one process)
cd TTrack.Frontend && npm run build:api          # -> TTrack.API/wwwroot (git-ignored)
```

Database: SQL Server LocalDB (`(localdb)\MSSQLLocalDB`, database `TTrack_Dev`) for dev; see [docs/database/DB-MIGRATIONS.md](docs/database/DB-MIGRATIONS.md). The JWT signing key is random per run in Development unless you set `dotnet user-secrets set Jwt:SigningKey <32+ chars>` in `TTrack.API`.

Once per clone: `git config core.hooksPath .githooks` (blocks direct pushes to `develop`/`staging`/`main`).

### Where things are

| Need | Look in |
|---|---|
| Current member, household filters, write-once rules | `TTrack.API/Platform/Household/ICurrentMember.cs`, `Platform/Data/AppDbContext.cs` |
| Base class for every household row | `Platform/Data/HouseholdEntity.cs` (+ `IVisibleEntity` for Shared/Private) |
| Errors → ProblemDetails, FluentValidation filter | `Platform/Errors/` |
| Auth (register, login, refresh rotation) | `Platform/Auth/AuthService.cs` |
| Household, members, invites, settings | `Platform/Household/HouseholdService.cs` |
| Balances, running balance (Dapper over the ledger) | `Modules/Accounts/Queries/LedgerQueries.cs`, `Database/Views/*_v1.sql` (never edit an applied file) |
| Recording money: rules, fees, undo, safe retries | `Modules/Transactions/Services/TransactionService.cs` |
| Making changes to an account and its entries take turns | `Platform/Data/RowLocks.cs` — lock first, then read, then check, then save |
| Hiding someone's private side — the only way an entry leaves the API | `Modules/Transactions/Services/TransactionMapper.cs` |
| Entry form, shared money state | `TTrack.Frontend/src/components/EntryDialog.vue`, `stores/money.ts` (`revision` = reload) |
| Test family (Owner + Member), API fixture | `TTrack.API.Tests/Infrastructure/` |
| Frontend API client (one shared refresh) | `TTrack.Frontend/src/api/client.ts` |
| Form errors + per-form spinner | `TTrack.Frontend/src/composables/useForm.ts` |
| AD/BS dates | `TTrack.NepaliCalendar/BikramSambat.cs`, `TTrack.Frontend/src/utils/bikramSambat.ts`, `components/DualDate.vue` |
| Home-PC deploy, backup, restore | `scripts/deploy.ps1`, `backup.ps1`, `restore.ps1`, [docs/operations/HOME-SETUP.md](docs/operations/HOME-SETUP.md) |

## Commit Convention

**Source of truth:** [docs/operations/COMMIT-CONVENTION.md](docs/operations/COMMIT-CONVENTION.md).

**Format:** `TYPE(Module): Clear user-friendly summary`

Types: `NEW`, `FEAT`, `IMP`, `FIX`, `PERF`, `SEC` (release-note types) · `REF`, `DOC`, `TEST`, `CHORE` (internal).

Modules: `Auth`, `Household`, `Accounts`, `Transactions`, `Categories`, `Budgets`, `Recurring`, `Loans`, `Goals`, `Reports`, `Dashboard`, `Import`, `Export`, `Settings`, `Mobile`, `Platform`, `UI`.

**Golden rule:** if it cannot appear in a release note, rewrite the message.

## Branches

Same system as BISage — full rules in [docs/operations/BRANCHING.md](docs/operations/BRANCHING.md):

`feature/*` · `fix/*` · `chore/*` · `doc/*` · `claude/*` → **`feature/integration`** → (review round, LEAN or FULL) → **`develop`** → **`staging`** (UAT) → **`main`** (production, tagged `vX.Y.Z`). `hotfix/*` off `main`, merged back down.

Never commit directly to `develop`, `staging` or `main`. Start new work from `feature/integration`.

## Current phase

**Phase 1 — Accounts & Transactions: built and on `main` (PR #12, 2026-12-29)**, with fixes from a check before the first home install following. Phase 0 is on `main`; the staging tier is installed on the home PC (2026-12-29), and its one open exit criterion is an owner step: reaching it over Tailscale ([HOME-SETUP.md](docs/operations/HOME-SETUP.md)). **Phase 2 — Categories, Dashboard & Reports:** on `main` (2026-12-30); its last pieces (tag rename and delete, category colour, icon and order, budget month, net worth change) are reviewed and on `feature/integration`, not yet on `develop`. **Phase 3 — Budgets:** built and reviewed on `feature/budgets`, not yet merged. **Phase 7 — phone app:** started early (sign-in, balances, quick-add), same place. See [BUILD-PLAN.md](docs/architecture/BUILD-PLAN.md#phase-2--categories-dashboard--reports).

## Module status tracking

Every merge that changes what a module can do adds a dated line at the top of [MODULE-STATUS.md](docs/architecture/MODULE-STATUS.md) and flips the module's row. A module doc's **Status** line must match.

## Hard rules (summary — full text in CONVENTIONS.md)

1. Money is `decimal(19,4)` in the database, rounded to 2 places **once, on the server**. Never `float`/`double`, never JS arithmetic on money for anything that is saved.
2. Every row has `HouseholdId` (write-once) and every query filters by the signed-in member's household **and** hides other members' Private accounts and everything recorded on them.
3. Balances are **derived** from transactions (opening balance + movements), never typed in.
4. A transfer is one record with a from-account and a to-account, never two unlinked rows.
5. Soft delete (`IsDeleted`) for anything money touches; history is kept.
6. Dates saved as AD `date`; BS is display-only.
7. Writes go through EF Core services; reports read through Dapper over SQL views.
8. Every new module gets a design doc in `docs/modules/` **before** code.
