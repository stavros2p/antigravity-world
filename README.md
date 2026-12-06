# 🌍 Antigravity World

An open-source, comic-ink **3D Little-Planet Desktop Companion** for Windows.  
Create your own custom **Wii-style Mii Chibi**, pick their personality vibe, watch them roam a real-time 3D globe around your cottage, campfire, pond, observatory, study desk, and music machine — and hang out together offline or online.

## ✨ Key Features

- **Wii Mii Channel Studio (`#modalMii`)**: First-time launch opens straight into a full 3D Wii-inspired character creator (real 3D head shapes, hair, brows, eyes, nose, mouth, glasses, height/weight, custom name, presets, multiple saved chibis, and shareable `MII1:...` copy/paste codes).
- **Cozy Arcade HUD & 🎮 Apps Plaza**: Clean 4-pill top-left bar + 4 labeled corner buttons opening a Nintendo-style **Apps & Games Plaza** (`Higher or Lower`, `Field Journal`, `Mailbox`, `Mii Maker`, `3D Wardrobe`, `3D Tic-Tac-Toe`, `Weather`, `Day/Night Sky`, `Multiplayer Lobby`).
- **Multi-Mii Crowd Mode & Organic Chibi Banter**: Toggle multiple saved chibis to wander and chat with each other on your globe, sharing curiosities from their Field Journal.
- **Built-In 8-Player Lobbies (`🌐 solo` → `Create Lobby` / `Join Lobby`)**: Click **Create Lobby** for an instant 5-character code (`K7M2P`) hosted directly inside the app with automatic Wi-Fi LAN discovery (plus optional custom/Cloudflare Worker relay URL for friends across the internet).
- **Multi-Genre Higher or Lower (124 Cards)**: Trivia across Music (Spotify plays), Movies (IMDb ratings), Games, Countries, Animals, or shuffled Mix with images.
- **Encrypted Local Email Vault (`Mailbox`)**: Connect Gmail, Outlook (OAuth), Yahoo, or Custom IMAP/SMTP with optional `"stay logged in"` (Windows DPAPI `data/mail_vault.bin` / Linux `0600`). See [SECURITY.md](SECURITY.md).

## 🚀 Quick Start (Windows 10 / 11)

1. Clone or download this repository.
2. Double-click **`Launch Antigravity World.bat`** (recommended on Windows with Smart App Control enabled).  
   Optional: compile a self-contained single-file **`AntigravityWorld.exe`** (embeds runtime scripts & `world.ico`) or create shareable release zips:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\package_release.ps1
   ```
   - `dist/AntigravityWorld.exe`: standalone `.exe` (can be shared directly — unpacks cleanly into `%LOCALAPPDATA%\AntigravityWorld\app\` on first run)
   - `dist/AntigravityWorld-Win.zip`: clean full bundle for friends (includes `Launch Antigravity World.bat` and `Launch Relay Server.bat`)
3. On your first launch, the **Wii Mii Studio** opens automatically so you can design, name, and choose a hobby vibe for your chibi.

## 🐧 Quick Start (Linux / macOS — Zero Extra Installs)

Requires only standard **Python 3** (`python3`, no `pip install` needed):
1. Download **`AntigravityWorld-Linux.zip`** from [Releases](../../releases) (or clone the repo).
2. Extract and run:
   ```bash
   chmod +x Launch-Linux.sh Launch-Linux-Relay.sh
   ./Launch-Linux.sh
   ```
   *(Or run `python3 server.py` directly! Use `./Launch-Linux-Relay.sh` or `python3 server.py --relay` to host an 8-player room relay on port `45888`.)*

## 🌐 Testing Multiple Worlds with Friends

1. **Host a Relay** (pick either option):
   - **Self-hosted**: Double-click **`Launch Relay Server.bat`** (or deploy `cloudflared tunnel --url http://127.0.0.1:45888` to get a quick HTTPS link).
   - **Free Cloudflare Worker**: `cd relay && npx wrangler deploy` for an always-on public relay URL.
2. In Antigravity World, click **🌐 solo** (top-left) or the globe dock button, paste the Relay URL, pick a **Room Code** (up to **8 chibis**), and share that Room Code + Relay URL with your friends!

## 📦 Publishing Releases on GitHub

Push this repository (never includes `data/`) and trigger `.github/workflows/release.yml` (push tag `v1.0.0` or click **Actions → Run workflow**) to auto-generate a GitHub Releases download page with `AntigravityWorld.exe` and `AntigravityWorld-Win.zip`.

## 🧱 Architecture

| File | Role |
| --- | --- |
| `src/*.cs` | Pure native C# backend compiled into `AntigravityWorld.exe` (Windows HTTP server, AI router, weather, RAM-only mail, 8-player room sync + `-Relay`) |
| `server.py` / `Launch-Linux.sh` | Cross-platform Python 3 stdlib backend & launcher for **Linux / macOS** (supports 8-player rooms, `--relay`, AI, weather, focus, IMAP/SMTP) |
| `Start-AntigravityWorld.ps1` | Standalone Windows PowerShell script alternative used by `Launch Antigravity World.bat` |
| `index.html` | Three.js 3D comic planet, Wii Mii procedural rig & studio, 8-player remote Mii renderer, weather particles, synth/music sequencer, Pomodoro timer, and HUD |
| `relay-server.ps1` | Lightweight self-hosted 8-player RAM-only HTTP room relay (or use `AntigravityWorld.exe -Relay`) |
| `relay/cloudflare-worker.js` | Free-tier Cloudflare Workers + Durable Objects room relay (`npx wrangler deploy`) |
| `build_exe.ps1` / `package_release.ps1` | Compiles native `AntigravityWorld.exe` using Windows built-in `.NET` `csc.exe` and creates release archives |
| `SECURITY.md` | RAM-only credential lifecycle and privacy guarantees |

## 📜 License

Released under the [MIT License](LICENSE).
