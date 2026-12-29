# Deployment

**Decision (owner, 2026-11-25): zero budget.** Everything below is free. See [OPEN-DECISIONS.md](../tasks/OPEN-DECISIONS.md) Q2.

## Stage 1 — Home server on my PC (Phases 0–8)

```
[Family phones / laptops] ── Tailscale (private, encrypted) ──┐
                                                               ▼
                                     My PC (Windows 11)
                                     ├─ TTrack.API  (Windows service or Docker Desktop), Hangfire in-process
                                     ├─ TTrack.Frontend static build served by the API (wwwroot) — one port
                                     └─ SQL Server 2022 Express (free, 10 GB per DB — years of data)
```

| Piece | Free option | Notes |
|---|---|---|
| Database | SQL Server 2022 Express | Runs as a Windows service. (LocalDB stays for tests.) |
| API + frontend | `dotnet publish` → Windows service (`UseWindowsService()`), frontend in `wwwroot` | Docker Desktop optional; not needed |
| Remote access | Tailscale free plan | Each family member installs Tailscale and joins my tailnet; app at `https://<pc-name>.<tailnet>.ts.net` via `tailscale serve` (free HTTPS cert) |
| CI | GitHub Actions (free minutes for private repos) | Build + test only; no auto-deploy to the PC |
| Backups | SQL Express has no Agent → Windows Task Scheduler runs `scripts/backup.ps1` nightly (checked, newest 14 kept) | Copy `.bak` to a USB drive / free Google Drive / OneDrive folder |
| Email reminders | Gmail SMTP with an app password (free) | Optional |

**Known limits**
- Works only while the PC is on. Recurring job catches up missed days on next start (RECURRING D3). Mobile app queues adds offline (MOBILE-APP D4).
- Not reachable by anyone outside the tailnet — good for security.

## Stage 2 — Free 24/7 (optional, later)

Oracle Cloud **Always Free** ARM VM (Ampere A1, up to 4 cores / 24 GB) + Docker + **PostgreSQL** (SQL Server has no ARM64 build). Needs a card for identity check at sign-up; no charge on Always Free resources.
Move cost kept low by CONVENTIONS Rule 13 (portable SQL). Steps: swap `UseSqlServer` → `UseNpgsql`, regenerate migrations, port views, Hangfire → `Hangfire.PostgreSql`, export/import data via the JSON backup (IMPORT-EXPORT D7).

## Tiers on the home PC (match the branches — [BRANCHING.md](BRANCHING.md))

| Tier | Branch | Runs as | Database | Address |
|---|---|---|---|---|
| Dev | `develop` (and work branches) | `dotnet run` + `npm run dev` | `TTrack_Dev` | localhost only |
| UAT | `staging` | Windows service `TTrack-Staging` | `TTrack_Staging` (restored from last prod backup) | `tailscale serve` port 8081 |
| Prod | `main` (tagged) | Windows service `TTrack` | `TTrack` | `https://<pc>.<tailnet>.ts.net` |

First-time install steps: [HOME-SETUP.md](HOME-SETUP.md).

**Database mode:** the script switches on `READ_COMMITTED_SNAPSHOT` (readers don't wait for writers). EF does this for the dev and test databases; a plain `CREATE DATABASE` doesn't, and the account locks could then deadlock with someone reading a balance.

`scripts/deploy.ps1 -Tier staging|prod` (rehearsed end to end on 2026-12-29 with stand-ins for the Windows service and folder rights: install, two failing updates, a good one; the first real run is pending) — runs each service as its own virtual account `NT SERVICE\<name>` with only read/write on its own database; migrations run as the admin user: checks out the tier's branch into its own folder, publishes, applies the idempotent migration script to that tier's DB, restarts that tier's service.

## Update procedure (Stage 1)
Run `scripts/deploy.ps1 -Tier staging|prod` from an Administrator PowerShell. It fetches and builds, then stops the service, backs up, sets the database mode, applies the migrations, starts the service and checks `/health`. **If anything fails after the stop, it puts the previous build and the backup back and starts the old version again**; the failed build stays in `app-failed` with its logs. Don't do these by hand: a skipped step, such as the database mode above, doesn't show until two people use the app at once.

## Backups and restoring

- `scripts/backup.ps1 -Database TTrack` writes a dated file, verifies it, then removes all but the newest 14 nightly ones. It never uses `COMPRESSION`: SQL Server Express refuses it. It exits with an error when it fails, so Task Scheduler shows it.
- `scripts/restore.ps1 -Database <name> -File <backup>` checks the file, asks, stops the service, restores and starts it. It also restores under another name: production's backup into `TTrack_Staging` for UAT, or into a scratch database for the monthly test.
- The deploy copies these scripts to `C:\TTrack\scripts`.

### Going back by hand

As Administrator, for `prod` / `TTrack` (staging: `staging` / `TTrack-Staging` / `TTrack_Staging`). Two cases need it:

- **The update turned Healthy but doesn't work**, for example nobody can save. `/health` only checks that the app runs and reaches its database.
- **The deploy says so**: putting the previous version back failed, or an earlier deploy was cut off.

Everything saved since the backup you go back to disappears from the app. Step 2 keeps a copy of it.

1. `Stop-Service TTrack`. Wait until `TTrack.API.exe` is gone from Task Manager (staging and production use the same name; the path tells them apart).
2. `C:\TTrack\scripts\backup.ps1 -Database TTrack -Label before-going-back`
3. In `C:\TTrack\prod`, put the previous version back: delete `app-failed` if it exists, rename `app` to `app-failed`, then `app-prev` to `app`. **Skip this step if the deploy failed and `app` contains `deployed-ok.txt`**: that is already the version that worked. After an update that turned Healthy, don't skip it: the broken version has that file too.
4. `C:\TTrack\scripts\restore.ps1 -Database TTrack -File <backup>`. If putting back failed, use the backup the deploy named (none named: skip this step, the data wasn't touched). In the other cases the file is named in `app\data-backup.txt`.
5. `Set-Service TTrack -StartupType Automatic` (a deploy switches it off while it works), then `Start-Service TTrack` and open `/health`.

A deploy that was cut off (window closed, power cut) leaves the service switched off. Run the deploy again first; go back by hand only if that fails too.

## Who can read what on the PC

- `C:\TTrack` (app, backups, scripts) opens only for administrators; the service reads its own app folder and writes its logs, and SQL Server writes backups. A folder made in `C:\` is otherwise readable and changeable by every Windows user.
- The sign-in key sits in the service's registry key, which the deploy closes to other users. Anyone who could read it could sign in as any family member.
- Staging and production use different cookie names (`Auth:RefreshCookieName`), because browsers share cookies between ports of one address.

## Post-update checklist
- [ ] `/health` green
- [ ] Sign in works from a phone over Tailscale
- [ ] Dashboard numbers match before-update numbers
- [ ] Hangfire dashboard (owner only) shows `post-recurring` scheduled
- [ ] Last night's backup file exists and is non-empty
