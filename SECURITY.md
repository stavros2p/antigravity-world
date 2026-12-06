# Security Policy & Privacy Design

Antigravity World is designed as a **100% local-first, transparent desktop application** with zero third-party telemetry.

## Personal Email Credentials (Local Encrypted Vault + Optional RAM-Only Mode)

When you sign into **Gmail**, **Outlook / Microsoft Graph**, **Yahoo**, or **Custom IMAP/SMTP** inside the **Mailbox** modal:
- Connects directly from your PC to your email provider with zero middleman servers.
- When **"stay logged in on this PC"** is enabled (default), Windows wraps the vault using **Windows DPAPI (`ProtectedData` / `CurrentUser`)** into `data/mail_vault.bin` (which only your Windows account on that PC can decrypt), and Linux saves to `data/mail_session.json` with `chmod 0600` (owner-only).
- You can uncheck **"stay logged in on this PC"** anytime for strict **RAM-only mode** (automatically deletes any saved vault on disk), or click **wipe & disconnect** to purge saved logins immediately.
- **No email password or OAuth token is ever written to `data/config.json`, `data/memories.json`, or tracked in Git (`data/` is excluded via `.gitignore`).**

## Local Data Directory (`data/`)

- Your personal `data/` directory (API keys, chibi profiles, focus to-dos, local chat journal) stays solely on your machine and is excluded via `.gitignore`.
- No cloud sync or analytics endpoints are contacted unless you explicitly configure a cloud AI provider (Gemini), Spotify OAuth, Open-Meteo city weather, or live market lookups.

## Reporting a Vulnerability

If you discover a security or privacy issue:
1. **Do not** open a public issue containing credentials or exploit payloads.
2. Open a private security advisory on the repository host or inspect/patch locally and submit a minimal reproducible report.
