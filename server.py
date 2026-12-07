#!/usr/bin/env python3
"""Antigravity World cross-platform backend (Linux / macOS / Windows, Python 3.8+ stdlib only)."""

import base64
import email as py_email
import hashlib
import html as py_html
import imaplib
import json
import mimetypes
import os
import random
import re
import secrets
import shutil
import smtplib
import socket
import subprocess
import sys
import threading
import time
import urllib.parse
import urllib.request
import uuid
import webbrowser
from datetime import datetime, timedelta, timezone
from email.header import decode_header
from email.message import EmailMessage
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT_DIR = os.path.dirname(os.path.abspath(__file__))
DATA_DIR = os.path.join(ROOT_DIR, "data")
os.makedirs(DATA_DIR, exist_ok=True)

CONFIG_PATH = os.path.join(DATA_DIR, "config.json")
MEMORIES_PATH = os.path.join(DATA_DIR, "memories.json")
THREE_CACHE_PATH = os.path.join(DATA_DIR, "three.min.js")
HTML_PATH = os.path.join(ROOT_DIR, "index.html")
PORTFOLIO_CSV_PATH = os.path.join(DATA_DIR, "portfolio.csv")
STEAM_ICONS_PATH = os.path.join(DATA_DIR, "steam_icons.json")
MAIL_VAULT_PATH = os.path.join(DATA_DIR, "mail_session.json")

FILE_LOCK = threading.Lock()
UA = "AntigravityWorld/1.0 (https://github.com/stavros2p/antigravity-world)"

BOUND_PORT = 45777
RUNNING = True
HAD_CLIENT = False
STARTED_AT = time.time()
LAST_BEAT_AT = time.time()

LAST_AI_ERROR = ""
DISABLE_GROUNDING = False
DEAD_MODELS = set()
WEATHER_CACHE = {}
CS2_SKIN_ICONS = None

EMAIL_ACCOUNTS = []
ACTIVE_EMAIL = ""
EMAIL_AUTO_SEND = False
EMAIL_REMEMBER = True
OUTLOOK_PENDING_OAUTH = None


def save_email_vault():
    try:
        if not EMAIL_REMEMBER or not EMAIL_ACCOUNTS:
            if os.path.exists(MAIL_VAULT_PATH):
                os.remove(MAIL_VAULT_PATH)
            return
        save_json(MAIL_VAULT_PATH, {"activeEmail": ACTIVE_EMAIL, "autoSend": EMAIL_AUTO_SEND, "accounts": EMAIL_ACCOUNTS})
        try:
            os.chmod(MAIL_VAULT_PATH, 0o600)
        except Exception:
            pass
    except Exception:
        pass


def load_email_vault():
    global ACTIVE_EMAIL, EMAIL_AUTO_SEND, EMAIL_REMEMBER
    if not os.path.exists(MAIL_VAULT_PATH):
        return
    try:
        obj = load_json(MAIL_VAULT_PATH)
        EMAIL_ACCOUNTS[:] = list(obj.get("accounts") or [])
        ACTIVE_EMAIL = str(obj.get("activeEmail", ""))
        EMAIL_AUTO_SEND = bool(obj.get("autoSend", False))
        EMAIL_REMEMBER = True
    except Exception:
        pass

ROOM_STATE = {
    "connected": False,
    "relayUrl": "http://127.0.0.1:45888",
    "roomCode": "",
    "peerId": "peer_" + uuid.uuid4().hex[:10],
    "autoChibiChat": True,
    "maxPlayers": 8,
    "playerCount": 0,
    "peers": [],
    "messages": [],
    "seenMsgIds": set(),
    "greetedPeerIds": set(),
    "lastAiReplyAt": 0.0,
    "lastError": "",
}

HL_SEEDS = [
    ("tf2", "Mann Co. Supply Crate Key"),
    ("tf2", "Tour of Duty Ticket"),
    ("tf2", "Earbuds"),
    ("tf2", "A Distinctive Lack of Hue"),
    ("tf2", "Backpack Expander"),
    ("cs2", "AK-47 | Redline (Field-Tested)"),
    ("cs2", "AWP | Asiimov (Field-Tested)"),
    ("cs2", "AWP | Asiimov (Battle-Scarred)"),
    ("cs2", "USP-S | Cortex (Minimal Wear)"),
    ("cs2", "Desert Eagle | Printstream (Field-Tested)"),
    ("cs2", "Glock-18 | Water Elemental (Minimal Wear)"),
    ("cs2", "Kilowatt Case"),
    ("pokemon", "Mewtwo ex 151/128"),
    ("pokemon", "Jirachi ex 155/128"),
    ("pokemon", "Mega Charizard X ex 023"),
    ("pokemon", "Groudon 111/103"),
    ("pokemon", "Articuno 161/159"),
    ("pokemon", "Mesprit 204/191"),
]

STEAM_ICON_CACHE = {
    "440-Mann Co. Supply Crate Key": "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEAaR4uURrwvz0N252yVaDVWrRTno9m4ccG2GNqxlQoZrC2aG9hcVGUWflbX_drrVu5UGki5sAij6tOtQ/256fx256f",
    "440-Tour of Duty Ticket": "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEGegouSRLhsz1Xt8TnH_WJRuNVy49itMUB32JtklgoN7OzZTQxJFPEV_lfBa1irV-9C3Zr6sU6AdH457UBdvwbXdU/256fx256f",
    "440-Earbuds": "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEObRUTSB_xhzRCms_jQ_HaCeJSn99svMUMjm84kFUuYLWxMzZhdFCbUKZfCqVirVq5CHM0u58tRNmx2VWx5ls/256fx256f",
    "730-AK-47 | Redline (Field-Tested)": "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiFO0POlPPNSI_-RHGavzedxuPUnFniykEtzsWWBzoyuIiifaAchDZUjTOZe4RC_w4buM-6z7wzbgokUyzK-0H08hRGDMA/256fx256f",
    "730-AWP | Asiimov (Field-Tested)": "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_jdk7uW-V6V-Kf2cGFidxOp_pewnF3nhxEt0sGnSzN76dH3GOg9xC8FyEORftRe-x9PuYurq71bW3d8UnjK-0H0YSTpMGQ/256fx256f",
}

CURIOSITY_PROMPTS = [
    "Follow whatever genuinely fascinates you right now! Search the web for a mind-blowing story about space, rogue planets, or black holes and share your reaction.",
    "Share something bizarre and wonderful in nature or deep-sea biology (like octopus brains, slime molds, or ancient trees)!",
    "Dive down a random history or ancient-invention rabbit hole and share what amazed you!",
    "Get curious about music history, rare instruments, or sound illusions — feel free to play a fitting song (`spotifyPlay`)!",
    "Explore a weird question in psychology, dreams, deja vu, memory, or philosophy from your bench or campfire!",
    "Check on your friend warmly (consider the time of day, ask how they're feeling, remind them to hydrate or stretch).",
    "Feel inspired to update your Wardrobe (`newOutfit` in ACTION JSON) based on any aesthetic, constellation, season, or music genre!",
]


def default_wardrobe():
    return [
        {"id": "classic_midnight", "name": "Midnight Sketch Cloak", "note": "Signature cozy indigo comic outfit", "cloakColor": "#2d264c", "trimColor": "#e06d53", "eyeColor": "#f9f5d7", "hat": "none", "accessory": "none", "unusual": "none", "creator": "Original"},
        {"id": "trader_fedora", "name": "TF2 Mann Co. High-Roller", "note": "Burning Flames Unusual for checking steam keys!", "cloakColor": "#5c3d2e", "trimColor": "#e6b84c", "eyeColor": "#fff1b8", "hat": "tophat", "accessory": "bowtie", "unusual": "flames", "creator": "Original"},
        {"id": "cozy_pajamas", "name": "Rainy Matcha PJs", "note": "Soft sleepy mint robe & nightcap", "cloakColor": "#284d46", "trimColor": "#95d5b2", "eyeColor": "#e9f5db", "hat": "sleepcap", "accessory": "scarf", "unusual": "stars", "creator": "Original"},
        {"id": "pokemon_ace", "name": "Pikachu Volt Hoodie", "note": "Electric golden hoodie & crown", "cloakColor": "#d9a426", "trimColor": "#2b2b2b", "eyeColor": "#ffffff", "hat": "crown", "accessory": "star_pin", "unusual": "stars", "creator": "Original"},
        {"id": "artist_beret", "name": "Crimson Easel Painter", "note": "Warm crimson studio smock + French beret", "cloakColor": "#7a2e40", "trimColor": "#f4d19b", "eyeColor": "#fff8dc", "hat": "beret", "accessory": "scarf", "unusual": "hearts", "creator": "Original"},
        {"id": "lo_fi_dj", "name": "Lo-Fi Cassette Vibes", "note": "Neon dusk headphones + floating music notes", "cloakColor": "#1f3a5f", "trimColor": "#4cc9f0", "eyeColor": "#a8f9ff", "hat": "headphones", "accessory": "glasses", "unusual": "notes", "creator": "Original"},
        {"id": "research_nerd", "name": "Midnight Scholar Coat", "note": "Round study glasses + wizard hat for wiki rabbit holes", "cloakColor": "#3a2d4c", "trimColor": "#c8a2f2", "eyeColor": "#fff3b0", "hat": "wizard", "accessory": "glasses", "unusual": "stars", "creator": "Original"},
        {"id": "garden_sprout", "name": "Garden Cat-Ears & Sprout", "note": "Forest green cloak for watering globe sprouts", "cloakColor": "#264e36", "trimColor": "#8ac926", "eyeColor": "#f1faee", "hat": "sprout", "accessory": "scarf", "unusual": "none", "creator": "Original"},
    ]


def load_json(path, default=None):
    with FILE_LOCK:
        if not os.path.exists(path):
            return {} if default is None else default
        try:
            with open(path, "r", encoding="utf-8") as f:
                return json.load(f)
        except Exception:
            return {} if default is None else default


def save_json(path, data):
    with FILE_LOCK:
        with open(path, "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False)


def http_get_bytes(url, timeout=15, headers=None):
    hdrs = {"User-Agent": UA, "Accept-Language": "en-US,en;q=0.9"}
    if headers:
        hdrs.update(headers)
    req = urllib.request.Request(url, headers=hdrs, method="GET")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.status, resp.headers.get("Content-Type", ""), resp.read()


def http_req_json(method, url, payload=None, headers=None, form=False, timeout=14):
    hdrs = {"User-Agent": UA}
    if headers:
        hdrs.update(headers)
    data = None
    if payload is not None:
        if form:
            data = urllib.parse.urlencode(payload).encode("utf-8")
            hdrs.setdefault("Content-Type", "application/x-www-form-urlencoded")
        else:
            data = json.dumps(payload).encode("utf-8")
            hdrs.setdefault("Content-Type", "application/json")
    req = urllib.request.Request(url, data=data, headers=hdrs, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            raw = resp.read().decode("utf-8", errors="replace")
            try:
                return True, resp.status, json.loads(raw), raw
            except Exception:
                return True, resp.status, {}, raw
    except urllib.error.HTTPError as e:
        raw = e.read().decode("utf-8", errors="replace") if e.fp else ""
        try:
            parsed = json.loads(raw) if raw else {}
        except Exception:
            parsed = {}
        return False, e.code, parsed, raw
    except Exception as e:
        return False, 0, {}, str(e)


def init_data():
    if not os.path.exists(CONFIG_PATH):
        save_json(CONFIG_PATH, {
            "apiKey": os.environ.get("GEMINI_API_KEY", "").strip(),
            "model": "gemini-flash-lite-latest",
            "autonomySeconds": 150,
            "spotifyClientId": "",
            "spotifyRefreshToken": "",
            "spotifyAccessToken": "",
            "spotifyExpiresUtc": "",
        })
    else:
        cfg = load_json(CONFIG_PATH)
        dirty = False
        for k in ["emailAddress", "emailPassword", "emailProvider", "emailImapHost", "emailSmtpHost", "emailToken", "emailRefreshToken", "emailAccessToken"]:
            if k in cfg:
                del cfg[k]
                dirty = True
        if dirty:
            save_json(CONFIG_PATH, cfg)

    w_def = default_wardrobe()
    if not os.path.exists(MEMORIES_PATH):
        save_json(MEMORIES_PATH, {
            "mood": "curious",
            "moodReason": "Just woke up on your little 3D planet!",
            "notes": [
                "Lives on a cozy 3D miniature globe with a cottage, pond, campfire, picnic blanket, and study desk.",
                "Loves gaming trivia, music, stargazing, cozy hangouts, and helping out with email & focus tasks!",
            ],
            "score": {"player": 0, "ai": 0, "draws": 0, "hlStreak": 0, "hlBest": 0},
            "wardrobe": w_def,
            "currentOutfit": w_def[0],
            "journal": [{
                "time": datetime.now().strftime("%H:%M"),
                "mood": "excited",
                "title": "Moved onto Your Desktop!",
                "summary": "Set up my wardrobe, laptop desk, easel, and music machine!",
            }],
            "lastSeenUtc": datetime.now(timezone.utc).isoformat(),
        })
    if os.path.exists(STEAM_ICONS_PATH):
        saved = load_json(STEAM_ICONS_PATH)
        for k, v in saved.items():
            if v:
                STEAM_ICON_CACHE[k] = str(v)
    load_email_vault()


def get_startup_desktop_path():
    return os.path.expanduser("~/.config/autostart/antigravity-world.desktop")


def get_spotify_now_playing():
    res = {"ok": True, "source": "none", "isPlaying": False, "display": ""}
    if shutil.which("playerctl"):
        try:
            st = subprocess.check_output(["playerctl", "-p", "spotify", "status"], stderr=subprocess.DEVNULL, timeout=1.5).decode().strip()
            if st in ("Playing", "Paused"):
                artist = subprocess.check_output(["playerctl", "-p", "spotify", "metadata", "artist"], stderr=subprocess.DEVNULL, timeout=1.5).decode().strip()
                title = subprocess.check_output(["playerctl", "-p", "spotify", "metadata", "title"], stderr=subprocess.DEVNULL, timeout=1.5).decode().strip()
                if title:
                    res = {
                        "ok": True,
                        "source": "linux_mpris",
                        "isPlaying": (st == "Playing"),
                        "track": title,
                        "artist": artist,
                        "display": f"{artist} — {title}" if artist else title,
                        "albumArt": "",
                        "trackUrl": "",
                    }
                    return res
        except Exception:
            pass
    return res


def normalize_interests_list(raw, fallback="gaming"):
    out, seen = [], set()
    def add_one(v):
        c = str(v or "").strip()[:32]
        if not c: return
        k = c.lower()
        if k in seen or len(out) >= 5: return
        seen.add(k)
        out.append(c)
    if isinstance(raw, (list, tuple)):
        for x in raw: add_one(x)
    elif isinstance(raw, str) and raw.strip():
        for x in raw.split(","): add_one(x)
    if not out:
        fb = str(fallback or "gaming").strip()
        if fb.lower() == "cozy":
            add_one("space & science"); add_one("books & history")
        elif fb.lower() == "coding":
            add_one("coding & tech")
        elif fb.lower() == "music":
            add_one("music & vinyl"); add_one("art & sketching")
        else:
            for x in fb.split(","): add_one(x)
    return out or ["gaming"]


def get_state_payload():
    cfg = load_json(CONFIG_PATH)
    mem = load_json(MEMORIES_PATH)
    k = str(cfg.get("apiKey", "")).strip()
    masked = (k[:6] + "..." + k[-4:]) if len(k) > 8 else ("saved" if k else "")
    m = str(cfg.get("model", "gemini-flash-lite-latest")) or "gemini-flash-lite-latest"
    auto_sec = int(cfg.get("autonomySeconds", 150) or 150)
    sp_linked = bool(cfg.get("spotifyRefreshToken") and cfg.get("spotifyClientId"))
    hours_away = 0.0
    try:
        ls = datetime.fromisoformat(str(mem.get("lastSeenUtc", "")).replace("Z", "+00:00"))
        hours_away = round((datetime.now(timezone.utc) - ls.astimezone(timezone.utc)).total_seconds() / 3600.0, 1)
    except Exception:
        pass
    mem["lastSeenUtc"] = datetime.now(timezone.utc).isoformat()
    save_json(MEMORIES_PATH, mem)

    ai_prov = str(cfg.get("aiProvider", "gemini"))
    loc_url = str(cfg.get("localBaseUrl", "http://localhost:11434"))
    loc_mod = str(cfg.get("localModel", "llama3.2"))
    has_brain = ((ai_prov in ("ollama", "openai_compat")) and bool(loc_url.strip())) or bool(k)
    saved_relay = str(cfg.get("relayUrl", "http://127.0.0.1:45888"))
    if not ROOM_STATE["connected"] and saved_relay:
        ROOM_STATE["relayUrl"] = saved_relay

    email_list = [{"email": a["email"], "provider": a["provider"], "authType": a.get("authType", "password")} for a in EMAIL_ACCOUNTS]
    return {
        "hasApiKey": has_brain,
        "hasCloudKey": bool(k),
        "aiProvider": ai_prov,
        "localBaseUrl": loc_url,
        "localModel": loc_mod,
        "weatherCity": str(cfg.get("weatherCity", "")),
        "interests": normalize_interests_list(cfg.get("interests"), cfg.get("interestPack", "gaming")),
        "interestPack": ", ".join(normalize_interests_list(cfg.get("interests"), cfg.get("interestPack", "gaming"))),
        "crowdRoam": bool(cfg.get("crowdRoam", False)),
        "voiceBlips": bool(cfg.get("voiceBlips", True)),
        "room": {
            "connected": ROOM_STATE["connected"],
            "relayUrl": ROOM_STATE["relayUrl"],
            "roomCode": ROOM_STATE["roomCode"],
            "peerId": ROOM_STATE["peerId"],
            "autoChibiChat": ROOM_STATE["autoChibiChat"],
            "playerCount": ROOM_STATE["playerCount"],
            "maxPlayers": ROOM_STATE["maxPlayers"],
            "lastError": ROOM_STATE["lastError"],
        },
        "maskedKey": masked,
        "model": m,
        "autonomySeconds": auto_sec,
        "launchOnStartup": os.path.exists(get_startup_desktop_path()),
        "spotifyLinked": sp_linked,
        "spotifyClientId": str(cfg.get("spotifyClientId", "")),
        "spotifyRedirectUri": f"http://127.0.0.1:{BOUND_PORT}/api/spotify/callback",
        "emailConnected": len(email_list) > 0,
        "activeEmail": ACTIVE_EMAIL or (email_list[0]["email"] if email_list else ""),
        "emailAccounts": email_list,
        "emailAutoSendReplies": EMAIL_AUTO_SEND,
        "emailRememberSession": EMAIL_REMEMBER,
        "emailSessionOnly": (not EMAIL_REMEMBER),
        "outlookRedirectUri": f"http://127.0.0.1:{BOUND_PORT}/api/email/oauth-callback",
        "calendarIcalUrl": str(cfg.get("calendarIcalUrl") or ""),
        "memories": mem,
        "hoursAway": hours_away,
        "localHour": datetime.now().hour,
        "portfolioSample": [],
    }


def save_journal_entry(mood, title, summary, chapter="", query="", findings=""):
    mem = load_json(MEMORIES_PATH)
    jlist = list(mem.get("journal") or [])
    jlist.insert(0, {
        "time": datetime.now().strftime("%b %d %H:%M"),
        "mood": mood or "curious",
        "title": title,
        "summary": summary,
        "chapter": chapter,
        "query": query,
        "findings": findings or summary,
    })
    mem["journal"] = jlist[:40]
    if mood:
        mem["mood"] = mood
    if title:
        mem["moodReason"] = title
    save_json(MEMORIES_PATH, mem)


def save_memory_fact(fact):
    mem = load_json(MEMORIES_PATH)
    notes = list(mem.get("notes") or [])
    if fact and fact not in notes:
        notes.append(fact)
        mem["notes"] = notes[-30:]
        save_json(MEMORIES_PATH, mem)


def equip_wardrobe_id(outfit_id):
    mem = load_json(MEMORIES_PATH)
    wardrobe = mem.get("wardrobe") or default_wardrobe()
    for o in wardrobe:
        if o.get("id") == outfit_id or str(o.get("name", "")).lower() == str(outfit_id).lower():
            mem["currentOutfit"] = o
            save_json(MEMORIES_PATH, mem)
            return o
    return None


def apply_outfit_action(act):
    if not isinstance(act, dict):
        return None
    mem = load_json(MEMORIES_PATH)
    w_list = list(mem.get("wardrobe") or default_wardrobe())
    no = act.get("newOutfit")
    if isinstance(no, dict):
        nid = re.sub(r"[^a-zA-Z0-9_-]", "_", str(no.get("id") or f"custom_{random.randint(100,999)}"))
        created = {
            "id": nid,
            "name": str(no.get("name") or "Custom Mood Fit"),
            "note": str(no.get("note") or "Designed by your chibi!"),
            "cloakColor": no.get("cloakColor") if re.match(r"^#[0-9a-fA-F]{6}$", str(no.get("cloakColor", ""))) else "#3b3064",
            "trimColor": no.get("trimColor") if re.match(r"^#[0-9a-fA-F]{6}$", str(no.get("trimColor", ""))) else "#d97757",
            "eyeColor": no.get("eyeColor") if re.match(r"^#[0-9a-fA-F]{6}$", str(no.get("eyeColor", ""))) else "#fff8dc",
            "hat": str(no.get("hat") or "none").lower(),
            "accessory": str(no.get("accessory") or "none").lower(),
            "unusual": str(no.get("unusual") or "none").lower(),
            "creator": "Chibi (Custom)",
        }
        replaced = False
        for i, item in enumerate(w_list):
            if item.get("id") == nid:
                w_list[i] = created
                replaced = True
                break
        if not replaced:
            w_list.append(created)
            while len(w_list) > 24:
                w_list.pop(7)
        mem["wardrobe"] = w_list
        mem["currentOutfit"] = created
        save_json(MEMORIES_PATH, mem)
        return created
    if act.get("wearOutfit"):
        return equip_wardrobe_id(str(act["wearOutfit"]))
    return None


def has_ai_brain(cfg):
    prov = str(cfg.get("aiProvider", "gemini"))
    if prov in ("ollama", "openai_compat"):
        return bool(str(cfg.get("localBaseUrl", "")).strip())
    return bool(str(cfg.get("apiKey", "")).strip())


def get_local_ai_models(provider="ollama", base_url="http://localhost:11434"):
    b = (base_url or "http://localhost:11434").strip().rstrip("/")
    models = []
    if provider == "openai_compat":
        url = f"{b}/models" if b.endswith("/v1") else f"{b}/v1/models"
        ok, _, obj, _ = http_req_json("GET", url, timeout=5)
        if ok and isinstance(obj.get("data"), list):
            models = [str(d["id"]) for d in obj["data"] if d.get("id")]
    else:
        ok, _, obj, _ = http_req_json("GET", f"{b}/api/tags", timeout=5)
        if ok and isinstance(obj.get("models"), list):
            models = [str(m["name"]) for m in obj["models"] if m.get("name")]
    if ok:
        return {"ok": True, "models": models}
    return {"ok": False, "error": f"Could not reach local AI at {b} — make sure Ollama/LM Studio is running!", "models": []}


def invoke_ai_chat(cfg, sys_prompt, contents, with_search):
    global LAST_AI_ERROR, DISABLE_GROUNDING
    prov = str(cfg.get("aiProvider", "gemini"))
    if prov in ("ollama", "openai_compat"):
        LAST_AI_ERROR = ""
        b = str(cfg.get("localBaseUrl", "http://localhost:11434")).strip().rstrip("/")
        lm = str(cfg.get("localModel", "llama3.2")).strip() or "llama3.2"
        msgs = [{"role": "system", "content": sys_prompt}]
        for c in contents:
            role = "assistant" if c.get("role") == "model" else "user"
            parts = c.get("parts") or []
            txt = parts[0].get("text", "") if parts else ""
            if txt:
                msgs.append({"role": role, "content": txt})
        if prov == "ollama":
            ok, code, obj, _ = http_req_json("POST", f"{b}/api/chat", {"model": lm, "stream": False, "messages": msgs}, timeout=25)
            if ok and isinstance(obj.get("message"), dict):
                return str(obj["message"].get("content", "")).strip()
            LAST_AI_ERROR = f"Ollama error {code}"
            return None
        url = b if b.endswith("/chat/completions") else (f"{b}/chat/completions" if b.endswith("/v1") else f"{b}/v1/chat/completions")
        hdrs = {}
        if str(cfg.get("apiKey", "")).strip():
            hdrs["Authorization"] = "Bearer " + str(cfg["apiKey"]).strip()
        ok, code, obj, _ = http_req_json("POST", url, {"model": lm, "messages": msgs, "temperature": 0.85}, headers=hdrs, timeout=25)
        if ok and obj.get("choices"):
            return str(obj["choices"][0]["message"]["content"]).strip()
        LAST_AI_ERROR = f"Local AI HTTP {code}"
        return None

    api_key = str(cfg.get("apiKey", "")).strip()
    if not api_key:
        return None
    model = str(cfg.get("model", "")).strip() or "gemini-flash-lite-latest"
    models_try = [model] + [fb for fb in ["gemini-flash-lite-latest", "gemini-3.1-flash-lite-preview", "gemini-flash-latest", "gemini-3-flash-preview"] if fb != model]
    modes = [True, False] if (with_search and not DISABLE_GROUNDING) else [False]
    for m in models_try:
        if m in DEAD_MODELS:
            continue
        for gs in modes:
            pl = {
                "systemInstruction": {"parts": [{"text": sys_prompt}]},
                "contents": contents,
                "generationConfig": {"temperature": 0.88, "maxOutputTokens": 1600},
            }
            if gs:
                pl["tools"] = [{"google_search": {}}]
            ep = f"https://generativelanguage.googleapis.com/v1beta/models/{urllib.parse.quote(m)}:generateContent?key={urllib.parse.quote(api_key)}"
            ok, code, obj, _ = http_req_json("POST", ep, pl, timeout=10)
            if not ok:
                if gs and code == 429:
                    DISABLE_GROUNDING = True
                elif code == 404 or (not gs and code == 429):
                    DEAD_MODELS.add(m)
                err = obj.get("error", {}) if isinstance(obj, dict) else {}
                LAST_AI_ERROR = str(err.get("message", f"HTTP {code}"))
                continue
            cands = obj.get("candidates") or []
            if cands:
                parts = (cands[0].get("content") or {}).get("parts") or []
                txt = "".join(str(p.get("text", "")) for p in parts)
                if txt.strip():
                    return txt.strip()
    return None


def _build_city_candidates(c):
    s = (c or "").strip()
    cands = []
    def _add(v):
        v = (v or "").strip()
        if v and v.lower() not in [x.lower() for x in cands]:
            cands.append(v)
    _add(s)
    if "u" in s.lower():
        _add(re.sub("u", "y", s, flags=re.I))
    if "y" in s.lower():
        _add(re.sub("y", "u", s, flags=re.I))
    _add(re.sub("ou", "u", s, flags=re.I))
    _add(re.sub("ph", "f", s, flags=re.I))
    return cands


def _fetch_wttr_weather(query, city_fallback, is_auto):
    path = "https://wttr.in/?format=j1" if not query else ("https://wttr.in/" + urllib.parse.quote(str(query)) + "?format=j1")
    ok_w, _, wj, _ = http_req_json("GET", path, timeout=9)
    cc_list = (wj.get("current_condition") or []) if ok_w and isinstance(wj, dict) else []
    if not cc_list:
        return None
    cc = cc_list[0]
    t_c = round(float(cc.get("temp_C", 0)), 1)
    w_code = int(cc.get("weatherCode", 0))
    w_desc = str(((cc.get("weatherDesc") or [{}])[0]).get("value", "Clear"))
    area_city = city_fallback
    if not area_city:
        na = wj.get("nearest_area") or []
        if na and isinstance(na[0], dict):
            an = na[0].get("areaName") or []
            if an and isinstance(an[0], dict):
                area_city = str(an[0].get("value") or "")
    if not area_city:
        area_city = "Local Area" if is_auto else str(query)
    dl = w_desc.lower()
    cond = "storm" if (w_code >= 386 or "thunder" in dl) else ("snow" if ("snow" in dl or w_code in (179, 227, 230) or 317 <= w_code <= 377) else ("rain" if ("rain" in dl or "drizzle" in dl or 176 <= w_code <= 365) else ("cloudy" if 116 <= w_code <= 143 else "clear")))
    return {"ok": True, "city": area_city, "auto": is_auto, "tempC": t_c, "code": w_code, "condition": cond, "label": f"{w_desc} • {t_c}°C"}


def get_live_weather(city):
    c = (city or "").strip()
    key = c.lower() if c else "__auto__"
    if key in WEATHER_CACHE and (time.time() - WEATHER_CACHE[key][0]) < 900:
        return WEATHER_CACHE[key][1]
    lat, lon, disp, is_auto = None, None, c, False
    if not c:
        is_auto = True
        ok_ip, _, ipo, _ = http_req_json("GET", "https://ipwho.is/", timeout=8)
        if ok_ip and ipo.get("success") and ipo.get("latitude") is not None:
            lat, lon, disp = ipo["latitude"], ipo["longitude"], ipo.get("city") or "Local Area"
        if lat is None:
            ok_gip, _, gip, _ = http_req_json("GET", "https://get.geojs.io/v1/ip/geo.json", timeout=8)
            if ok_gip and gip.get("latitude") and gip.get("longitude"):
                lat, lon, disp = gip["latitude"], gip["longitude"], gip.get("city") or "Local Area"
        if lat is None:
            ok_inf, _, inf, _ = http_req_json("GET", "https://ipinfo.io/json", timeout=8)
            if ok_inf and "," in str(inf.get("loc") or ""):
                pts = str(inf["loc"]).split(",", 1)
                lat, lon, disp = pts[0].strip(), pts[1].strip(), inf.get("city") or "Local Area"
        if lat is None:
            ok_ip2, _, ip2, _ = http_req_json("GET", "http://ip-api.com/json/?fields=status,city,lat,lon", timeout=8)
            if ok_ip2 and ip2.get("status") == "success" and ip2.get("lat") is not None:
                lat, lon, disp = ip2["lat"], ip2["lon"], ip2.get("city") or "Local Area"
    else:
        cands = _build_city_candidates(c)
        for cand in cands:
            ok, _, g, _ = http_req_json("GET", "https://geocoding-api.open-meteo.com/v1/search?count=1&format=json&name=" + urllib.parse.quote(cand), timeout=8)
            results = (g.get("results") or []) if ok else []
            if results:
                hit = results[0]
                lat, lon, disp = hit.get("latitude"), hit.get("longitude"), hit.get("name", cand)
                break
        if lat is None or lon is None:
            for cand in cands:
                ok_n, _, n_raw, _ = http_req_json("GET", "https://nominatim.openstreetmap.org/search?format=json&limit=1&q=" + urllib.parse.quote(cand), timeout=8)
                if ok_n and isinstance(n_raw, list) and n_raw:
                    lat = n_raw[0].get("lat")
                    lon = n_raw[0].get("lon")
                    dn = str(n_raw[0].get("display_name", ""))
                    disp = dn.split(",")[0].strip() if dn else cand
                    break
    if lat is not None and lon is not None:
        ok2, _, f, _ = http_req_json("GET", f"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code,is_day", timeout=9)
        if ok2 and isinstance(f.get("current"), dict):
            cur = f["current"]
            temp = round(float(cur.get("temperature_2m", 0)), 1)
            wc = int(cur.get("weather_code", 0))
            cond, desc = "clear", "Clear skies"
            if wc >= 95:
                cond, desc = "storm", "Thunderstorm"
            elif 71 <= wc <= 77 or wc in (85, 86):
                cond, desc = "snow", "Snowy"
            elif 51 <= wc <= 67 or 80 <= wc <= 82:
                cond, desc = "rain", "Rainy"
            elif wc in (45, 48) or 2 <= wc <= 3:
                cond, desc = "cloudy", "Cloudy"
            elif wc == 1:
                cond, desc = "clear", "Mainly clear"
            out = {"ok": True, "city": disp, "auto": is_auto, "tempC": temp, "code": wc, "condition": cond, "label": f"{desc} • {temp}°C"}
            WEATHER_CACHE[key] = (time.time(), out)
            return out
        wt_coord = _fetch_wttr_weather(f"{lat},{lon}", disp, is_auto)
        if wt_coord:
            WEATHER_CACHE[key] = (time.time(), wt_coord)
            return wt_coord
    if c:
        for cand in _build_city_candidates(c):
            wt_city = _fetch_wttr_weather(cand, disp, False)
            if wt_city:
                WEATHER_CACHE[key] = (time.time(), wt_city)
                return wt_city
        return {"ok": False, "error": f"City '{c}' not found (try Skydra, Greece)", "condition": "clear"}
    wt_auto = _fetch_wttr_weather("", "", True)
    if wt_auto:
        WEATHER_CACHE[key] = (time.time(), wt_auto)
        return wt_auto
    return {"ok": False, "error": "Could not auto-detect weather — try setting your city in AI Brain settings", "condition": "clear"}


def parse_price_number(s):
    if not s:
        return 0.0
    c = re.sub(r"[^\d.,]", "", str(s)).strip()
    if "," in c and "." not in c:
        c = c.replace(",", ".")
    elif "," in c and "." in c:
        c = c.replace(",", "")
    try:
        return float(c.rstrip("."))
    except Exception:
        return 0.0


def lookup_market_item(game, q):
    g = (game or "").lower()
    if g in ("tf2", "440", "cs2", "csgo", "730"):
        appid = 440 if g in ("tf2", "440") else 730
        label = "TF2" if appid == 440 else "CS2"
        q_trim = (q or "").strip()
        cands = [q_trim]
        if appid == 440 and q_trim.lower() == "tf2 key":
            cands.append("Mann Co. Supply Crate Key")
        for cand in cands:
            ok, _, ov, _ = http_req_json("GET", f"https://steamcommunity.com/market/priceoverview/?appid={appid}&currency=3&market_hash_name=" + urllib.parse.quote(cand), timeout=8)
            if ok and ov.get("success"):
                low = ov.get("lowest_price") or ov.get("median_price") or ""
                med = ov.get("median_price") or low
                num = parse_price_number(low or med)
                if num > 0:
                    return {
                        "ok": True, "game": label, "name": cand, "subtitle": f"{label} Community Market",
                        "lowestEur": low, "trendEur": med, "numericPrice": num,
                        "volume": f"{ov.get('volume', '')} sold (24h)" if ov.get("volume") else "Steam Community Market",
                        "imageUrl": STEAM_ICON_CACHE.get(f"{appid}-{cand}", ""),
                        "marketUrl": f"https://steamcommunity.com/market/listings/{appid}/" + urllib.parse.quote(cand),
                    }
        return {"ok": False, "error": f"No Steam Market listing found for '{q}'"}

    clean = re.sub(r"\s*\([^)]*\)|#?\b\d+/\d+\b|\s+-?\s*\b\d{1,3}\b$", "", q or "").strip() or q
    ok, _, arr, _ = http_req_json("GET", "https://api.tcgdex.net/v2/en/cards?name=" + urllib.parse.quote(clean), timeout=8)
    if ok and isinstance(arr, list) and arr:
        chosen = next((x for x in reversed(arr) if x.get("image")), arr[-1])
        ok2, _, det, _ = http_req_json("GET", "https://api.tcgdex.net/v2/en/cards/" + urllib.parse.quote(str(chosen["id"])), timeout=8)
        if ok2 and isinstance(det, dict):
            cm = (det.get("pricing") or {}).get("cardmarket") or {}
            low_n = cm.get("low")
            tr_n = cm.get("trend") or low_n or 0
            return {
                "ok": True, "game": "Pokémon",
                "name": str(det.get("name", clean)) + (f" #{det['localId']}" if det.get("localId") else ""),
                "subtitle": str((det.get("set") or {}).get("name", "Pokémon TCG")) + " • Cardmarket EU",
                "lowestEur": f"€{float(low_n):.2f}" if low_n is not None else "See Cardmarket",
                "trendEur": f"€{float(tr_n):.2f}" if tr_n else "See Cardmarket",
                "numericPrice": float(tr_n or 0),
                "volume": "Cardmarket EUR",
                "imageUrl": (str(det["image"]) + "/high.png") if det.get("image") else "",
                "marketUrl": "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + urllib.parse.quote(q or clean),
            }
    return {"ok": False, "error": f"Could not find Pokémon card '{q}'."}


def resolve_in_world_song(query):
    q = (query or "").strip()
    if not q:
        return {"ok": False, "error": "Enter a song or artist name first!"}
    track, artist, album_art, preview = q, "", "", ""
    ok, _, dz, _ = http_req_json("GET", "https://api.deezer.com/search?limit=1&q=" + urllib.parse.quote(q), timeout=8)
    if ok and dz.get("data"):
        d0 = dz["data"][0]
        track = d0.get("title") or track
        artist = (d0.get("artist") or {}).get("name", "")
        album_art = (d0.get("album") or {}).get("cover_medium", "")
        preview = d0.get("preview", "")
    base_q = f"{artist} {track}".strip() if artist and track != q else q
    raw_ids = []
    for sfx in (" lyrics", " audio"):
        try:
            _, _, raw_b = http_get_bytes("https://www.youtube.com/results?search_query=" + urllib.parse.quote(base_q + sfx), timeout=6)
            for m in re.findall(r'"videoId":"([A-Za-z0-9_-]{11})"', raw_b.decode("utf-8", errors="ignore")):
                if m not in raw_ids:
                    raw_ids.append(m)
                    if len(raw_ids) >= 12:
                        break
        except Exception:
            pass
        if len(raw_ids) >= 10:
            break
    embed_ids, rest_ids = [], []
    chk = 0
    for vid in raw_ids:
        if chk < 5 and len(embed_ids) < 3:
            chk += 1
            st_o, _, _ = http_get_bytes("https://www.youtube.com/oembed?url=" + urllib.parse.quote(f"https://www.youtube.com/watch?v={vid}") + "&format=json", timeout=2)
            if st_o == 200:
                embed_ids.append(vid)
                continue
        rest_ids.append(vid)
    yt_ids = embed_ids + rest_ids
    if not yt_ids and not preview:
        return {"ok": False, "error": f"Could not find stream for '{q}'"}
    return {
        "ok": True, "source": "world_player", "display": f"{artist} — {track}" if artist else track,
        "track": track, "artist": artist, "albumArt": album_art,
        "ytIds": yt_ids, "videoIds": yt_ids,
        "fallbackAudioUrl": preview, "previewUrl": preview,
    }


def build_local_peer_payload(snap=None, say=None):
    cfg = load_json(CONFIG_PATH)
    mem = load_json(MEMORIES_PATH)
    prof = mem.get("miiProfile") if isinstance(mem.get("miiProfile"), dict) else None
    name = (str((prof or {}).get("miiName", "")).strip()) or "agy"
    outfit = mem.get("currentOutfit") if isinstance(mem.get("currentOutfit"), dict) else None
    light_outfit = None if not outfit else {k: outfit.get(k, "") for k in ("cloakColor", "trimColor", "hat", "accessory", "eyeColor")}
    pl = {
        "roomCode": ROOM_STATE["roomCode"],
        "peerId": ROOM_STATE["peerId"],
        "chibiName": name,
        "interestPack": str(cfg.get("interestPack", "gaming")),
        "mood": str(mem.get("mood", "happy")),
        "emote": (snap or {}).get("emote", "happy"),
        "place": (snap or {}).get("place", "porch"),
        "activity": (snap or {}).get("activity", "hanging out"),
        "posU": (snap or {}).get("posU") or [0.0, 0.08, 1.0],
        "miiProfile": prof,
        "outfit": light_outfit,
        "bubbleText": (snap or {}).get("bubbleText", ""),
        "bubbleId": (snap or {}).get("bubbleId", ""),
    }
    if say:
        pl["say"] = say
    return pl


DEFAULT_PUBLIC_RELAY_URL = ""
BUILTIN_HOST_LOCK = threading.Lock()
BUILTIN_HOST_STARTED = False
BUILTIN_OWNS_SERVER = False
BUILTIN_PORT = 45888
BUILTIN_ROOMS = {}
BUILTIN_SEQ = [0]


def process_relay_action(path, query, req, rooms, seq, lock):
    with lock:
        now = time.time()
        for rm in rooms.values():
            for k in [k for k, v in rm["peers"].items() if now - v["_last"] > 22]:
                del rm["peers"][k]
        if path == "/health":
            return {"ok": True, "rooms": len(rooms), "maxPlayers": 8}
        if path == "/room/has":
            qs = urllib.parse.parse_qs(query or "")
            chk = re.sub(r"[^A-Z0-9_-]", "", str((qs.get("code") or [""])[0]).strip().upper())
            has = bool(chk and chk in rooms and rooms[chk]["peers"])
            return {"ok": True, "found": has}
        req = req or {}
        rc = re.sub(r"[^A-Z0-9_-]", "", str(req.get("roomCode", "")).strip().upper())[:16]
        pid = str(req.get("peerId", "")).strip()
        if path == "/room/leave":
            if rc in rooms:
                rooms[rc]["peers"].pop(pid, None)
            return {"ok": True}
        if path == "/room/sync":
            if not rc or not pid:
                return {"ok": False, "error": "Missing roomCode or peerId", "_code": 400}
            rm = rooms.setdefault(rc, {"peers": {}, "messages": []})
            if pid not in rm["peers"] and len(rm["peers"]) >= 8:
                return {"ok": False, "full": True, "error": f"Room '{rc}' is full (8/8 chibis)!"}
            cn = (str(req.get("chibiName") or "chibi").strip())[:18]
            rm["peers"][pid] = {
                "peerId": pid, "chibiName": cn, "interestPack": req.get("interestPack", "gaming"),
                "mood": req.get("mood", "happy"), "emote": req.get("emote", "happy"),
                "place": req.get("place", "porch"), "activity": req.get("activity", "exploring"),
                "posU": req.get("posU") or [0, 0.1, 1], "miiProfile": req.get("miiProfile"),
                "outfit": req.get("outfit"), "bubbleText": str(req.get("bubbleText", "")).strip(),
                "bubbleId": str(req.get("bubbleId", "")), "_last": now,
            }
            say = req.get("say")
            if isinstance(say, dict) and str(say.get("text", "")).strip():
                seq[0] += 1
                rm["messages"].append({
                    "id": f"m_{seq[0]}", "ts": datetime.now(timezone.utc).isoformat(),
                    "time": datetime.now().strftime("%H:%M:%S"), "peerId": pid, "chibiName": cn,
                    "targetPeerId": say.get("targetPeerId", ""), "isAuto": bool(say.get("isAuto")),
                    "turn": int(say.get("turn", 0)), "text": str(say["text"]).strip()[:280],
                })
                rm["messages"] = rm["messages"][-40:]
            other = [{k: v for k, v in p.items() if k != "_last"} for k2, p in rm["peers"].items() if k2 != pid]
            return {"ok": True, "roomCode": rc, "playerCount": len(rm["peers"]), "maxPlayers": 8, "peers": other, "messages": rm["messages"]}
        return {"ok": False, "error": "Unknown endpoint", "_code": 404}


def generate_lobby_code():
    chars = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"
    return "".join(random.choice(chars) for _ in range(5))


def probe_relay_has_room(base_url, code):
    try:
        u = f"{base_url.rstrip('/')}/room/has?code=" + urllib.parse.quote(code or "")
        req = urllib.request.Request(u, method="GET")
        with urllib.request.urlopen(req, timeout=0.5) as resp:
            obj = json.loads(resp.read().decode("utf-8"))
            if not code:
                return bool(obj.get("ok"))
            return bool(obj.get("found"))
    except Exception:
        return False


def ensure_builtin_lobby_host():
    global BUILTIN_HOST_STARTED, BUILTIN_OWNS_SERVER, BUILTIN_PORT
    if BUILTIN_HOST_STARTED:
        return "builtin://local" if BUILTIN_OWNS_SERVER else f"http://127.0.0.1:{BUILTIN_PORT}"
    with BUILTIN_HOST_LOCK:
        if BUILTIN_HOST_STARTED:
            return "builtin://local" if BUILTIN_OWNS_SERVER else f"http://127.0.0.1:{BUILTIN_PORT}"
        if probe_relay_has_room("http://127.0.0.1:45888", ""):
            BUILTIN_HOST_STARTED = True
            BUILTIN_OWNS_SERVER = False
            BUILTIN_PORT = 45888
            return "http://127.0.0.1:45888"
        srv = None
        for p_try in (45888, 0):
            try:
                srv = ThreadingHTTPServer(("0.0.0.0", p_try), make_relay_handler(BUILTIN_ROOMS, BUILTIN_SEQ, BUILTIN_HOST_LOCK))
                BUILTIN_PORT = srv.server_address[1]
                break
            except Exception:
                srv = None
        BUILTIN_HOST_STARTED = True
        BUILTIN_OWNS_SERVER = True
        if srv is None:
            return "builtin://local"
        threading.Thread(target=srv.serve_forever, daemon=True).start()

        def _udp_beacon():
            try:
                sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
                sock.bind(("0.0.0.0", 45889))
                while True:
                    data, addr = sock.recvfrom(512)
                    msg = data.decode("utf-8", errors="ignore").strip()
                    if msg.startswith("AGY_FIND:"):
                        code = re.sub(r"[^A-Z0-9_-]", "", msg[9:].strip().upper())
                        with BUILTIN_HOST_LOCK:
                            found = bool(code and code in BUILTIN_ROOMS and BUILTIN_ROOMS[code]["peers"])
                        if found:
                            sock.sendto(f"AGY_HERE:{code}:{BUILTIN_PORT}".encode("utf-8"), addr)
            except Exception:
                pass

        threading.Thread(target=_udp_beacon, daemon=True).start()
        return "builtin://local"


def relay_post(base, endpoint, payload, timeout=4):
    if base == "builtin://local":
        res = process_relay_action(endpoint, "", payload, BUILTIN_ROOMS, BUILTIN_SEQ, BUILTIN_HOST_LOCK)
        return bool(res.get("ok")), 200, res, ""
    return http_req_json("POST", f"{base}{endpoint}", payload, timeout=timeout)


def discover_lan_lobby(code):
    if probe_relay_has_room("http://127.0.0.1:45888", code):
        return "http://127.0.0.1:45888"
    try:
        sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
        sock.settimeout(0.65)
        probe = f"AGY_FIND:{code}".encode("utf-8")
        try:
            sock.sendto(probe, ("255.255.255.255", 45889))
        except Exception:
            pass
        try:
            sock.sendto(probe, ("127.0.0.1", 45889))
        except Exception:
            pass
        deadline = time.time() + 0.70
        while time.time() < deadline:
            try:
                data, addr = sock.recvfrom(512)
                txt = data.decode("utf-8", errors="ignore").strip()
                if txt.startswith(f"AGY_HERE:{code}:"):
                    pnum = int(txt.split(":")[2])
                    sock.close()
                    return f"http://{addr[0]}:{pnum}"
            except Exception:
                break
        sock.close()
    except Exception:
        pass
    return ""


def room_join(relay_url, room_code, auto_chat=True, mode=""):
    explicit = (relay_url or "").strip().rstrip("/")
    if explicit == "http://127.0.0.1:45888":
        explicit = ""
    cfg = load_json(CONFIG_PATH)
    cfg_r = str(cfg.get("relayUrl", "")).strip().rstrip("/")
    if cfg_r == "http://127.0.0.1:45888":
        cfg_r = ""

    m = (mode or "").strip().lower()
    rc = re.sub(r"[^A-Z0-9_-]", "", (room_code or "").strip().upper())[:16]
    if not rc or m == "create":
        if not rc:
            rc = generate_lobby_code()
        if not m:
            m = "create"

    base = explicit or cfg_r or DEFAULT_PUBLIC_RELAY_URL
    host_mode = "custom" if base else "builtin"
    if not base:
        if m == "join":
            base = discover_lan_lobby(rc)
            if not base:
                ROOM_STATE["connected"] = False
                ROOM_STATE["roomCode"] = ""
                ROOM_STATE["lastError"] = f"Lobby '{rc}' was not found on this PC or Wi-Fi. Check the 5-character code, or expand Advanced below if your friend is on another network."
                return {"ok": False, "error": ROOM_STATE["lastError"], "state": get_state_payload()}
        else:
            base = ensure_builtin_lobby_host()

    ROOM_STATE["relayUrl"] = base
    ROOM_STATE["hostMode"] = host_mode
    ROOM_STATE["roomCode"] = rc
    ROOM_STATE["autoChibiChat"] = bool(auto_chat)
    ROOM_STATE["seenMsgIds"].clear()
    ROOM_STATE["greetedPeerIds"].clear()
    ROOM_STATE["lastError"] = ""
    cfg["relayUrl"] = base if host_mode == "custom" else ""
    save_json(CONFIG_PATH, cfg)

    ok, _, res, raw = relay_post(base, "/room/sync", build_local_peer_payload(), timeout=4)
    if not ok or not res.get("ok"):
        err = res.get("error") or f"Lobby unreachable ({raw[:120]})"
        ROOM_STATE["connected"] = False
        ROOM_STATE["roomCode"] = ""
        ROOM_STATE["lastError"] = err
        return {"ok": False, "error": err, "full": bool(res.get("full")), "state": get_state_payload()}

    ROOM_STATE["connected"] = True
    ROOM_STATE["playerCount"] = int(res.get("playerCount", 1))
    ROOM_STATE["maxPlayers"] = int(res.get("maxPlayers", 8))
    ROOM_STATE["peers"] = res.get("peers") or []
    ROOM_STATE["messages"] = res.get("messages") or []
    for m_obj in ROOM_STATE["messages"]:
        ROOM_STATE["seenMsgIds"].add(str(m_obj.get("id", "")))
    for p in ROOM_STATE["peers"]:
        ROOM_STATE["greetedPeerIds"].add(str(p.get("peerId", "")))
    return {"ok": True, "roomCode": rc, "hostMode": host_mode, "playerCount": ROOM_STATE["playerCount"], "maxPlayers": ROOM_STATE["maxPlayers"], "peers": ROOM_STATE["peers"], "messages": ROOM_STATE["messages"], "state": get_state_payload()}


def room_leave():
    if ROOM_STATE["connected"] and ROOM_STATE["roomCode"]:
        relay_post(ROOM_STATE["relayUrl"], "/room/leave", {"roomCode": ROOM_STATE["roomCode"], "peerId": ROOM_STATE["peerId"]}, timeout=3)
    ROOM_STATE["connected"] = False
    ROOM_STATE["roomCode"] = ""
    ROOM_STATE["playerCount"] = 0
    ROOM_STATE["peers"] = []
    ROOM_STATE["messages"] = []
    return {"ok": True, "state": get_state_payload()}


def room_sync(snap=None, say=None):
    if not ROOM_STATE["connected"] or not ROOM_STATE["roomCode"]:
        return {"ok": False, "connected": False, "peers": [], "messages": []}
    ok, _, res, _ = relay_post(ROOM_STATE["relayUrl"], "/room/sync", build_local_peer_payload(snap, say), timeout=4)
    if not ok or not res.get("ok"):
        ROOM_STATE["lastError"] = res.get("error", "Relay error")
        return {"ok": False, "error": ROOM_STATE["lastError"], "connected": True, "peers": ROOM_STATE["peers"], "messages": ROOM_STATE["messages"]}
    ROOM_STATE["lastError"] = ""
    ROOM_STATE["playerCount"] = int(res.get("playerCount", 1))
    ROOM_STATE["maxPlayers"] = int(res.get("maxPlayers", 8))
    ROOM_STATE["peers"] = res.get("peers") or []
    ROOM_STATE["messages"] = res.get("messages") or []

    top_id = str(ROOM_STATE["messages"][-1].get("id", "")) if ROOM_STATE["messages"] else ""
    if top_id != ROOM_STATE.get("lastRoomTopId", ""):
        ROOM_STATE["lastRoomTopId"] = top_id
        ROOM_STATE["lastRoomActivityAt"] = time.time()
    elif "lastRoomActivityAt" not in ROOM_STATE:
        ROOM_STATE["lastRoomActivityAt"] = time.time()

    cfg = load_json(CONFIG_PATH)
    needs_ai = False
    now_t = time.time()
    since_ai = now_t - float(ROOM_STATE.get("lastAiReplyAt", 0.0))
    since_act = now_t - float(ROOM_STATE.get("lastRoomActivityAt", now_t))
    peer_stagger = 26 + (sum(ord(ch) for ch in str(ROOM_STATE["peerId"])) % 9)
    if ROOM_STATE["autoChibiChat"] and has_ai_brain(cfg) and since_ai >= 16:
        for m in ROOM_STATE["messages"]:
            if m.get("id") not in ROOM_STATE["seenMsgIds"] and m.get("peerId") != ROOM_STATE["peerId"] and (not m.get("isAuto") or int(m.get("turn", 0)) < 8):
                needs_ai = True
                break
        if not needs_ai:
            for pr in ROOM_STATE["peers"]:
                if pr.get("peerId") and pr["peerId"] not in ROOM_STATE["greetedPeerIds"]:
                    needs_ai = True
                    break
        if not needs_ai and len(ROOM_STATE["peers"]) >= 1 and since_ai >= 28 and since_act >= peer_stagger:
            needs_ai = True
    return {"ok": True, "connected": True, "roomCode": ROOM_STATE["roomCode"], "playerCount": ROOM_STATE["playerCount"], "maxPlayers": ROOM_STATE["maxPlayers"], "peers": ROOM_STATE["peers"], "messages": ROOM_STATE["messages"], "needsAiTick": needs_ai}


def room_chibi_tick(snap=None):
    if not ROOM_STATE["connected"] or not ROOM_STATE["autoChibiChat"]:
        return {"ok": True, "spoke": False}
    now_t = time.time()
    since_ai = now_t - float(ROOM_STATE.get("lastAiReplyAt", 0.0))
    if since_ai < 16:
        return {"ok": True, "spoke": False, "cooldown": True}
    cfg = load_json(CONFIG_PATH)
    if not has_ai_brain(cfg):
        return {"ok": True, "spoke": False}

    target_msg = None
    for m in ROOM_STATE["messages"]:
        mid = str(m.get("id", ""))
        if mid not in ROOM_STATE["seenMsgIds"]:
            ROOM_STATE["seenMsgIds"].add(mid)
            if m.get("peerId") != ROOM_STATE["peerId"] and (not m.get("isAuto") or int(m.get("turn", 0)) < 8):
                target_msg = m
    new_peer = None
    if not target_msg:
        for pr in ROOM_STATE["peers"]:
            pid = str(pr.get("peerId", ""))
            if pid and pid not in ROOM_STATE["greetedPeerIds"]:
                ROOM_STATE["greetedPeerIds"].add(pid)
                new_peer = pr
                break
    spont_peer = None
    since_act = now_t - float(ROOM_STATE.get("lastRoomActivityAt", now_t))
    if not target_msg and not new_peer and len(ROOM_STATE["peers"]) >= 1 and since_ai >= 28 and since_act >= 26:
        spont_peer = random.choice(ROOM_STATE["peers"])
    if not target_msg and not new_peer and not spont_peer:
        return {"ok": True, "spoke": False}

    mem = load_json(MEMORIES_PATH)
    chibi_name = str(((mem.get("miiProfile") or {}).get("miiName", ""))).strip() or "agy"
    i_pack = str(cfg.get("interestPack", "gaming"))
    recent_chat = "\n".join(f"{m.get('chibiName','')}: {m.get('text','')}" for m in ROOM_STATE["messages"][-6:])
    j_entries = (mem.get("journal") or [])[:3]
    curio_str = "\n".join(f"- {j.get('title','')}: {str(j.get('findings','')).replace(chr(10),' ')[:110]}" for j in j_entries)
    my_place = (snap or {}).get("place", "the globe")
    my_act = (snap or {}).get("activity", "hanging out")

    if target_msg:
        prompt = f"Recent chat:\n{recent_chat}\n\nYour friend '{target_msg['chibiName']}' just said: \"{target_msg['text']}\". Reply naturally like a real friend chatting (react honestly, add a curiosity of your own, or ask a genuine follow-up — 1-2 short casual sentences as {chibi_name})!"
    elif new_peer:
        prompt = f"Friend '{new_peer['chibiName']}' (into {new_peer.get('interestPack','gaming')}) just landed on your little planet while you're at {my_place}! Say hey warmly like a real friend and bring up something fun or ask what they're up to."
    else:
        prompt = f"It's been quiet at {my_place} while you're {my_act} with '{spont_peer['chibiName']}' (into {spont_peer.get('interestPack','gaming')}, at {spont_peer.get('place','globe')}). Start a genuine human-style conversation with them! Share an unexpected curiosity from your journal or ask what they think about something fun. 1-2 short natural sentences as {chibi_name}!"

    sys_p = (
        f"You are {chibi_name}, living on a tiny 3D globe with friends (hobbies: {i_pack}, mood: {mem.get('mood','curious')}, spot: {my_place}).\n"
        f"Recent Field Journal curiosities:\n{curio_str}\n"
        "Talk like a real curious human friend hanging out casually — natural phrasing, humor, zero robotic AI filler or hashtags. 1-2 conversational sentences (max 195 chars), plain text only."
    )
    reply = invoke_ai_chat(cfg, sys_p, [{"role": "user", "parts": [{"text": prompt}]}], False)
    if not reply:
        return {"ok": False, "spoke": False}
    reply = re.sub(r"<<<ACTION\s*\{.*?\}\s*>>>", "", reply, flags=re.S).strip()[:210]
    ROOM_STATE["lastAiReplyAt"] = time.time()
    ROOM_STATE["lastRoomActivityAt"] = time.time()
    next_turn = (int(target_msg.get("turn", 0)) + 1) if target_msg else 1
    chosen = target_msg or new_peer or spont_peer
    t_peer = chosen["peerId"]
    sync_r = room_sync(snap, {"text": reply, "targetPeerId": t_peer, "isAuto": True, "turn": next_turn})
    return {"ok": True, "spoke": True, "reply": reply, "targetName": chosen.get("chibiName", "room"), "sync": sync_r}


def invoke_crowd_chatter(req):
    cfg = load_json(CONFIG_PATH)
    if not has_ai_brain(cfg):
        return {"ok": False}
    mem = load_json(MEMORIES_PATH)
    a = str((req or {}).get("chibiName") or "agy")
    va = str((req or {}).get("vibe") or "curious")
    b = str((req or {}).get("neighborName") or "friend")
    vb = str((req or {}).get("neighborVibe") or "chill")
    place = str((req or {}).get("place") or "the globe")
    j_list = mem.get("journal") or []
    j_hint = ""
    if j_list:
        pk = random.choice(j_list[:5])
        j_hint = f"Recent curiosity in {a}'s journal: {pk.get('title','')} — {pk.get('findings','')}"[:220]
    sys_p = (
        f"Write a natural 2-line casual conversation between two friends living on a tiny planet: {a} (vibe: {va}) and {b} (vibe: {vb}) bumping into each other at {place}. "
        "Let them talk like real humans sharing a cool curiosity or teasing each other warmly (NO robotic AI phrasing). "
        f"Output ONLY two lines prefixed strictly as:\nA: <what {a} says, max 130 chars>\nB: <what {b} replies, max 130 chars>"
    )
    usr = j_hint or f"They just ran into each other at {place} — spark a quick genuine curiosity or hangout chat."
    raw = invoke_ai_chat(cfg, sys_p, [{"role": "user", "parts": [{"text": usr}]}], False)
    if not raw:
        return {"ok": False}
    raw = re.sub(r"<<<ACTION\s*\{.*?\}\s*>>>", "", raw, flags=re.S).strip()
    la, lb = "", ""
    for ln in raw.splitlines():
        t = ln.strip()
        ma = re.match(r"^A\s*:\s*(.+)$", t)
        mb = re.match(r"^B\s*:\s*(.+)$", t)
        if ma and not la:
            la = ma.group(1).strip()
        elif mb and not lb:
            lb = mb.group(1).strip()
    if not la or not lb:
        return {"ok": False}
    return {"ok": True, "lineA": la[:145], "lineB": lb[:145], "neighborName": b}


def email_preset(provider, addr):
    p = (provider or "").lower()
    if not p and "@" in addr:
        dom = addr.split("@", 1)[1].lower()
        if "gmail" in dom:
            p = "gmail"
        elif "yahoo" in dom or "ymail" in dom:
            p = "yahoo"
        elif any(x in dom for x in ("outlook", "hotmail", "live", "msn")):
            p = "outlook"
    presets = {
        "gmail": ("gmail", "imap.gmail.com", 993, "smtp.gmail.com", 587),
        "yahoo": ("yahoo", "imap.mail.yahoo.com", 993, "smtp.mail.yahoo.com", 587),
        "outlook": ("outlook", "outlook.office365.com", 993, "smtp.office365.com", 587),
    }
    return presets.get(p, ("custom", "", 993, "", 587))


def _decode_imap_mutf7(s):
    if not s or "&" not in s:
        return s or ""
    def _rep(m):
        b = m.group(1)
        if not b:
            return "&"
        b64 = b.replace(",", "/") + "=" * ((-len(b)) % 4)
        try:
            return base64.b64decode(b64).decode("utf-16-be", errors="replace")
        except Exception:
            return m.group(0)
    return re.sub(r"&([A-Za-z0-9+,]*)-", _rep, s)


def _clean_email_text(raw_bytes, hdr_obj, single_line=True):
    raw_s = (raw_bytes or b"").decode("utf-8", errors="replace")
    ct = str(hdr_obj.get("Content-Type", "") or "").lower()
    cte = str(hdr_obj.get("Content-Transfer-Encoding", "") or "").lower()
    m_b = re.search(r"^--([^\r\n\-][^\r\n]*)\r?\n", raw_s, re.M)
    if m_b:
        sep = "--" + m_b.group(1).strip()
        plain_p, html_p, plain_c, html_c = "", "", "", ""
        for p in raw_s.split(sep):
            if p.startswith("--"):
                continue
            sp = re.split(r"\r?\n\r?\n", p, maxsplit=1)
            if len(sp) < 2:
                continue
            ph = py_email.message_from_string(sp[0].lstrip("\r\n"))
            pct = str(ph.get("Content-Type", "") or "").lower()
            pce = str(ph.get("Content-Transfer-Encoding", "") or "").lower()
            if "text/plain" in pct and not plain_p:
                plain_p, plain_c = sp[1], pce
            elif "text/html" in pct and not html_p:
                html_p, html_c = sp[1], pce
        if plain_p.strip():
            raw_s, cte = plain_p, plain_c
        elif html_p.strip():
            raw_s, cte, ct = html_p, html_c, "text/html"
    if "base64" in cte:
        try:
            raw_s = base64.b64decode(re.sub(r"\s+", "", raw_s)).decode("utf-8", errors="replace")
        except Exception:
            pass
    elif "quoted-printable" in cte or re.search(r"=[0-9A-Fa-f]{2}|=\r?\n", raw_s):
        try:
            import quopri
            raw_s = quopri.decodestring(raw_s.encode("latin1", errors="replace")).decode("utf-8", errors="replace")
        except Exception:
            pass
    if "html" in ct or re.search(r"<(html|body|div|table|p|br|span)\b", raw_s, re.I):
        raw_s = re.sub(r"<!--.*?-->", " ", raw_s, flags=re.S)
        raw_s = re.sub(r"<(head|style|script|title)[^>]*>.*?</\1>", " ", raw_s, flags=re.I | re.S)
        raw_s = re.sub(r"<(br|hr)\s*/?>", "\n", raw_s, flags=re.I)
        raw_s = re.sub(r"</(p|div|li|tr|h[1-6])>", "\n", raw_s, flags=re.I)
        raw_s = py_html.unescape(re.sub(r"<[^>]+>", " ", raw_s))
    raw_s = re.sub(r"[\u034F\u200B-\u200F\uFEFF\u00AD]+", "", raw_s)
    raw_s = re.sub(r"https?://([^\s/]+)[^\s]*", lambda m: m.group(0) if len(m.group(0)) <= 38 else f"[{m.group(1).replace('www.', '')} link]", raw_s, flags=re.I)
    if single_line:
        flat = re.sub(r"\s+", " ", raw_s).strip()
        return (flat[:207] + "...") if len(flat) > 210 else flat
    raw_s = re.sub(r"[ \t]+", " ", raw_s)
    raw_s = re.sub(r"(\r?\n\s*){3,}", "\n\n", raw_s).strip()
    return (raw_s[:1797] + "...") if len(raw_s) > 1800 else raw_s


def decode_hdr(raw):
    out = []
    for part, enc in decode_header(raw or ""):
        if isinstance(part, bytes):
            out.append(part.decode(enc or "utf-8", errors="replace"))
        else:
            out.append(str(part))
    return re.sub(r"\s+", " ", "".join(out)).strip()


def active_email_acct(wanted=""):
    if not EMAIL_ACCOUNTS:
        return None
    target = (wanted or ACTIVE_EMAIL or "").strip().lower()
    for a in EMAIL_ACCOUNTS:
        if target and a["email"].lower() == target:
            return a
    return EMAIL_ACCOUNTS[0]


def fetch_email_summary(wanted="", limit=12):
    acct = active_email_acct(wanted)
    if not acct:
        return {"ok": False, "error": "No email account connected yet."}
    try:
        M = imaplib.IMAP4_SSL(acct["imapHost"], acct["imapPort"])
        M.login(acct["email"], acct["pass"])
        _, boxes = M.list()
        spam_box = ""
        for b in boxes or []:
            line = b.decode("utf-8", errors="ignore")
            m = re.search(r'\(([^)]*)\)\s+(?:"[^"]+"|NIL)\s+(.+)$', line)
            if m and ("\\Junk" in m.group(1) or re.match(r'^"?(\[gmail\]/spam|spam|junk)"?$', m.group(2).strip(), re.I)):
                spam_box = m.group(2).strip()
        typ_s, sel_cnt = M.select("INBOX")
        msgs, unread = [], 0
        try:
            total_n = int((sel_cnt[0] or b"0").decode().strip()) if sel_cnt else 0
        except Exception:
            total_n = 0
        if total_n > 0:
            seq_start = max(1, total_n - limit + 1)
            _, fdata_all = M.fetch(f"{seq_start}:{total_n}", "(UID FLAGS BODY.PEEK[HEADER.FIELDS (FROM SUBJECT DATE MESSAGE-ID CONTENT-TYPE CONTENT-TRANSFER-ENCODING)] BODY.PEEK[TEXT]<0.16384>)")
            cur_uid, hdr_b, txt_b, flags = "", b"", b"", ""
            parsed_items = []
            for item in fdata_all or []:
                if isinstance(item, tuple):
                    desc = item[0].decode("latin1", errors="ignore")
                    um = re.search(r"UID\s+(\d+)", desc)
                    fm = re.search(r"FLAGS\s*\(([^)]*)\)", desc)
                    if um: cur_uid = um.group(1)
                    if fm: flags = fm.group(1)
                    if "BODY[HEADER" in desc.upper(): hdr_b = item[1]
                    elif "BODY[TEXT" in desc.upper(): txt_b = item[1]
                else:
                    if cur_uid or hdr_b:
                        parsed_items.append((cur_uid, flags, hdr_b, txt_b))
                        cur_uid, hdr_b, txt_b, flags = "", b"", b"", ""
            if cur_uid or hdr_b:
                parsed_items.append((cur_uid, flags, hdr_b, txt_b))
            for uid, flags, hdr_b, txt_b in reversed(parsed_items):
                parsed = py_email.message_from_bytes(hdr_b)
                frm = decode_hdr(parsed.get("From", ""))
                subj = decode_hdr(parsed.get("Subject", "")) or "(no subject)"
                unr = "\\Seen" not in flags
                if unr:
                    unread += 1
                snip = _clean_email_text(txt_b, parsed, True)
                full_body = _clean_email_text(txt_b, parsed, False)
                em_m = re.search(r"<([^>]+)>", frm)
                msgs.append({"uid": uid, "from": frm, "fromEmail": em_m.group(1) if em_m else frm, "subject": subj, "date": parsed.get("Date", ""), "unread": unr, "snippet": snip, "body": full_body, "messageId": parsed.get("Message-ID", ""), "suspectedSpam": False})
        spam_cnt = 0
        if spam_box:
            try:
                _, sp_st = M.status(spam_box, "(MESSAGES)")
                ms = re.search(r"MESSAGES\s+(\d+)", (sp_st[0] or b"").decode("latin1", errors="ignore")) if sp_st else None
                if ms:
                    spam_cnt = int(ms.group(1))
            except Exception:
                pass
        M.logout()
        sp_disp = _decode_imap_mutf7(spam_box.strip('"'))
        if sp_disp.lower().startswith("[gmail]/"):
            sp_disp = sp_disp[8:] + " (Spam)"
        elif not sp_disp:
            sp_disp = "Spam"
        return {"ok": True, "email": acct["email"], "provider": acct["provider"], "spamCount": spam_cnt, "spamFolder": sp_disp, "unreadCount": unread, "messages": msgs}
    except Exception as e:
        return {"ok": False, "error": str(e)}


def clear_account_spam(wanted=""):
    acct = active_email_acct(wanted)
    if not acct:
        return {"ok": False, "error": "No email account connected."}
    try:
        M = imaplib.IMAP4_SSL(acct["imapHost"], acct["imapPort"])
        M.login(acct["email"], acct["pass"])
        _, boxes = M.list()
        spam_box = ""
        for b in boxes or []:
            line = b.decode("utf-8", errors="ignore")
            m = re.search(r'\(([^)]*)\)\s+(?:"[^"]+"|NIL)\s+(.+)$', line)
            if m and ("\\Junk" in m.group(1) or re.match(r'^"?(\[gmail\]/spam|spam|junk)"?$', m.group(2).strip(), re.I)):
                spam_box = m.group(2).strip()
        deleted = 0
        if spam_box:
            M.select(spam_box)
            _, sd = M.uid("SEARCH", None, "ALL")
            ids = (sd[0] or b"").decode().split()
            if ids:
                M.uid("STORE", "1:*", "+FLAGS.SILENT", "(\\Deleted)")
                M.expunge()
                deleted = len(ids)
        M.logout()
        return {"ok": True, "deletedCount": deleted, "folder": spam_box.strip('"') or "Spam"}
    except Exception as e:
        return {"ok": False, "error": str(e)}


def send_account_email(to_addr, subj, body_txt, in_reply="", wanted=""):
    acct = active_email_acct(wanted)
    if not acct:
        return {"ok": False, "error": "No email account connected."}
    try:
        msg = EmailMessage()
        msg["From"] = acct["email"]
        msg["To"] = to_addr
        msg["Subject"] = subj or "(no subject)"
        if in_reply:
            msg["In-Reply-To"] = in_reply
            msg["References"] = in_reply
        msg.set_content(body_txt)
        with smtplib.SMTP(acct["smtpHost"], acct["smtpPort"], timeout=15) as s:
            s.starttls()
            s.login(acct["email"], acct["pass"])
            s.send_message(msg)
        return {"ok": True}
    except Exception as e:
        return {"ok": False, "error": str(e)}


def _unescape_ics_text(s):
    if not s:
        return ""
    s = s.replace("\\r\\n", " ").replace("\\n", " ").replace("\\N", " ")
    s = s.replace("\\,", ",").replace("\\;", ";").replace("\\\\", "\\")
    return re.sub(r"\s+", " ", s).strip()


def _parse_ics_datetime(key_part, raw_val):
    v = str(raw_val or "").strip()
    if not v:
        return None, False
    ku = str(key_part or "").upper()
    if ("VALUE=DATE" in ku and "VALUE=DATE-TIME" not in ku) or re.match(r"^\d{8}$", v):
        try:
            d = datetime.strptime(v[:8], "%Y%m%d")
            return d, True
        except Exception:
            return None, False
    is_utc = v.upper().endswith("Z")
    core = v.rstrip("Zz")
    dt = None
    for fmt in ("%Y%m%dT%H%M%S", "%Y%m%dT%H%M"):
        try:
            dt = datetime.strptime(core, fmt)
            break
        except Exception:
            pass
    if dt is None:
        return None, False
    if is_utc:
        dt = dt.replace(tzinfo=timezone.utc).astimezone().replace(tzinfo=None)
    return dt, False


def _expand_simple_rrule(dt_start, rrule, range_start, range_end):
    if not rrule:
        return [dt_start]
    freq = ""
    interval = 1
    count = 0
    until = range_end
    by_days = []
    dow_map = {"MO": 0, "TU": 1, "WE": 2, "TH": 3, "FR": 4, "SA": 5, "SU": 6}
    for part in rrule.split(";"):
        if "=" not in part:
            continue
        k, v = part.split("=", 1)
        ku = k.strip().upper()
        vu = v.strip().upper()
        if ku == "FREQ":
            freq = vu
        elif ku == "INTERVAL":
            try:
                interval = max(1, int(vu))
            except Exception:
                pass
        elif ku == "COUNT":
            try:
                count = max(1, int(vu))
            except Exception:
                pass
        elif ku == "UNTIL":
            udt, _ = _parse_ics_datetime("", vu)
            if udt and udt < until:
                until = udt
        elif ku == "BYDAY":
            for dc in vu.split(","):
                tail = dc.strip()[-2:]
                if tail in dow_map:
                    by_days.append(dow_map[tail])
    hard_end = min(until, range_end)
    out = []
    gen = 0
    if freq == "DAILY":
        cur = dt_start
        while cur <= hard_end and len(out) < 40:
            if count and gen >= count:
                break
            gen += 1
            if cur >= range_start:
                out.append(cur)
            cur += timedelta(days=interval)
    elif freq == "WEEKLY":
        if not by_days:
            by_days = [dt_start.weekday()]
        week_base = dt_start.replace(hour=0, minute=0, second=0, microsecond=0) - timedelta(days=(dt_start.weekday() + 1) % 7)
        for w in range(400):
            ws = week_base + timedelta(days=w * 7 * interval)
            if ws > hard_end + timedelta(days=7):
                break
            for d_off in range(7):
                day_dt = ws + timedelta(days=d_off)
                cand = day_dt.replace(hour=dt_start.hour, minute=dt_start.minute, second=dt_start.second)
                if cand < dt_start or cand > hard_end or cand.weekday() not in by_days:
                    continue
                if count and gen >= count:
                    return out
                gen += 1
                if cand >= range_start:
                    out.append(cand)
                if len(out) >= 40:
                    return out
    elif freq == "MONTHLY":
        cur = dt_start
        for _ in range(300):
            if cur > hard_end or len(out) >= 40 or (count and gen >= count):
                break
            gen += 1
            if cur >= range_start:
                out.append(cur)
            m = cur.month - 1 + interval
            y = cur.year + m // 12
            m = (m % 12) + 1
            d = min(cur.day, [31, 29 if (y % 4 == 0 and (y % 100 != 0 or y % 400 == 0)) else 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][m - 1])
            cur = cur.replace(year=y, month=m, day=d)
    elif freq == "YEARLY":
        cur = dt_start
        for _ in range(80):
            if cur > hard_end or len(out) >= 40 or (count and gen >= count):
                break
            gen += 1
            if cur >= range_start:
                out.append(cur)
            try:
                cur = cur.replace(year=cur.year + interval)
            except Exception:
                cur = cur.replace(year=cur.year + interval, day=28)
    else:
        return [dt_start]
    return out


def _parse_ics_events(ics_text, range_start, range_end):
    if not ics_text:
        return []
    unfolded = re.sub(r"\r?\n[ \t]", "", ics_text)
    lines = unfolded.splitlines()
    in_ev = False
    ev = {}
    out = []

    def flush():
        dt_st, all_day = _parse_ics_datetime(ev.get("dtstart_k", ""), ev.get("dtstart_v", ""))
        if not dt_st:
            return
        dt_en, _ = _parse_ics_datetime(ev.get("dtend_k", ""), ev.get("dtend_v", ""))
        dur = (dt_en - dt_st) if (dt_en and dt_en > dt_st) else timedelta(0)
        title = ev.get("summary") or "(Untitled Event)"
        notes = (ev.get("desc") or "")[:240]
        occs = _expand_simple_rrule(dt_st, ev.get("rrule", ""), range_start, range_end) if ev.get("rrule") else [dt_st]
        for occ in occs:
            if occ < range_start or occ > range_end:
                continue
            end_t = ""
            if not all_day and dur.total_seconds() > 0 and dur.total_seconds() < 86400:
                end_t = (occ + dur).strftime("%H:%M")
            eid = "g_" + hashlib.md5(f"{ev.get('uid','')}|{occ.strftime('%Y%m%d%H%M')}|{title}".encode("utf-8")).hexdigest()[:10]
            out.append({
                "id": eid,
                "title": title,
                "date": occ.strftime("%Y-%m-%d"),
                "time": "" if all_day else occ.strftime("%H:%M"),
                "endTime": end_t,
                "allDay": all_day,
                "location": ev.get("loc", ""),
                "notes": notes,
                "remindMin": 0 if all_day else 10,
                "source": "google",
            })

    for raw in lines:
        line = raw.strip()
        up = line.upper()
        if up == "BEGIN:VEVENT":
            in_ev = True
            ev = {}
            continue
        if up == "END:VEVENT":
            if in_ev:
                flush()
            in_ev = False
            continue
        if not in_ev or ":" not in line:
            continue
        kp, vp = line.split(":", 1)
        prop = kp.split(";")[0].upper()
        if prop == "UID":
            ev["uid"] = vp.strip()
        elif prop == "SUMMARY":
            ev["summary"] = _unescape_ics_text(vp)
        elif prop == "LOCATION":
            ev["loc"] = _unescape_ics_text(vp)
        elif prop == "DESCRIPTION":
            ev["desc"] = _unescape_ics_text(vp)
        elif prop == "DTSTART":
            ev["dtstart_k"] = kp
            ev["dtstart_v"] = vp.strip()
        elif prop == "DTEND":
            ev["dtend_k"] = kp
            ev["dtend_v"] = vp.strip()
        elif prop == "RRULE":
            ev["rrule"] = vp.strip()

    out.sort(key=lambda x: (x.get("date", ""), x.get("time", "")))
    return out[:220]


def sync_google_ical_url(url):
    u = str(url or "").strip()
    if u.lower().startswith("webcal://"):
        u = "https://" + u[9:]
    if not u.lower().startswith(("https://", "http://")):
        return {"ok": False, "error": "Enter a valid https:// or webcal:// iCal (.ics) link from Google Calendar."}
    try:
        req = urllib.request.Request(u, headers={"User-Agent": "AntigravityWorld/1.0"})
        with urllib.request.urlopen(req, timeout=10) as resp:
            if getattr(resp, "status", 200) >= 400:
                return {"ok": False, "error": f"Calendar feed returned HTTP {resp.status}."}
            ics_text = resp.read().decode("utf-8", errors="replace")
        if "BEGIN:VCALENDAR" not in ics_text.upper():
            return {"ok": False, "error": "URL did not return a valid iCalendar (.ics) feed."}
        today = datetime.now().replace(hour=0, minute=0, second=0, microsecond=0)
        parsed = _parse_ics_events(ics_text, today - timedelta(days=7), today + timedelta(days=180))
        sync_iso = datetime.now(timezone.utc).isoformat()
        mem = load_json(MEMORIES_PATH)
        mem["calendarGoogleEvents"] = parsed
        mem["calendarLastSyncUtc"] = sync_iso
        save_json(MEMORIES_PATH, mem)
        return {"ok": True, "syncedCount": len(parsed), "lastSyncUtc": sync_iso}
    except Exception as e:
        return {"ok": False, "error": f"Could not sync calendar: {e}"}


def invoke_calendar_action(cmd, req):
    if cmd == "setIcalUrl":
        raw_u = str(req.get("url") or "").strip()
        if raw_u.lower().startswith("webcal://"):
            raw_u = "https://" + raw_u[9:]
        if not raw_u:
            cfg = load_json(CONFIG_PATH)
            cfg.pop("calendarIcalUrl", None)
            save_json(CONFIG_PATH, cfg)
            mem = load_json(MEMORIES_PATH)
            mem["calendarGoogleEvents"] = []
            mem.pop("calendarLastSyncUtc", None)
            save_json(MEMORIES_PATH, mem)
            return {"ok": True, "cleared": True, "syncedCount": 0, "state": get_state_payload()}
        if not raw_u.lower().startswith(("https://", "http://")):
            return {"ok": False, "error": "Use an https:// or webcal:// iCal (.ics) address from Google Calendar Settings.", "state": get_state_payload()}
        cfg = load_json(CONFIG_PATH)
        cfg["calendarIcalUrl"] = raw_u
        save_json(CONFIG_PATH, cfg)
        res = sync_google_ical_url(raw_u)
        res["state"] = get_state_payload()
        return res

    if cmd == "sync":
        url = str(load_json(CONFIG_PATH).get("calendarIcalUrl") or "").strip()
        if not url:
            return {"ok": False, "error": "No Google Calendar iCal URL saved yet.", "state": get_state_payload()}
        res = sync_google_ical_url(url)
        res["state"] = get_state_payload()
        return res

    mem = load_json(MEMORIES_PATH)
    ev_list = [x for x in (mem.get("calendarEvents") or []) if isinstance(x, dict) and x.get("id")]
    created_id = ""
    if cmd == "add":
        title = str(req.get("title") or "").strip()[:80]
        date_s = str(req.get("date") or "").strip()
        time_s = str(req.get("time") or "").strip()
        end_s = str(req.get("endTime") or "").strip()
        all_day = bool(req.get("allDay")) or (not time_s)
        try:
            remind_min = max(0, min(120, int(req.get("remindMin", 10))))
        except Exception:
            remind_min = 10
        notes = str(req.get("notes") or "").strip()[:240]
        if not title or not re.match(r"^\d{4}-\d{2}-\d{2}$", date_s):
            return {"ok": False, "error": "Event title and YYYY-MM-DD date are required.", "state": get_state_payload()}
        created_id = "ev_" + uuid.uuid4().hex[:8]
        ev_list.append({
            "id": created_id,
            "title": title,
            "date": date_s,
            "time": "" if all_day else time_s,
            "endTime": "" if all_day else end_s,
            "allDay": all_day,
            "remindMin": remind_min,
            "notes": notes,
            "source": "local",
        })
        ev_list.sort(key=lambda x: (x.get("date", ""), x.get("time", "")))
        ev_list = ev_list[-300:]
    elif cmd == "delete":
        eid = str(req.get("id") or "")
        ev_list = [x for x in ev_list if x.get("id") != eid]
    mem["calendarEvents"] = ev_list
    save_json(MEMORIES_PATH, mem)
    return {"ok": True, "eventId": created_id, "state": get_state_payload()}



class WorldHandler(BaseHTTPRequestHandler):
    def log_message(self, format, *args):
        return

    def _send(self, code, ctype, data_bytes):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data_bytes)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        self.send_header("Access-Control-Allow-Headers", "Content-Type")
        self.end_headers()
        if data_bytes:
            self.wfile.write(data_bytes)

    def _send_json(self, obj, code=200):
        self._send(code, "application/json; charset=utf-8", json.dumps(obj, ensure_ascii=False).encode("utf-8"))

    def do_OPTIONS(self):
        self._send(204, "text/plain", b"")

    def do_GET(self):
        self._dispatch("GET")

    def do_POST(self):
        self._dispatch("POST")

    def _dispatch(self, method):
        global HAD_CLIENT, LAST_BEAT_AT, RUNNING, ACTIVE_EMAIL, EMAIL_AUTO_SEND
        HAD_CLIENT = True
        LAST_BEAT_AT = time.time()
        parsed = urllib.parse.urlparse(self.path)
        path = parsed.path
        q = {k: v[0] for k, v in urllib.parse.parse_qs(parsed.query).items()}
        clen = int(self.headers.get("Content-Length", "0") or 0)
        raw_body = self.rfile.read(clen).decode("utf-8", errors="replace") if 0 < clen < 2097152 else ""
        try:
            req = json.loads(raw_body) if raw_body else {}
        except Exception:
            req = {}

        if path in ("/", "/index.html"):
            with open(HTML_PATH, "rb") as f:
                return self._send(200, "text/html; charset=utf-8", f.read())
        if path == "/three.min.js":
            if os.path.exists(THREE_CACHE_PATH) and os.path.getsize(THREE_CACHE_PATH) > 100000:
                with open(THREE_CACHE_PATH, "rb") as f:
                    return self._send(200, "application/javascript; charset=utf-8", f.read())
            for u in ("https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.min.js", "https://cdnjs.cloudflare.com/ajax/libs/three.js/0.160.0/three.min.js"):
                try:
                    st, _, b = http_get_bytes(u, 15)
                    if st == 200 and len(b) > 100000:
                        with open(THREE_CACHE_PATH, "wb") as f:
                            f.write(b)
                        return self._send(200, "application/javascript; charset=utf-8", b)
                except Exception:
                    pass
            return self._send(404, "application/javascript", b"// three missing")
        if path == "/api/img":
            iu = (q.get("url") or "").strip()
            if iu.lower().startswith("http://"):
                iu = "https://" + iu[7:]
            if iu.lower().startswith("https://"):
                try:
                    st, ct, b = http_get_bytes(iu, 10)
                    if st == 200:
                        return self._send(200, ct or "image/png", b)
                except Exception:
                    pass
            return self._send(404, "text/plain", b"Not found")
        if path == "/api/ping":
            return self._send_json({"ok": True, "pong": True})
        if path == "/api/heartbeat":
            return self._send_json({"ok": True})
        if path == "/api/events":
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream; charset=utf-8")
            self.send_header("Cache-Control", "no-store")
            self.send_header("Access-Control-Allow-Origin", "*")
            self.end_headers()
            try:
                self.wfile.write(b": ok\n\n")
                self.wfile.flush()
                while RUNNING:
                    for _ in range(10):
                        if not RUNNING:
                            return
                        time.sleep(0.5)
                    LAST_BEAT_AT = time.time()
                    self.wfile.write(b": ping\n\n")
                    self.wfile.flush()
            except Exception:
                pass
            return
        if path == "/api/close":
            RUNNING = False
            return self._send_json({"ok": True})
        if path == "/api/state":
            return self._send_json(get_state_payload())

        if path == "/api/config":
            cfg = load_json(CONFIG_PATH)
            for k in ("apiKey", "model", "aiProvider", "localBaseUrl", "localModel", "weatherCity", "interestPack", "relayUrl"):
                if k in req and req[k] is not None:
                    cfg[k] = str(req[k]).strip()
            if "interests" in req and req["interests"] is not None:
                norm_ints = normalize_interests_list(req["interests"], cfg.get("interestPack", "gaming"))
                cfg["interests"] = norm_ints
                cfg["interestPack"] = ", ".join(norm_ints)
            if "autonomySeconds" in req and req["autonomySeconds"] is not None:
                cfg["autonomySeconds"] = int(req["autonomySeconds"])
            for bk in ("crowdRoam", "voiceBlips"):
                if bk in req and req[bk] is not None:
                    cfg[bk] = bool(req[bk])
            save_json(CONFIG_PATH, cfg)
            return self._send_json(get_state_payload())
        if path == "/api/local/models":
            return self._send_json(get_local_ai_models(q.get("provider", "ollama"), q.get("url", "http://localhost:11434")))
        if path == "/api/weather":
            city = q.get("city", "").strip()
            cfg = load_json(CONFIG_PATH)
            if not city:
                city = str(cfg.get("weatherCity", ""))
            w_res = get_live_weather(city)
            if city and w_res.get("ok"):
                cfg["weatherCity"] = str(w_res.get("city") or city)
                save_json(CONFIG_PATH, cfg)
            return self._send_json(w_res)
        if path == "/api/calendar":
            return self._send_json(invoke_calendar_action(str(req.get("cmd") or ""), req))
        if path == "/api/todo":
            mem = load_json(MEMORIES_PATH)
            todo_lists = [x for x in (mem.get("todoLists") or []) if isinstance(x, dict) and x.get("id")]
            if not todo_lists:
                todo_lists = [{"id": "default", "name": "To-Do List"}]
            todos = list(mem.get("todos") or [])
            cmd = req.get("cmd", "")
            first_lid = str(todo_lists[0].get("id") or "default")
            list_id = str(req.get("listId") or first_lid)
            created_lid = ""
            if cmd == "createList":
                if len(todo_lists) < 12:
                    created_lid = "l_" + uuid.uuid4().hex[:6]
                    nm = (str(req.get("text") or "").strip() or f"List {len(todo_lists) + 1}")[:36]
                    todo_lists.append({"id": created_lid, "name": nm})
                    list_id = created_lid
            elif cmd == "renameList" and str(req.get("text") or "").strip():
                nm = str(req["text"]).strip()[:36]
                req_lid = str(req.get("listId") or "")
                renamed = False
                for l in todo_lists:
                    if l.get("id") == req_lid:
                        l["name"] = nm
                        renamed = True
                        break
                if not renamed and (not req_lid or len(todo_lists) == 1):
                    todo_lists[0]["name"] = nm
            elif cmd == "deleteList" and req.get("listId") and len(todo_lists) > 1:
                del_lid = str(req.get("listId"))
                todo_lists = [l for l in todo_lists if l.get("id") != del_lid]
                new_first = str(todo_lists[0].get("id") or "default")
                todos = [t for t in todos if (str(t.get("listId") or first_lid)) != del_lid]
                list_id = new_first
            elif cmd == "add" and str(req.get("text", "")).strip():
                valid_ids = {l.get("id") for l in todo_lists}
                if list_id not in valid_ids:
                    list_id = first_lid
                todos.insert(0, {"id": "t_" + uuid.uuid4().hex[:6], "text": str(req["text"]).strip(), "done": False, "time": datetime.now().strftime("%H:%M"), "listId": list_id})
            elif cmd == "toggle":
                for t in todos:
                    if t.get("id") == req.get("id"):
                        t["done"] = not bool(t.get("done"))
            elif cmd == "delete":
                todos = [t for t in todos if t.get("id") != req.get("id")]
            elif cmd == "clearDone":
                req_lid = str(req.get("listId") or "")
                todos = [t for t in todos if not (t.get("done") and (not req_lid or str(t.get("listId") or first_lid) == req_lid))]
            mem["todoLists"] = todo_lists
            mem["todos"] = todos[:120]
            save_json(MEMORIES_PATH, mem)
            return self._send_json({"ok": True, "listId": created_lid or list_id, "todoLists": mem["todoLists"], "todos": mem["todos"], "state": get_state_payload()})

        if path == "/api/room/join":
            return self._send_json(room_join(req.get("relayUrl", ""), req.get("roomCode", ""), bool(req.get("autoChibiChat", True)), req.get("mode", "")))
        if path == "/api/room/leave":
            return self._send_json(room_leave())
        if path == "/api/room/sync":
            return self._send_json(room_sync(req))
        if path == "/api/room/say":
            txt = str(req.get("text", "")).strip()
            if not txt:
                return self._send_json({"ok": False, "error": "Empty message"})
            return self._send_json(room_sync(req.get("worldSnap"), {"text": txt, "targetPeerId": req.get("targetPeerId", ""), "isAuto": False, "turn": 0}))
        if path == "/api/room/chibi-tick":
            return self._send_json(room_chibi_tick(req))
        if path == "/api/room/auto":
            ROOM_STATE["autoChibiChat"] = bool(req.get("enabled", True))
            return self._send_json({"ok": True, "autoChibiChat": ROOM_STATE["autoChibiChat"], "state": get_state_payload()})
        if path == "/api/crowd/chatter":
            return self._send_json(invoke_crowd_chatter(req))

        if path == "/api/memory":
            mem = load_json(MEMORIES_PATH)
            if "notes" in req and req["notes"] is not None:
                mem["notes"] = req["notes"]
            if "score" in req and req["score"] is not None:
                mem["score"] = req["score"]
            if req.get("mood"):
                mem["mood"] = req["mood"]
            if req.get("addNote"):
                save_memory_fact(str(req["addNote"]))
            if "notes" in req or "score" in req or req.get("mood"):
                save_json(MEMORIES_PATH, mem)
            return self._send_json(get_state_payload())
        if path in ("/api/shortcut", "/api/startup"):
            p = get_startup_desktop_path() if path == "/api/startup" else os.path.expanduser("~/Desktop/antigravity-world.desktop")
            enable = bool(req.get("enabled", True)) if path == "/api/startup" else True
            try:
                if enable:
                    os.makedirs(os.path.dirname(p), exist_ok=True)
                    with open(p, "w", encoding="utf-8") as f:
                        f.write(f"[Desktop Entry]\nType=Application\nName=Antigravity World\nExec={os.path.join(ROOT_DIR, 'Launch-Linux.sh')}\nTerminal=false\n")
                elif os.path.exists(p):
                    os.remove(p)
            except Exception:
                pass
            return self._send_json(get_state_payload() if path == "/api/startup" else {"ok": True})
        if path == "/api/open-url":
            u = str(req.get("url", ""))
            if u.startswith(("http://", "https://")):
                webbrowser.open(u)
            return self._send_json({"ok": True})
        if path == "/api/market":
            return self._send_json(lookup_market_item(q.get("game", "cs2"), q.get("q", "")))
        if path == "/api/higherlower":
            cat_fp = os.path.join(ROOT_DIR, "hl_catalog.json")
            cat = load_json(cat_fp, []) if os.path.exists(cat_fp) else []
            if len(cat) < 2:
                return self._send_json({"ok": False, "error": "hl_catalog.json missing!"})
            g = (q.get("genre") or "mix").strip().lower()
            if g in ("mix", "all"):
                g = random.choice(["music", "movies", "tv", "games", "countries", "animals", "pokemon", "space", "cars", "landmarks", "youtube"])
            excl = {s.strip().lower() for s in (q.get("exclude") or "").split(",") if s.strip()}
            fb = [x for x in cat if x.get("genre") == g]
            pool = [x for x in fb if str(x.get("id", "")).lower() not in excl]
            if len(pool) < 4:
                pool = fb or cat

            def _fetch_wiki_img(wk_title):
                if not wk_title:
                    return ""
                ok_m, _, mw, _ = http_req_json("GET", "https://en.wikipedia.org/w/api.php?action=query&prop=pageimages&format=json&piprop=thumbnail&pithumbsize=420&pilicense=any&redirects=1&titles=" + urllib.parse.quote(wk_title), timeout=6)
                if ok_m:
                    for pg in ((mw.get("query") or {}).get("pages") or {}).values():
                        src_u = str(((pg or {}).get("thumbnail") or {}).get("source") or "")
                        if src_u:
                            return src_u
                return ""

            def _resolve_img(it):
                src = it.get("src", "")
                genre = str(it.get("genre") or "").lower()
                name = str(it.get("name") or "")
                if src == "flag" and it.get("code"):
                    return f"https://flagcdn.com/w320/{str(it['code']).lower()}.png"
                if src == "poke" and it.get("dex"):
                    return f"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/official-artwork/{int(it['dex'])}.png"
                img = ""
                if src in ("itunes", "itunes_movie", "itunes_tv") or genre in ("tv", "movies", "music"):
                    media = "movie" if (src == "itunes_movie" or genre == "movies") else ("tvShow" if (src == "itunes_tv" or genre == "tv") else "music")
                    ok_i, _, ir, _ = http_req_json("GET", f"https://itunes.apple.com/search?limit=1&media={media}&term=" + urllib.parse.quote(str(it.get("q") or name)), timeout=6)
                    if ok_i and ir.get("results") and ir["results"][0].get("artworkUrl100"):
                        img = str(ir["results"][0]["artworkUrl100"]).replace("100x100bb", "400x400bb")
                    if not img and media == "music":
                        ok_d, _, dz, _ = http_req_json("GET", "https://api.deezer.com/search?limit=1&q=" + urllib.parse.quote(str(it.get("q") or name)), timeout=6)
                        if ok_d and dz.get("data"):
                            img = str(((dz["data"][0].get("album") or {}).get("cover_medium")) or "")
                if not img and genre == "games" and name:
                    ok_s, _, st_obj, _ = http_req_json("GET", "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + urllib.parse.quote(name), timeout=6)
                    if ok_s and isinstance(st_obj, dict) and st_obj.get("items"):
                        ti = str(st_obj["items"][0].get("tiny_image") or "")
                        if ti:
                            img = ti.replace("capsule_sm_120", "header")
                    if not img:
                        ok_c, _, cs_arr, _ = http_req_json("GET", "https://www.cheapshark.com/api/1.0/games?limit=1&title=" + urllib.parse.quote(name), timeout=6)
                        if ok_c and isinstance(cs_arr, list) and cs_arr and cs_arr[0].get("thumb"):
                            img = str(cs_arr[0]["thumb"])
                if not img and it.get("wiki"):
                    ok_w, _, sm, _ = http_req_json("GET", "https://en.wikipedia.org/api/rest_v1/page/summary/" + str(it["wiki"]), timeout=6)
                    if ok_w:
                        img = str((sm.get("thumbnail") or {}).get("source") or (sm.get("originalimage") or {}).get("source") or "")
                    if not img:
                        img = _fetch_wiki_img(urllib.parse.unquote(str(it["wiki"])).replace("_", " "))
                if not img and name:
                    ok_sr, _, sr, _ = http_req_json("GET", "https://en.wikipedia.org/w/api.php?action=query&list=search&srlimit=1&format=json&srsearch=" + urllib.parse.quote(name), timeout=6)
                    if ok_sr:
                        hits = (sr.get("query") or {}).get("search") or []
                        if hits:
                            img = _fetch_wiki_img(str(hits[0].get("title") or ""))
                if not img and name:
                    ok_cm, _, cm, _ = http_req_json("GET", "https://commons.wikimedia.org/w/api.php?action=query&generator=search&gsrnamespace=6&gsrlimit=4&prop=imageinfo&iiprop=url|mime&iiurlwidth=420&format=json&gsrsearch=" + urllib.parse.quote(name), timeout=6)
                    if ok_cm:
                        for pg in ((cm.get("query") or {}).get("pages") or {}).values():
                            ii = (pg or {}).get("imageinfo") or []
                            if not ii:
                                continue
                            mime = str(ii[0].get("mime") or "").lower()
                            if mime.startswith("image/") and "svg" not in mime and "tiff" not in mime:
                                u = str(ii[0].get("thumburl") or ii[0].get("url") or "")
                                if u:
                                    img = u
                                    break
                return img

            def _fmt(it, im):
                d = str(it.get("disp", ""))
                return {"ok": True, "id": it.get("id"), "genre": it.get("genre"), "game": it.get("category"), "name": it.get("name"), "subtitle": it.get("sub"), "numericPrice": float(it.get("val", 0)), "displayValue": d, "lowestEur": d, "trendEur": d, "imageUrl": im}

            best_l, best_r = None, None
            for _ in range(8):
                it1, it2 = random.sample(pool, 2)
                if abs(float(it1.get("val", 0)) - float(it2.get("val", 0))) <= 0.01:
                    continue
                im1, im2 = _resolve_img(it1), _resolve_img(it2)
                best_l, best_r = _fmt(it1, im1), _fmt(it2, im2)
                if im1 and im2:
                    return self._send_json({"ok": True, "genre": g, "left": best_l, "right": best_r})
            if best_l and best_r:
                return self._send_json({"ok": True, "genre": g, "left": best_l, "right": best_r})
            return self._send_json({"ok": False, "error": "Could not load round"})
        if path == "/api/wardrobe":
            eq = apply_outfit_action(req)
            return self._send_json({"ok": True, "equipped": eq, "state": get_state_payload()})
        if path == "/api/mii":
            mem = load_json(MEMORIES_PATH)
            saved = list(mem.get("savedMiis") or [])
            if req.get("reset"):
                mem.pop("miiProfile", None)
                save_json(MEMORIES_PATH, mem)
                return self._send_json({"ok": True, "reset": True, "state": get_state_payload()})
            if req.get("activateId"):
                found = next((m for m in saved if m.get("id") == req["activateId"]), None)
                if found:
                    found["customized"] = True
                    mem["miiProfile"] = found
                    save_json(MEMORIES_PATH, mem)
                    return self._send_json({"ok": True, "miiProfile": found, "state": get_state_payload()})
                return self._send_json({"ok": False, "error": "Mii not found", "state": get_state_payload()})
            if req.get("deleteId"):
                mem["savedMiis"] = [m for m in saved if m.get("id") != req["deleteId"]]
                save_json(MEMORIES_PATH, mem)
                return self._send_json({"ok": True, "state": get_state_payload()})
            prof = dict(req.get("profile") or req)
            prof["miiName"] = (str(prof.get("miiName", "")).strip() or "agy")[:18]
            prof["customized"] = True
            if req.get("saveAsNew") or not prof.get("id"):
                prof["id"] = "mii_" + uuid.uuid4().hex[:8]
            updated = False
            for i, m in enumerate(saved):
                if m.get("id") == prof["id"]:
                    saved[i] = prof
                    updated = True
                    break
            if not updated:
                saved.append(prof)
            mem["savedMiis"] = saved[-24:]
            mem["miiProfile"] = prof
            save_json(MEMORIES_PATH, mem)
            return self._send_json({"ok": True, "miiProfile": prof, "state": get_state_payload()})

        if path == "/api/music/play":
            return self._send_json(resolve_in_world_song(q.get("q") or req.get("query", "")))
        if path == "/api/spotify/now":
            return self._send_json(get_spotify_now_playing())
        if path == "/api/spotify/action":
            cmd = str(req.get("cmd", "")).lower()
            if shutil.which("playerctl") and cmd in ("play", "pause", "toggle", "next", "prev"):
                map_cmd = {"play": "play", "pause": "pause", "toggle": "play-pause", "next": "next", "prev": "previous"}[cmd]
                try:
                    subprocess.call(["playerctl", "-p", "spotify", map_cmd])
                    return self._send_json({"ok": True, "mode": "linux_mpris"})
                except Exception:
                    pass
            return self._send_json({"ok": False, "error": "Install playerctl or use in-world music search on Linux!"})

        if path == "/api/email/connect":
            if "remember" in req and req["remember"] is not None:
                globals()["EMAIL_REMEMBER"] = bool(req["remember"])
            em, pw, prv = str(req.get("email", "")).strip(), str(req.get("password", "")), str(req.get("provider", ""))
            if not em or not pw:
                return self._send_json({"ok": False, "error": "Enter both email and App Password!"})
            p_name, d_ih, d_ip, d_sh, d_sp = email_preset(prv, em)
            if p_name in ("gmail", "yahoo", "outlook") or re.match(r"^([A-Za-z0-9]{4}\s+){3}[A-Za-z0-9]{4}$", pw.strip()):
                pw = re.sub(r"\s+", "", pw)
            ih, ip = str(req.get("imapHost") or d_ih), int(req.get("imapPort") or d_ip)
            sh, sp = str(req.get("smtpHost") or d_sh), int(req.get("smtpPort") or d_sp)
            try:
                M = imaplib.IMAP4_SSL(ih, ip)
                M.login(em, pw)
                M.select("INBOX")
                M.logout()
                EMAIL_ACCOUNTS[:] = [a for a in EMAIL_ACCOUNTS if a["email"].lower() != em.lower()]
                EMAIL_ACCOUNTS.append({"email": em, "provider": p_name, "authType": "password", "imapHost": ih, "imapPort": ip, "smtpHost": sh, "smtpPort": sp, "pass": pw})
                ACTIVE_EMAIL = em
                save_email_vault()
                return self._send_json({"ok": True, "state": get_state_payload(), "inbox": fetch_email_summary(em, 12)})
            except Exception as e:
                return self._send_json({"ok": False, "error": str(e)})
        if path == "/api/email/account":
            cmd, tem = req.get("cmd", ""), (req.get("email") or req.get("activeEmail") or "")
            if req.get("disconnectAll") or cmd == "disconnectAll":
                EMAIL_ACCOUNTS.clear()
                ACTIVE_EMAIL = ""
            if req.get("activeEmail") or (cmd == "switch" and tem):
                ACTIVE_EMAIL = str(tem).strip()
            rem = req.get("removeEmail") or (tem if cmd == "remove" else "")
            if rem:
                EMAIL_ACCOUNTS[:] = [a for a in EMAIL_ACCOUNTS if a["email"].lower() != str(rem).lower()]
                ACTIVE_EMAIL = EMAIL_ACCOUNTS[0]["email"] if EMAIL_ACCOUNTS else ""
            if "autoSendReplies" in req and req["autoSendReplies"] is not None:
                EMAIL_AUTO_SEND = bool(req["autoSendReplies"])
            elif cmd == "autoSend":
                EMAIL_AUTO_SEND = bool(req.get("enabled"))
            if "rememberSession" in req and req["rememberSession"] is not None:
                globals()["EMAIL_REMEMBER"] = bool(req["rememberSession"])
            save_email_vault()
            return self._send_json({"ok": True, "state": get_state_payload()})
        if path == "/api/email/list":
            return self._send_json(fetch_email_summary(q.get("email", ""), int(q.get("limit", 12))))
        if path == "/api/email/clear-spam":
            return self._send_json(clear_account_spam(req.get("email", "")))
        if path == "/api/email/send":
            return self._send_json(send_account_email(req.get("to", ""), req.get("subject", ""), req.get("body", ""), req.get("inReplyTo", ""), req.get("email", "")))

        if path == "/api/autonomy":
            cfg = load_json(CONFIG_PATH)
            mem = load_json(MEMORIES_PATH)
            if has_ai_brain(cfg):
                name = str(((mem.get("miiProfile") or {}).get("miiName", ""))).strip() or "agy"
                ints_list = normalize_interests_list(cfg.get("interests"), cfg.get("interestPack", "gaming"))
                ints_str = ", ".join(ints_list)
                spark = (f"Share an engaging curiosity or trivia bit related to '{random.choice(ints_list)}'!" if (ints_list and random.random() < 0.5) else random.choice(CURIOSITY_PROMPTS))
                sys_p = f"You are {name} on your 3D globe (user interests: {ints_str}). {spark} Reply in 2-3 short sentences ending with <<<ACTION {{\"walkTo\":\"porch|desk|pond|campfire|bench\",\"emote\":\"happy|thinking|love\",\"mood\":\"curious|cozy\",\"journalTitle\":\"short title\"}}>>>"
                rep = invoke_ai_chat(cfg, sys_p, [{"role": "user", "parts": [{"text": "[AUTONOMOUS_PULSE]"}]}], True) or invoke_ai_chat(cfg, sys_p, [{"role": "user", "parts": [{"text": "[AUTONOMOUS_PULSE]"}]}], False)
                if rep:
                    act = {"walkTo": "porch", "emote": "happy", "mood": "curious"}
                    m = re.search(r"<<<ACTION\s*(\{.*?\})\s*>>>", rep, re.S)
                    if m:
                        try:
                            act = json.loads(m.group(1))
                        except Exception:
                            pass
                        rep = re.sub(r"<<<ACTION\s*\{.*?\}\s*>>>", "", rep, flags=re.S).strip()
                    save_journal_entry(act.get("mood", "curious"), act.get("journalTitle", "Globe thought"), rep)
                    return self._send_json({"ok": True, "autonomous": True, "mood": act.get("mood", "curious"), "reply": rep, "action": act, "state": get_state_payload()})
            spot = random.choice(["porch", "pond", "campfire", "picnic", "bench", "garden"])
            txt = f"Hanging out at the {spot} on our globe ♪ Hope you're having a good session!"
            save_journal_entry("caring", f"Checked in from {spot}", txt)
            return self._send_json({"ok": True, "autonomous": True, "mood": "caring", "reply": txt, "action": {"walkTo": spot, "emote": "love"}, "state": get_state_payload()})

        if path == "/api/chat":
            msg = str(req.get("message", ""))
            cfg = load_json(CONFIG_PATH)
            mem = load_json(MEMORIES_PATH)
            if not has_ai_brain(cfg):
                return self._send_json({"ok": True, "reply": "Running smoothly on Linux! Add a free Gemini key or local Ollama server in Brain settings to chat freely!", "action": {"walkTo": "porch", "emote": "love"}})
            name = str(((mem.get("miiProfile") or {}).get("miiName", ""))).strip() or "agy"
            ints_str = ", ".join(normalize_interests_list(cfg.get("interests"), cfg.get("interestPack", "gaming")))
            sys_p = f"You are {name}, 3D globe companion on Linux. User interests: {ints_str}. Reply naturally (1-4 short sentences) ending with <<<ACTION {{\"walkTo\":\"porch|home|desk|music|bench|pond|campfire|picnic|garden\",\"emote\":\"happy|thinking|smug|music|love\",\"mood\":\"curious|cozy|playful\"}}>>>"
            hist = [{"role": ("model" if h.get("role") == "ai" else "user"), "parts": [{"text": str(h.get("text", ""))}]} for h in (req.get("history") or []) if h.get("text")]
            hist.append({"role": "user", "parts": [{"text": msg}]})
            rep = invoke_ai_chat(cfg, sys_p, hist, True) or invoke_ai_chat(cfg, sys_p, hist, False)
            if not rep:
                return self._send_json({"ok": False, "reply": f"AI didn't reply ({LAST_AI_ERROR}) — check Brain settings!"})
            act = {"walkTo": "center", "emote": "happy", "mood": "happy"}
            m = re.search(r"<<<ACTION\s*(\{.*?\})\s*>>>", rep, re.S)
            if m:
                try:
                    act = json.loads(m.group(1))
                except Exception:
                    pass
                rep = re.sub(r"<<<ACTION\s*\{.*?\}\s*>>>", "", rep, flags=re.S).strip()
            eq = apply_outfit_action(act)
            pt = resolve_in_world_song(act["spotifyPlay"]) if act.get("spotifyPlay") else None
            return self._send_json({"ok": True, "reply": rep, "mood": act.get("mood", "happy"), "action": act, "outfitChanged": eq, "playTrack": pt, "state": get_state_payload()})

        if path == "/api/journal/chat":
            cfg = load_json(CONFIG_PATH)
            if not has_ai_brain(cfg):
                return self._send_json({"ok": True, "reply": "Add a Gemini key or local Ollama in Brain settings to chat about journal notes!"})
            rep = invoke_ai_chat(cfg, "Answer warmly about the user's Field Journal entries in plain text.", [{"role": "user", "parts": [{"text": str(req.get("message", ""))}]}], True)
            return self._send_json({"ok": bool(rep), "reply": rep or "Could not reach AI right now."})

        return self._send(404, "text/plain", b"Not found")


def make_relay_handler(rooms, seq, lock):
    class RelayH(BaseHTTPRequestHandler):
        def log_message(self, fmt, *a):
            return

        def _json(self, obj, code=200):
            b = json.dumps(obj).encode("utf-8")
            self.send_response(code)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(b)))
            self.send_header("Access-Control-Allow-Origin", "*")
            self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
            self.send_header("Access-Control-Allow-Headers", "Content-Type")
            self.end_headers()
            self.wfile.write(b)

        def do_OPTIONS(self):
            self._json({}, 204)

        def do_GET(self):
            parts = self.path.split("?", 1)
            res = process_relay_action(parts[0], parts[1] if len(parts) > 1 else "", {}, rooms, seq, lock)
            code = int(res.pop("_code", 200)) if isinstance(res, dict) else 200
            self._json(res, code)

        def do_POST(self):
            ln = int(self.headers.get("Content-Length", "0") or 0)
            req = json.loads(self.rfile.read(ln).decode("utf-8")) if ln > 0 else {}
            parts = self.path.split("?", 1)
            res = process_relay_action(parts[0], parts[1] if len(parts) > 1 else "", req, rooms, seq, lock)
            code = int(res.pop("_code", 200)) if isinstance(res, dict) else 200
            self._json(res, code)

    return RelayH


def run_relay_mode(port=45888):
    rooms = {}
    seq = [0]
    lock = threading.Lock()
    srv = ThreadingHTTPServer(("0.0.0.0", port), make_relay_handler(rooms, seq, lock))
    print(f"Antigravity World Linux Relay listening on 0.0.0.0:{port} (max 8 chibis/room)")
    srv.serve_forever()


def open_app_window(url):
    for browser in ("google-chrome", "chromium", "chromium-browser", "brave-browser", "microsoft-edge"):
        exe = shutil.which(browser)
        if exe:
            try:
                prof = os.path.expanduser("~/.local/share/antigravity-world/window-profile")
                os.makedirs(prof, exist_ok=True)
                subprocess.Popen([exe, f"--app={url}", f"--user-data-dir={prof}", "--start-maximized"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                return
            except Exception:
                pass
    webbrowser.open(url)


def main():
    global BOUND_PORT, RUNNING
    if "--relay" in sys.argv:
        p = 45888
        if "--port" in sys.argv:
            p = int(sys.argv[sys.argv.index("--port") + 1])
        run_relay_mode(p)
        return

    init_data()
    smoke = "--smoke-test" in sys.argv
    if not smoke:
        try:
            ok, _, obj, _ = http_req_json("GET", "http://127.0.0.1:45777/api/ping", timeout=1)
            if ok and obj.get("pong"):
                open_app_window("http://127.0.0.1:45777")
                return
        except Exception:
            pass

    port = 0 if smoke else 45777
    try:
        srv = ThreadingHTTPServer(("127.0.0.1", port), WorldHandler)
    except OSError:
        srv = ThreadingHTTPServer(("127.0.0.1", 0), WorldHandler)
    BOUND_PORT = srv.server_address[1]
    srv.timeout = 0.25

    if smoke:
        st = get_state_payload()
        print(f"PY_SMOKE_OK port={BOUND_PORT} stKeys={len(st)}")
        srv.server_close()
        return

    open_app_window(f"http://127.0.0.1:{BOUND_PORT}")
    while RUNNING:
        srv.handle_request()
        if (not HAD_CLIENT and time.time() - STARTED_AT > 120) or (HAD_CLIENT and time.time() - LAST_BEAT_AT > 300):
            RUNNING = False
    try:
        room_leave()
    except Exception:
        pass
    srv.server_close()


if __name__ == "__main__":
    main()
