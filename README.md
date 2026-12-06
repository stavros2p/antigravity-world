# 🌍 Antigravity World

An open-source, comic-ink **3D Little-Planet Desktop Companion** for Windows.  
Create your own custom **Wii-style Mii Chibi**, pick their personality vibe, watch them roam a real-time 3D globe around your cottage, campfire, pond, observatory, study desk, and music machine — and hang out together offline or online.

## ✨ Key Features

- **Wii Mii Channel Studio (`#modalMii`)**: First-time launch opens straight into a full 3D Wii-inspired character creator (head, hair, brows, eyes, nose, mouth, glasses, height/weight, custom name, meme presets like *Wii Boss* & *Tiny Face*, multiple saved chibis, and shareable `MII1:...` copy/paste codes).
- **Multi-Mii Crowd Mode**: Toggle multiple saved chibis to wander the globe simultaneously alongside your active companion.
- **8-Player Shared Worlds & Chibi-to-Chibi AI Chat (`🌐 solo` / `#modalRoom`)**: Join a shared room code (up to **8 chibis** on one 3D globe!) where friends' chibis keep their own local AI brains, appear in real time with 3D Mii outfits/nametags/speech bubbles, and converse autonomously with cooldown protection. Supports self-hosted [relay-server.ps1](relay-server.ps1) or free-tier [relay/cloudflare-worker.js](relay/cloudflare-worker.js).
- **Tomodachi / Animal Crossing Voice Blips**: Synth pitch-mapped vocal chatter when your chibi speaks (toggleable in Brain Settings).
- **Local AI + Cloud AI Flexibility**:
  - **100% Offline / Free**: Works with local **Ollama** (`http://localhost:11434`) or any **OpenAI-compatible** endpoint (LM Studio, etc.) with one-click model detection.
  - **Cloud Optional**: Supports Google Gemini (`gemini-flash-lite-latest`, `gemini-3-flash-preview`, etc.) with optional live search grounding.
- **Real-Time Day/Night & Live 3D Weather**: Globe sky and lighting follow your real local clock, plus optional **Open-Meteo** live city weather syncing 3D clouds, rain, snow, storms, and fog (no API key needed).
- **Focus Study Buddy & To-Do List (`⏱ focus`)**: Built-in Pomodoro presets (`25m`, `50m`, `5m`, `15m`) + To-Do checklist where your chibi walks to their 3D desk and cheers you on when finished.
- **Compact Desktop Widget Mode (`◱ compact`)**: Shrinks the HUD and window into a clean corner companion while you work or game.
- **Hobby Packs**: Switch between **Gaming & Collectibles** (Steam Market CS2/TF2 + Pokémon TCG + Higher/Lower minigame), **Cozy & Trivia**, **Coding & Tech**, or **Music & Indie Art**.
- **In-World Music & Spotify Integration**: 8-step interactive 3D synthesizer/music machine plus optional Windows desktop Spotify now-playing detection & OAuth controls.
- **RAM-Only Personal Email Hub (`Mailbox`)**: Connect Gmail, Outlook (OAuth), Yahoo, or Custom IMAP/SMTP strictly **in RAM** — never written to disk — to summarize unread mail, draft replies for approval, or clear spam. See [SECURITY.md](SECURITY.md).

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
