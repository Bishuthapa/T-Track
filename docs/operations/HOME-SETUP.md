# Home PC Setup (one time)

**Status:** written 2026-11-30 with Phase 0. `scripts/deploy.ps1` has been dry-run only; the first real install below has **not** been done yet. Tick the boxes as you go and note anything that differed.

Everything here is free (OPEN-DECISIONS Q2). You do these steps yourself — they install software and create accounts.

## 1. Install the tools

- [ ] **Node.js 24 LTS, version 24.15 or newer** (jsdom in the frontend tests needs ≥ 24.15; this PC had 24.12). nodejs.org → LTS installer.
- [ ] **.NET 10 SDK** (already here: 10.0.401).
- [ ] **dotnet-ef**: `dotnet tool update --global dotnet-ef` (here: 10.0.8 — update so it matches the 10.0.14 runtime).
- [ ] **SQL Server 2022 Express** (free, 10 GB per database). Microsoft's "SQL Server Express" download → *Basic* install. Instance name stays `SQLEXPRESS`. LocalDB (already here) is only for dev and tests.
- [ ] **sqlcmd** — comes with SQL Server; check with `sqlcmd -?`.

## 2. Tailscale (family access, free plan)

- [ ] Install Tailscale on this PC and sign in (creates your tailnet; free plan = 3 users, 100 devices).
- [ ] Admin console → **DNS** → turn on **MagicDNS** and **HTTPS certificates** (needed for `tailscale serve` https).
- [ ] Install Tailscale on each family phone and invite each person to the tailnet (or share the device).

## 3. First deploy

From an **elevated** PowerShell in the repo folder:

```powershell
.\scripts\deploy.ps1 -Tier staging -DryRun
```

```powershell
.\scripts\deploy.ps1 -Tier staging
```

The script creates `C:\TTrack\staging\`, database `TTrack_Staging`, Windows service `TTrack-Staging` (runs as `NT SERVICE\TTrack-Staging`, read/write on its own database only), and a JWT signing key stored in the service's registry environment — never in git.

- [ ] `http://localhost:8081/health` shows `Healthy`.
- [ ] Expose it on the tailnet:

```powershell
tailscale serve --bg --https=8443 http://localhost:8081
```

- [ ] On a phone with Tailscale on: open `https://<pc-name>.<tailnet>.ts.net:8443` → T-Track sign-in page. **This is the last Phase 0 exit criterion.**
- [ ] Logs land in `C:\TTrack\staging\app\logs\ttrack-<date>.log` (the service switches its working folder to the app folder on start). If that folder stays empty, tell Claude.
- [ ] Sign in from two phones at once. Each person has their own sign-in rate limit (the API reads Tailscale's `Tailscale-User-Login` header for requests coming through `tailscale serve`). If someone gets "Too many attempts" after a couple of tries, tell Claude.

When staging looks right, production is the same with `-Tier prod` (port 8080, served on https 443):

```powershell
.\scripts\deploy.ps1 -Tier prod
```

```powershell
tailscale serve --bg --https=443 http://localhost:8080
```

The first person to register on **prod** becomes the household owner — do it yourself before sharing the link.

## 4. Nightly backup (SQL Express has no SQL Agent)

- [ ] After the first **prod** deploy, in an elevated PowerShell (runs daily at 02:00 as you, also when signed out; on battery too; catches up if the PC was off):

```powershell
Register-ScheduledTask -TaskName 'T-Track nightly backup' -Trigger (New-ScheduledTaskTrigger -Daily -At 2am) -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries) -Principal (New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType S4U -RunLevel Highest) -Action (New-ScheduledTaskAction -Execute 'powershell.exe' -Argument '-NoProfile -ExecutionPolicy Bypass -File C:\TTrack\scripts\backup.ps1 -Database TTrack')
```

- [ ] Run it once and look for a new `TTrack-nightly-<date>.bak` in `C:\TTrack\backups`:

```powershell
Start-ScheduledTask -TaskName 'T-Track nightly backup'
```

- [ ] As administrator, copy `C:\TTrack\backups` to a USB drive or a synced cloud folder (OneDrive / Google Drive) — a backup on the same disk is not a backup.
- [ ] Once a month: restore the newest nightly file into a scratch database (`C:\TTrack\scripts\restore.ps1 -Database TTrack_RestoreTest -File <file>`) and open the app against it.

## Updating later

Merge through the branch flow (BRANCHING.md), then re-run `deploy.ps1` for the tier. Each run backs up the database first, and puts the previous version back by itself if the new one doesn't start ([DEPLOYMENT.md](DEPLOYMENT.md#backups-and-restoring)).
