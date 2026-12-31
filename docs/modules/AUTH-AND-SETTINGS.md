# Auth, Household & Settings

**Status:** built 2026-11-30 (Phase 0), on `feature/integration`. Not live yet — waiting on the home-PC install. Code: `TTrack.API/Platform/Auth/`, `Platform/Household/`; screens: `TTrack.Frontend/src/views/LoginView.vue`, `RegisterView.vue`, `settings/*Tab.vue`.

## Decisions

| # | Decision |
|---|---|
| D1 | ASP.NET Core Identity for users and password hashing. Email + password sign-in. |
| D2 | JWT access token (15 min, in memory) + rotating refresh token (14 days, HTTP-only Secure SameSite=Strict cookie, stored hashed). Reuse of an old refresh token revokes the whole family. JWT carries `sub`, `hid` (household id), `role`. |
| D3 | **Household.** The first person to register creates a household and becomes its **Owner**. After that, open registration is off (`Auth:AllowOpenRegistration = false`); new people join only with an invite code. |
| D4 | **Invites.** Owner creates a one-time 8-character code (valid 48 h, stored hashed) and shares it in person / by message. Joining = register with the code. One household per user in v1. |
| D5 | **Roles.** Owner: manage members (invite, rename, deactivate), household settings, archive shared accounts. Member: everything else. Neither role sees another member's Private items (CONVENTIONS Rule 2). |
| D6 | **Leaving / removal.** A deactivated member can't sign in. Their Private accounts stay hidden (not deleted, not handed over) — an Owner can't open them. Their Shared transactions stay, showing "added by <name>". |
| D7 | 2FA (TOTP + passkey via Fido2) in Phase 8, same approach as BISage two-step sign-in. |

## Data
`AspNetUsers`, `auth.RefreshToken` (`UserId`, `TokenHash`, `FamilyId`, `ExpiresAt`, `RevokedAt`, `ReplacedById`), `auth.Household`, `auth.HouseholdMember`, `auth.HouseholdInvite`, `auth.HouseholdSettings`, `auth.UserSettings` — see [DATA-MODEL.md](../architecture/DATA-MODEL.md).

## API
| Method | Path | Who | Notes |
|---|---|---|---|
| POST | `/api/v1/auth/register` | anyone | creates household when none exists; otherwise requires `inviteCode` |
| POST | `/api/v1/auth/login` / `/refresh` / `/logout` | — | |
| POST | `/api/v1/auth/mobile/login` / `/refresh` / `/logout` | — | phone app: refresh token in the body, never the cookie (MOBILE-APP D6) |
| POST | `/api/v1/auth/change-password` | me | revokes my other sessions |
| GET | `/api/v1/household` | member | name + members |
| PUT | `/api/v1/household` | owner | name |
| GET/PUT | `/api/v1/household/settings` | get: member, put: owner | currency, time zone, budget month mode, loans in net worth |
| POST | `/api/v1/household/invites` | owner | returns code once |
| DELETE | `/api/v1/household/invites/{id}` | owner | cancel |
| PUT | `/api/v1/household/members/{userId}` | owner | display name, role, deactivate |
| GET/PUT | `/api/v1/me/settings` | me | calendar display, theme, default account, default report scope |

## Screens
Sign in · Register (with invite code field) · Settings: Profile, My preferences, Security, **Household** (members, invite button showing the code, household settings — edit controls for Owner only).

## Rules
- Rate limit `/auth/*`: 10 req/min/IP. Lockout after 5 failed sign-ins for 15 min.
- Invite codes: 8 characters from 31 look-alike-free letters/digits (≈ 850 billion codes), case and dash ignored, stored hashed, single use, 48 h. (The earlier "5 wrong tries burns the code" rule was dropped: a wrong code can't be tied to one invite. The rate limit covers brute force.)
- Last active Owner cannot be demoted or deactivated.
- Role and active status are read from the database on **every request** (JWT `OnTokenValidated`), so a deactivated member is locked out at once and a demoted owner loses owner rights at once — not 15 minutes later.
- Every endpoint needs sign-in by default (authorization fallback policy); public ones (`/auth/*`, `/health`, the app's static files) opt out explicitly.
- Passwords: at least 8 characters, 4 different characters; no forced symbols or capitals (a short sentence is fine).

- **Refresh rotation is one atomic statement** (Round 2 review): the old token is marked revoked *and* given its successor in the same `UPDATE … WHERE RevokedAt IS NULL`. Only one request can win.
  - A token rotated **less than 10 s ago** (it has a successor) answers **409 "retry"**: no new token, nothing revoked, cookie kept. The browser retries once 300 ms later with the cookie the winning tab just set. This is the two-tabs-at-once case.
  - A rotated token that comes back **later**, or any token revoked by sign-out / password change / reuse, is treated as theft: the whole session family is revoked (401).
  - Only a refused session (401) clears the cookie; a server error never signs the device out. The app follows the same rule: when a refresh gets no answer (PC restarting, no connection), the person stays signed in, keeps what they typed and sees the reason.
  - **Signing out while the PC can't be reached** signs out on the device at once and is remembered there (`ttrack.signOutPending`). The next time the app is opened it ends the session on the server first, and never resumes it. The sign-in page says so. A new sign-in replaces it.
  - The cookie's name is a setting (`Auth:RefreshCookieName`): staging and production share one address, and browsers don't separate cookies by port.
- **Invite codes are claimed with one conditional `UPDATE … WHERE UsedByUserId IS NULL`** (Round 2 review): two people with the same code at once → exactly one joins.
- **Registering while signed in → 409** ("sign out first").
- **Expired refresh tokens are deleted** at that person's next sign-in or refresh. Revoked-but-unexpired rows are kept so a replay can still be recognised.
- **Rate-limit key:** the client IP; for requests arriving from loopback through `tailscale serve`, the `Tailscale-User-Login` header instead (one bucket per family member, not one for everyone). That header is only trusted from loopback.
- **The screen's role follows the server:** a 403 triggers one session refresh (new role) and one retry; the tab re-reads `/me` whenever it comes back into view (picks up promotions).
- **Session lost mid-use** (expired, deactivated, signed out elsewhere) → straight to the sign-in page, then back to the same screen after signing in.

## Known limits
- `GET /api/v1/<unknown>` returns 401, not 404, for anonymous callers (the sign-in-by-default policy also covers requests that match no route). Harmless — it never returns the app's HTML (`HostingTests`).

## Tests
`TTrack.API.Tests/Integration/Auth/AuthTests.cs` (20), `Integration/Household/HouseholdTests.cs` (10), `HouseholdIsolationTests.cs` (3), `Data/VisibilityFilterTests.cs` (7): register first user → household + Owner; second register without code → 403; with valid code → Member; used / expired / cancelled code rejected; code matches regardless of case and dash; lockout after 5 wrong passwords; refresh rotates and reuse revokes the family; logout; change password keeps this session and ends others; Member can't PUT household settings or create invites; deactivated member's live token stops at once; demoted owner loses rights at once; last owner can't step down; preferences are per person; another household's member and invite → 404; Shared/Private filter and write-once rules at the DB layer. Frontend: `src/api/client.spec.ts` (one shared refresh, retry once, give up cleanly).
Owner can't read a Member's Private **account** (API, 404) — added with Accounts in Phase 1.

## Not done / follow-ups
Password reset by email (Gmail SMTP app password — Phase 8). Multiple households per user — Later.
