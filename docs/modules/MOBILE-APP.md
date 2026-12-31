# Mobile App (T-Track on the phone)

**Status:** in progress since 2026-12-30 (Phase 7, built alongside Phase 2 at the owner's request). First slice built: sign-in, balances, quick-add. A debug APK passed its first test on a phone (2026-12-30). Code: `TTrack.Mobile/`, `TTrack.API/Platform/Auth/MobileAuthController.cs`. Same approach as `BISage.Mobile`.

## Decisions

| # | Decision |
|---|---|
| D1 | Separate npm app `TTrack.Mobile` (Vue 3, Vite, PrimeVue 4, Pinia — same pins as the web app), wrapped with Capacitor 8 for **Android only** (owner decision Q8, 2026-11-25). Signed APK installed directly on family phones — no Play Store ($25 fee) needed. |
| D1a | Reaches the home API over Tailscale (Tailscale app on each phone, zero cost — DEPLOYMENT Stage 1). If the PC is off, adds wait in the offline queue (D4). |
| D2 | Scope v1: quick-add, balances, this month, bills due, recent transactions. Reports stay on the web. |
| D3 | Refresh token in the platform secure store; biometric unlock on open. |
| D4 | Offline: adds queue locally with a `clientRequestId`; synced in order on reconnect; server is idempotent (Transactions D-API). |
| D5 | Same API, no mobile-only endpoints except sign-in (D6). `GET /mobile/bootstrap` is not built: the three existing calls (accounts, categories, net worth) are enough so far; recent categories are remembered on the phone. |
| D6 | **App sign-in: `POST /api/v1/auth/mobile/login`, `/refresh`, `/logout`.** The web's refresh token is a `SameSite=Strict` cookie, which an app on another origin can't use, so here it travels in the body. Same rotation, reuse detection, lockout and rate limit as the web. These endpoints never read or set the web cookie, so a script in the web app can't trade the browser's session for a token. |
| D7 | Requests use Android's own HTTP stack (`CapacitorHttp`), so the API needs no CORS rules. The address is typed at sign-in and must be `https://` on a phone. |
| D8 | Helpers and API types are shared from `TTrack.Frontend/src` through the `@web` alias. Only files with no `@/` imports may be shared. |

## Screens
1. Unlock / sign in
2. Home: net worth, this-month spent vs budget, bills due (3), recent (5), big **+**
3. Quick-add: amount pad → category grid (recent first) → account chip → save. ≤ 3 taps.
4. Accounts: balances
5. Bills due: pay / skip

## Build state
| Part | State |
|---|---|
| Sign in, stay signed in, sign out | Built |
| Accounts: net worth and balances | Built |
| Quick-add: expense or income, dated today | Built (transfers and other dates: use the web) |
| Biometric unlock (D3), offline queue (D4) | Not built |
| This month, recent entries | Not built |
| Bills due | Waits for Phase 4 |

## Run it
```bash
cd TTrack.Mobile && npm install
npm run dev        # http://localhost:5174, leave the address blank; needs the API on :5180
npm run android    # build, sync, open Android Studio (only if you have it)
```

### Build a test APK without Android Studio
Needs JDK 21 and an Android SDK with `platforms;android-36` and `build-tools;35.0.0`. On the owner's PC they are in `C:\Android\jdk-21` and `C:\Android\Sdk`; nothing is on PATH. In PowerShell, from `TTrack.Mobile`:
```powershell
$env:JAVA_HOME = 'C:\Android\jdk-21'; $env:ANDROID_HOME = 'C:\Android\Sdk'
npm run build; npx cap sync android
cd android; .\gradlew.bat assembleDebug
# -> android/app/build/outputs/apk/debug/app-debug.apk
```
"Unable to establish loopback connection" from a Java tool: set `$env:TEMP` and `$env:TMP` to a plain folder such as `C:\Android\tmp`.

A debug APK is signed with this PC's debug key. The family version needs its own signing key, kept out of git; changing keys later means uninstalling the app first.

## Known limits
- Signing out while the PC can't be reached deletes the token from the phone, but the server only forgets it when it expires (14 days).
- If the answer to a token refresh is lost on the way, the next refresh counts as reuse and the person has to sign in again.

## Tests
Vitest for stores and offline queue; manual test sheet on a real Android phone before release.

### Phone test sheet
| Check | 2026-12-30, Samsung S26, debug APK, over Tailscale |
|---|---|
| Sign in with the home address | Pass |
| Add an expense, balance follows | Pass |
| Back in quick-add returns to balances | Pass |
| Close the app and reopen: still signed in | Pass |
| Tailscale off: "Cannot reach T-Track" with Retry | Pass |
| Tailscale on, Retry: balances return, no new sign-in | Pass |

Run against a test API from the branch, not the staging or production install.

## Not done / follow-ups
Home-screen widget, SMS parsing of bank alerts (Android only, needs care with permissions), receipt photo.
