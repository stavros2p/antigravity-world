# 🌍 Antigravity World

**A zero-dependency 3D desktop companion & productivity workspace** — built with a native **C# (.NET)** Windows backend, a pure stdlib **Python 3** Linux/macOS server, a custom **Three.js** comic-ink 3D globe frontend, **hybrid local/cloud LLMs**, raw **IMAP/SMTP** & **RFC 5545 iCal** protocol parsers, and **8-player LAN/Cloudflare multiplayer**.

![Antigravity World 3D Workspace](assets/showcase-world.png)

---

## 🎯 Why This Project Exists (Engineering Highlights)

Antigravity World was designed to deliver an interactive 3D desktop environment with zero external package dependencies (`0` NuGet packages, `0` pip packages, single-binary distribution):

| Area | What Was Built |
| --- | --- |
| **Native Windows Binary (`src/*.cs`)** | Multi-file C# backend (`AppCore.cs`, `AiBrain.cs`, `Calendar.cs`, `MediaAndRoom.cs`, `RamEmail.cs`) compiled via built-in `.NET` `csc.exe` with embedded frontend assets (`index.html`, `world.ico`, `hl_catalog.json`, `three.min.js`) into a portable `.exe`. |
| **Cross-Platform Parity (`server.py`)** | Full Python 3.8+ standard-library mirror of the C# HTTP router, AI orchestration, weather geocoding, `.ics` parser, email client, and room server for Linux & macOS. |
| **Custom 3D Engine (`index.html`)** | Spherical Three.js miniature planet with comic-ink silhouette shaders, procedural 3D Chibi Studio avatar customization & shareable `CHIBI1:...` presets, day/night celestial lighting, and dynamic weather particle physics. |
| **Raw Email Protocol & Vault (`src/RamEmail.cs`)** | Direct TLS IMAP/SMTP implementation featuring RFC 3501 Modified UTF-7 folder decoding (e.g., non-ASCII Gmail labels), RFC 2047 folded header decoding, multipart Quoted-Printable cleanup, and **Windows DPAPI** encrypted local credential storage (`data/mail_vault.bin`). |
| **Calendar & Google `.ics` Sync (`src/Calendar.cs`)** | Built-in monthly planner + RFC 5545 `.ics` feed parser with UTC/`TZID` local timezone conversion, `RRULE` recurrence expansion (`DAILY`/`WEEKLY`/`MONTHLY`/`YEARLY`), and live in-world notification banners with snooze. |
| **8-Player Real-Time Relay (`relay/`)** | Instant 5-character lobby codes supporting Wi-Fi LAN discovery, standalone C#/PowerShell/Python relay mode (`-Relay` / `--relay`), or serverless **Cloudflare Workers + Durable Objects** (`relay/cloudflare-worker.js`). |
| **Hybrid AI Router (`src/AiBrain.cs`)** | Connects to Google Gemini (with optional Google Search grounding) **or** runs 100% offline via local **Ollama** / **LM Studio** (OpenAI-compatible `/v1/chat/completions`), complete with multi-provider weather and trivia image fallbacks. |

---

## ✨ Feature Gallery

### 1. Planet Apps, Productivity & In-World Widgets
- **Calendar & Google Calendar Sync**: Monthly grid view, local event scheduling with custom lead reminders (`0`–`30m`), optional Google Calendar Secret iCal (`.ics`) auto-sync, and live top-right event popups (`Snooze 5m`, `Open`, `Dismiss`).
- **Connectable Multi-List To-Do Boards**: Floating draggable board supporting multiple named lists (`+ Create & Connect`), side-by-side linked views, inline renaming, and automatic persistence across restarts.
- **Custom Timers & World Clock**: Configurable hours/minutes/seconds countdowns (`Timer`) alongside a live bottom-left clock with 12h/24h formatting and instant timezone switching.
- **Personal Email (`Mailbox`) & Notes**: Clean inbox reader with expandable full message bodies, spam cleanup, chibi email drafting, and personal workspace notes.
- **Live Weather Sky Sync**: Multi-provider geocoding & transliteration (`Open-Meteo` → `Nominatim` → `wttr.in`) driving live rain, snow, cloud, and thunderstorm shaders on the globe.

| Planet Apps Launcher | Calendar & Google `.ics` Sync |
| --- | --- |
| ![Planet Apps](assets/showcase-apps.png) | ![Calendar & World Reminders](assets/showcase-calendar.png) |

### 2. Games, Audio & Interactive 3D Companion
- **2D Chess • 10 Elo Bots**: Complete legal move generator (castling, en passant, promotions, check/mate detection) with 10 offline AI personalities spanning 250–2400+ Elo.
- **Higher or Lower (12 Genres / 250 Cards)**: Play across Music, Movies, TV & Anime, Game Sales, Countries, Animals, Mountain Peaks, Space, Cars, Landmarks, and YouTube using multi-source live art resolution (`Wikipedia pilicense=any`, `Wikimedia Commons`, `iTunes`, `Steam`, `CheapShark`, `FlagCDN`).
- **3D Tic-Tac-Toe** inside the globe's cottage + **World Music Mixer & YouTube Mini-Player** + **Spotify Desktop/OAuth Sync** + **Curiosity Field Journal**.

---

## 🚀 Quick Start

Download the latest archive from the [Releases](../../releases/latest) page:

### Windows 10 / 11
1. Download **`AntigravityWorld-Win.zip`** and extract it.
2. Double-click **`AntigravityWorld.exe`** (or **`Launch Antigravity World.bat`**).
3. On first launch, the **Character Studio** opens automatically so you can design your avatar and select up to 5 interests.

### Linux / macOS
Requires only **Python 3.8+** (`python3`, no `pip install` needed):
```bash
unzip AntigravityWorld-Linux.zip
cd AntigravityWorld-Linux
chmod +x Launch-Linux.sh Launch-Linux-Relay.sh
./Launch-Linux.sh
```

---

## 🛠️ Building & Testing From Source (Windows)

```powershell
# Compile pure native C# desktop app & generate Win/Linux/Source release archives
powershell -ExecutionPolicy Bypass -File .\package_release.ps1

# Run backend startup smoke test
powershell -ExecutionPolicy Bypass -File .\Start-AntigravityWorld.ps1 -SmokeTest
```

### 🌐 Running Your Own 8-Player Relay Server
1. **Self-hosted**: Double-click **`Launch Relay Server.bat`**, run `AntigravityWorld.exe -Relay`, or run `./Launch-Linux-Relay.sh` (`python3 server.py --relay` on port `45888`).
2. **Cloudflare Workers (Serverless)**:
   ```bash
   cd relay
   npx wrangler deploy
   ```
3. Open **Multi World** in the bottom dock, paste your Relay URL (or host directly), and share your 5-character room code with up to 8 friends.

---

## 🧱 Architecture

| Path | Responsibility |
| --- | --- |
| `src/AppCore.cs` | Native HTTP listener (`/api/*`), JSON array normalizer, Windows app window & Edge profile config, desktop/startup shortcuts |
| `src/AiBrain.cs` | Gemini / Ollama / LM Studio routing, autonomous curiosity loop, multi-list To-Do persistence, multi-provider Weather & HL art resolvers |
| `src/Calendar.cs` | Local calendar CRUD + RFC 5545 `.ics` parser (`DTSTART`/`TZID`/`UTC`/`RRULE` recurrence expansion) |
| `src/RamEmail.cs` | Direct TLS IMAP/SMTP client, mUTF-7 folder decoding, MIME/QP UTF-8 parser, Windows DPAPI local mail vault |
| `src/MediaAndRoom.cs` | Spotify Desktop + OAuth tracker, Deezer/iTunes/YouTube song resolver, 8-player room sync & crowd chatter |
| `server.py` | Cross-platform Python 3 stdlib backend mirroring all API routes & relay mode |
| `Start-AntigravityWorld.ps1` | Standalone PowerShell Windows fallback server & smoke-test harness |
| `index.html` | Self-contained Three.js 3D scene, Staunton SVG Chess engine, audio/sequencer HUD, modals, and live notification scheduler |
| `relay/` | Cloudflare Workers + Durable Objects relay implementation (`cloudflare-worker.js`, `wrangler.toml`) |
| `build_exe.ps1` / `package_release.ps1` | Zero-dependency `.NET` `csc.exe` native compiler & multi-platform release bundler |
| `SECURITY.md` | Credential encryption, RAM-only session options, and local privacy architecture |

---

## 🔐 Security & Privacy
All user configuration, To-Do boards, notes, local calendar events, and encrypted email credentials stay on your machine under `data/` (excluded via `.gitignore`). See [SECURITY.md](SECURITY.md) for full details on DPAPI / `0600` credential handling.

## 📜 License
Released under the [MIT License](LICENSE).
