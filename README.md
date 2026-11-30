# T-Track

Personal money tracker. Accounts and wallets (cash, bank, eSewa, Khalti, cards), income and expenses, transfers, budgets, recurring bills, money lent and borrowed, savings goals, and reports — with AD/BS dates and NPR first.

**Stack:** .NET 10 Web API · EF Core + Dapper · SQL Server · Vue 3 + Vite + PrimeVue 4 + Pinia · Hangfire · Serilog · xunit / Vitest / Playwright · Capacitor (mobile).

- Build plan: [docs/architecture/BUILD-PLAN.md](docs/architecture/BUILD-PLAN.md)
- Project reference (read first): [CLAUDE.md](CLAUDE.md)
- All docs: [docs/README.md](docs/README.md)

Status: **Phase 0 built** — sign-in, household with invite codes, members and settings, AD/BS dates. Accounts and transactions come next (Phase 1).

```powershell
cd TTrack.API; dotnet run
```

```powershell
cd TTrack.Frontend; npm install; npm run dev
```

Then open http://localhost:5173. The first person to register creates the household.
