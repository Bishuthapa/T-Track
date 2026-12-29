# T-Track

Personal money tracker. Accounts and wallets (cash, bank, eSewa, Khalti, cards), income and expenses, transfers, budgets, recurring bills, money lent and borrowed, savings goals, and reports — with AD/BS dates and NPR first.

**Stack:** .NET 10 Web API · EF Core + Dapper · SQL Server · Vue 3 + Vite + PrimeVue 4 + Pinia · Hangfire · Serilog · xunit / Vitest / Playwright · Capacitor (mobile).

- Build plan: [docs/architecture/BUILD-PLAN.md](docs/architecture/BUILD-PLAN.md)
- Project reference (read first): [CLAUDE.md](CLAUDE.md)
- All docs: [docs/README.md](docs/README.md)

Status: **Phase 1 built** — accounts with live balances, income, expenses, transfers, net worth, on top of sign-in and a shared household. Categories you can edit and reports come next (Phase 2).

```powershell
cd TTrack.API; dotnet run
```

```powershell
cd TTrack.Frontend; npm install; npm run dev
```

Then open http://localhost:5173. The first person to register creates the household.
