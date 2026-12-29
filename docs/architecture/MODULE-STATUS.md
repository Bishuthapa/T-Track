# T-Track Module Status

**Last updated:** 2026-12-29 (10) — **FULL review of PR #13 (feature/integration → develop): the 7 problems that had to be fixed before merging are fixed on `fix/platform-undo-hardening` (Platform).** All are in installing, updating and restoring on the home PC. An update that fails now goes back to the previous version even when Windows is slow to end the program, the extra backup can't be written, or Windows would restart the app in between; the service is switched off while a deploy works on it. After a deploy that was cut off, the next failure names the last version that worked and its data. A restored backup gives the tier's own service access, so production's data can be used in staging. The nightly backup also runs on battery. New steps for going back from an update that starts but doesn't work. Rehearsed again with stand-ins for the Windows service and folder rights: six deploys, four of them failing; the first real run on the home PC is still to do.

**Last updated:** 2026-12-29 (9) — **Check of the Phase 1 release before the first home install: 9 findings, all fixed on `fix/platform-release-check` (Platform, Auth, Dashboard).** Phase 1 is on `main` (PRs #8, #10, #11, #12). Most important: backups now work on SQL Server Express (it refuses `COMPRESSION`; the first deploy would have stopped there, and the nightly backup would have failed without a word), are verified, and keep 14 nights; an update that fails puts the previous version and its data back by itself; the app folder, the backups and the sign-in key are closed to other Windows users. New `backup.ps1` and `restore.ps1`. In the app: a short outage no longer signs anyone out or loses a half-typed entry; staging and production no longer sign each other out; "this month" follows the calendar on a page left open; the dashboard's month figures leave out accounts that don't count in net worth. The deploy was rehearsed with a stand-in for the Windows service and folder rights; the first real run on the home PC is still to do. 104 backend + 42 frontend tests.

**Last updated:** 2026-12-29 (8) — **CodeRabbit's review of PR #9 (develop → main): 12 comments, 11 fixed on `fix/platform-pr9-review`, 1 settled by correcting the rule (Accounts, Transactions, Dashboard, Platform).** Most important: answering "Correct to zero and archive" acts on the account it was asked about, even after moving to another one; when someone else signs in from a second tab, the first tab restarts as them, and a pending save is never repeated in their name. Also: a repeated add is recognised even if its account was archived meanwhile; a shared account can be unarchived next to a private one with the same name; the dashboard keeps its history when every account is archived; the entry form can't be closed while saving; the last migration can be rolled back; updates always go through `deploy.ps1`. Rule corrected: a fee paid by a Shared account is shown (TRANSACTIONS D9). Phase 1 reached develop with PR #8. 102 backend + 36 frontend tests.

**Last updated:** 2026-12-29 (7) — **Round 3 review (FULL) of Phase 1, run before the promotion: 10 findings, all fixed on `fix/transactions-round-3-review` (Accounts, Transactions, Dashboard, Platform).** Very large negative amounts are refused; two people changing the same transfer or archiving an account while an entry arrives now take turns, so no double fee and no money locked in an archived account; an identical entry added later is no longer mistaken for a retry; renaming a member's shared account can't reveal a private one; an account with only deleted entries can be archived; deleting the last entry on a page goes back a page; the dashboard shows a Retry instead of loading forever, and follows "Just me" for this month's figures; a late answer can't show the previous person's accounts. `deploy.ps1` also switches on the database mode the tests run with (`READ_COMMITTED_SNAPSHOT`). 98 backend + 35 frontend tests. Next: the PR into develop.

**Last updated:** 2026-12-29 (6) — **feature/transactions-ledger merged into feature/integration (Accounts, Transactions, Categories, Dashboard, Platform): Phase 1 built.** You can now keep cash, bank, wallet, card and loan accounts, record income, expenses, transfers (with fee) and corrections, and see every balance, a running history per account, net worth and this month's totals. Private accounts stay invisible to everyone else; a private move shows only its amount. Entries can be added with the keyboard from anywhere (N) and a deleted one can be undone. Also fixed: `deploy.ps1` would have failed on the first real install (`sqlcmd` needs `-I`), the frontend type-check never checked anything, and two .NET security advisories (packages 10.0.16). 90 backend + 28 frontend tests. Phase 0 had meanwhile reached `main` (PRs #5–#7, 2026-11-30). Not promoted yet; needs a FULL review (balances, visibility, migration).

**Last updated:** 2026-11-30 (5) — **Round 2: feature/integration promoted to develop (PR #1, CI green) — FULL review run after the merge, 14 findings, all fixed on `fix/platform-round-2-review` (Auth, Household, Platform, UI).** Important: refresh-token rotation and invite claiming are now single atomic updates (no double sessions, no double joins; two tabs refreshing at once get a quiet retry instead of being signed out); registering while signed in is a 409, not a 500; the Windows service now writes its log file in the app folder; join/invite dates show the local day, not the UTC day; a lost session goes straight to sign-in. Minor: refresh errors no longer delete the cookie; per-person rate limit behind `tailscale serve`; expired refresh tokens cleaned up; screen role follows promotions/demotions; theme icon follows the OS; honest "copy" toast; test host leak; this log. 59 backend + 20 frontend tests green. Fixes reach develop through the next PR. *(Process note: PR #1 was merged before its required FULL review; the review ran afterwards.)*

**Last updated:** 2026-11-30 (4) — **feature/platform-foundation merged into feature/integration (Auth, Household, Platform, UI): Phase 0 built.** A family can now register (the first person creates the household and owns it), invite members with one-time codes, sign in and stay signed in (rotating refresh token, reuse revokes the session), change password (other devices signed out), and manage members, household money settings and personal preferences. Every household row is filtered by household and, for Shared/Private items, by owner. AD/BS dates on screen. CI workflow, pre-push hook and home-PC deploy script added. 51 backend + 16 frontend tests green locally; CI not yet run; home install not yet done. Not promoted to develop yet.

**Last updated:** 2026-11-25 (3) — **Round 1: feature/integration promoted to develop with a LEAN review and no fixes (Platform), then released to staging and main:** the build plan, conventions, module designs, owner decisions and the BISage-style branch system (BRANCHING.md, PR template). Docs only; no CI exists yet (Phase 0), no code, no tag (first tag `v0.1.0` comes with Phase 0).

**Last updated:** 2026-11-25 (2) — **Decisions (Platform, Household): owner answered all nine open questions.** Family mode with Shared/Private accounts, zero-budget hosting on the home PC over Tailscale, GitHub Actions, FluentValidation, per-account currency, Android-only phone app. Docs updated; no code yet.

**Last updated:** 2026-11-25 (1) — **Docs (Platform): project created; build plan, conventions, data model and module design docs drafted.** No code yet.

<!-- Add new entries at the top: **Last updated:** YYYY-MM-DD (n) — **summary (Module):** what a user can now do. -->

---

## Status table

| Module | Phase | Design doc | Backend | Frontend | Tests | Status |
|---|---|---|---|---|---|---|
| Auth, Household & Settings | 0 | ✅ | ✅ | ✅ | ✅ 59 + 20 | Built (not live) |
| Accounts | 1 | ✅ | ✅ | ✅ | ✅ | Built (not live) |
| Transactions | 1 | ✅ | ✅ | ✅ | ✅ | Built (not live) |
| Categories | 2 | ✅ draft | seeded list | pick list | ✅ | In progress |
| Reports & Dashboard | 2 | ✅ draft | — | — | — | Planned |
| Budgets | 3 | ✅ draft | — | — | — | Planned |
| Recurring | 4 | ✅ draft | — | — | — | Planned |
| Loans | 5 | ✅ draft | — | — | — | Planned |
| Goals | 5 | ✅ draft | — | — | — | Planned |
| Import & Export | 6 | ✅ draft | — | — | — | Planned |
| Mobile | 7 | ✅ draft | — | — | — | Planned |

Legend: Planned → In progress → Built (not live) → Live.
