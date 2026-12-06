# Security Policy & Privacy Design

Antigravity World is designed as a **100% local-first, transparent desktop application** with zero third-party telemetry.

## Personal Email Credentials (Strictly RAM-Only)

When you sign into **Gmail**, **Outlook / Microsoft Graph**, **Yahoo**, or **Custom IMAP/SMTP** inside the **Mailbox** modal:
- Credentials, OAuth access tokens, and App Passwords are kept **strictly in process RAM** for the duration of the running session only.
- Secret strings are additionally wrapped in memory using Windows **DPAPI (`ProtectedData` / `CurrentUser`)** so plaintext secrets do not linger on managed heap snapshots.
- **No email password, OAuth token, or email address is ever written to `data/config.json`, `data/memories.json`, or any log file.** Startup also proactively scrubs any legacy email keys if found.
- Closing the app or clicking **Wipe All Mail Sessions** clears every active session from memory immediately.

## Local Data Directory (`data/`)

- Your personal `data/` directory (API keys, chibi profiles, focus to-dos, local chat journal) stays solely on your machine and is excluded via `.gitignore`.
- No cloud sync or analytics endpoints are contacted unless you explicitly configure a cloud AI provider (Gemini), Spotify OAuth, Open-Meteo city weather, or live market lookups.

## Reporting a Vulnerability

If you discover a security or privacy issue:
1. **Do not** open a public issue containing credentials or exploit payloads.
2. Open a private security advisory on the repository host or inspect/patch locally and submit a minimal reproducible report.
