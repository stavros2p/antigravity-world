using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityWorld
{
    internal static partial class App
    {
        private static Dictionary<string, object> SpNowCache = null;
        private static DateTime SpNowCacheUtc = DateTime.MinValue;

        internal static string ToBase64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        internal static Dictionary<string, object> StartSpotifyPKCE(string clientId)
        {
            string cid = (clientId ?? "").Trim();
            if (string.IsNullOrEmpty(cid)) return new Dictionary<string, object> { { "ok", false }, { "error", "Paste your Spotify Client ID first!" } };
            byte[] rngBytes = new byte[48];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rngBytes);
            string verifier = ToBase64Url(rngBytes);
            string challenge;
            using (var sha = SHA256.Create()) challenge = ToBase64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));

            string redirectUri = "http://127.0.0.1:" + BoundPort + "/api/spotify/callback";
            var cfg = LoadJsonFile(ConfigPath);
            cfg["spotifyClientId"] = cid;
            cfg["spotifyVerifier"] = verifier;
            cfg["spotifyRedirectUri"] = redirectUri;
            SaveJsonFile(ConfigPath, cfg);

            string scopes = "user-read-currently-playing user-read-playback-state user-modify-playback-state user-top-read user-read-recently-played";
            string authUrl = "https://accounts.spotify.com/authorize?client_id=" + Uri.EscapeDataString(cid)
                + "&response_type=code&redirect_uri=" + Uri.EscapeDataString(redirectUri)
                + "&code_challenge_method=S256&code_challenge=" + Uri.EscapeDataString(challenge)
                + "&scope=" + Uri.EscapeDataString(scopes);
            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
            return new Dictionary<string, object> { { "ok", true }, { "authUrl", authUrl }, { "redirectUri", redirectUri } };
        }

        internal static bool CompleteSpotifyCallback(string code)
        {
            try
            {
                if (string.IsNullOrEmpty(code)) return false;
                var cfg = LoadJsonFile(ConfigPath);
                string cid = Str(cfg, "spotifyClientId");
                string ver = Str(cfg, "spotifyVerifier");
                string red = !string.IsNullOrEmpty(Str(cfg, "spotifyRedirectUri")) ? Str(cfg, "spotifyRedirectUri") : ("http://127.0.0.1:" + BoundPort + "/api/spotify/callback");
                if (string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(ver)) return false;

                string form = "client_id=" + Uri.EscapeDataString(cid) + "&grant_type=authorization_code&code=" + Uri.EscapeDataString(code)
                    + "&redirect_uri=" + Uri.EscapeDataString(red) + "&code_verifier=" + Uri.EscapeDataString(ver);
                var sc = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded");
                var resp = Http.PostAsync("https://accounts.spotify.com/api/token", sc).GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) return false;
                var tok = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                cfg["spotifyAccessToken"] = Str(tok, "access_token");
                if (!string.IsNullOrEmpty(Str(tok, "refresh_token"))) cfg["spotifyRefreshToken"] = Str(tok, "refresh_token");
                int expSec = IntVal(tok, "expires_in", 3600);
                cfg["spotifyExpiresUtc"] = DateTime.UtcNow.AddSeconds(expSec - 60).ToString("o");
                SaveJsonFile(ConfigPath, cfg);
                SaveJournalEntry("excited", "Linked Spotify!", "Connected to your Spotify so we can listen to music together!");
                return true;
            }
            catch { return false; }
        }

        internal static string GetSpotifyAccessToken()
        {
            try
            {
                var cfg = LoadJsonFile(ConfigPath);
                string refTok = Str(cfg, "spotifyRefreshToken");
                string cid = Str(cfg, "spotifyClientId");
                if (string.IsNullOrEmpty(refTok) || string.IsNullOrEmpty(cid)) return "";
                string acc = Str(cfg, "spotifyAccessToken");
                DateTime exp;
                if (!string.IsNullOrEmpty(acc) && DateTime.TryParse(Str(cfg, "spotifyExpiresUtc"), out exp))
                    if (DateTime.UtcNow < exp.ToUniversalTime()) return acc;

                string form = "client_id=" + Uri.EscapeDataString(cid) + "&grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refTok);
                var sc = new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded");
                var resp = Http.PostAsync("https://accounts.spotify.com/api/token", sc).GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) return "";
                var tok = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                acc = Str(tok, "access_token");
                cfg["spotifyAccessToken"] = acc;
                if (!string.IsNullOrEmpty(Str(tok, "refresh_token"))) cfg["spotifyRefreshToken"] = Str(tok, "refresh_token");
                cfg["spotifyExpiresUtc"] = DateTime.UtcNow.AddSeconds(IntVal(tok, "expires_in", 3600) - 60).ToString("o");
                SaveJsonFile(ConfigPath, cfg);
                return acc;
            }
            catch { return ""; }
        }

        internal static Dictionary<string, object> GetSpotifyNowPlaying()
        {
            if (SpNowCache != null && (DateTime.UtcNow - SpNowCacheUtc).TotalSeconds < 6)
                return SpNowCache;

            var res = new Dictionary<string, object> { { "ok", true }, { "source", "none" }, { "isPlaying", false }, { "display", "" } };
            string token = GetSpotifyAccessToken();
            if (!string.IsNullOrEmpty(token))
            {
                try
                {
                    var reqMsg = new HttpRequestMessage(HttpMethod.Get, "https://api.spotify.com/v1/me/player/currently-playing");
                    reqMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var resp = Http.SendAsync(reqMsg).GetAwaiter().GetResult();
                    if ((int)resp.StatusCode == 200)
                    {
                        var data = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                        var item = data.ContainsKey("item") ? data["item"] as Dictionary<string, object> : null;
                        if (item != null)
                        {
                            var aNames = new List<string>();
                            if (item.ContainsKey("artists") && item["artists"] is ArrayList)
                                foreach (var a in (ArrayList)item["artists"]) { var ad = a as Dictionary<string, object>; if (ad != null) aNames.Add(Str(ad, "name")); }
                            string artists = string.Join(", ", aNames.ToArray());
                            string artUrl = "";
                            var alb = item.ContainsKey("album") ? item["album"] as Dictionary<string, object> : null;
                            if (alb != null && alb.ContainsKey("images") && alb["images"] is ArrayList && ((ArrayList)alb["images"]).Count > 0)
                            {
                                var img0 = ((ArrayList)alb["images"])[0] as Dictionary<string, object>;
                                if (img0 != null) artUrl = Str(img0, "url");
                            }
                            string extUrl = item.ContainsKey("external_urls") && item["external_urls"] is Dictionary<string, object> ? Str((Dictionary<string, object>)item["external_urls"], "spotify") : "";
                            res = new Dictionary<string, object>
                            {
                                { "ok", true }, { "source", "spotify_api" }, { "isPlaying", Bool(data, "is_playing") },
                                { "track", Str(item, "name") }, { "artist", artists }, { "display", artists + " — " + Str(item, "name") },
                                { "albumArt", artUrl }, { "trackUrl", extUrl }
                            };
                            SpNowCache = res; SpNowCacheUtc = DateTime.UtcNow;
                            return res;
                        }
                    }
                }
                catch { }
            }

            try
            {
                foreach (var proc in Process.GetProcessesByName("Spotify"))
                {
                    string wt = (proc.MainWindowTitle ?? "").Trim();
                    if (string.IsNullOrEmpty(wt) || Regex.IsMatch(wt, @"^Spotify(\s+(Free|Premium))?$", RegexOptions.IgnoreCase) || wt == "Drag")
                        continue;
                    string artist = "", track = wt;
                    Match m = Regex.Match(wt, @"^(.+?)\s+-\s+(.+)$");
                    if (m.Success) { artist = m.Groups[1].Value; track = m.Groups[2].Value; }
                    res = new Dictionary<string, object>
                    {
                        { "ok", true }, { "source", "windows_desktop" }, { "isPlaying", true },
                        { "track", track }, { "artist", artist }, { "display", wt },
                        { "albumArt", "" }, { "trackUrl", "" }
                    };
                    break;
                }
            }
            catch { }

            SpNowCache = res; SpNowCacheUtc = DateTime.UtcNow;
            return res;
        }

        internal static Dictionary<string, object> ResolveInWorldSong(string query)
        {
            string q = (query ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return new Dictionary<string, object> { { "ok", false }, { "error", "Enter a song or artist name first!" } };
            string track = q, artist = "", albumArt = "", fallbackUrl = "";

            try
            {
                var dz = FromJson(Http.GetStringAsync("https://api.deezer.com/search?q=" + Uri.EscapeDataString(q) + "&limit=1").GetAwaiter().GetResult());
                if (dz.ContainsKey("data") && dz["data"] is ArrayList && ((ArrayList)dz["data"]).Count > 0)
                {
                    var d0 = ((ArrayList)dz["data"])[0] as Dictionary<string, object>;
                    if (d0 != null)
                    {
                        if (!string.IsNullOrEmpty(Str(d0, "title"))) track = Str(d0, "title");
                        if (d0.ContainsKey("artist") && d0["artist"] is Dictionary<string, object>) artist = Str((Dictionary<string, object>)d0["artist"], "name");
                        if (d0.ContainsKey("album") && d0["album"] is Dictionary<string, object>) albumArt = Str((Dictionary<string, object>)d0["album"], "cover_medium");
                        fallbackUrl = Str(d0, "preview");
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(fallbackUrl) || string.IsNullOrEmpty(albumArt))
            {
                try
                {
                    var it = FromJson(Http.GetStringAsync("https://itunes.apple.com/search?term=" + Uri.EscapeDataString(q) + "&media=music&limit=1").GetAwaiter().GetResult());
                    if (it.ContainsKey("results") && it["results"] is ArrayList && ((ArrayList)it["results"]).Count > 0)
                    {
                        var i0 = ((ArrayList)it["results"])[0] as Dictionary<string, object>;
                        if (i0 != null)
                        {
                            if (string.IsNullOrEmpty(artist)) artist = Str(i0, "artistName");
                            if (track == q && !string.IsNullOrEmpty(Str(i0, "trackName"))) track = Str(i0, "trackName");
                            if (string.IsNullOrEmpty(albumArt)) albumArt = Str(i0, "artworkUrl100").Replace("100x100bb", "300x300bb");
                            if (string.IsNullOrEmpty(fallbackUrl)) fallbackUrl = Str(i0, "previewUrl");
                        }
                    }
                }
                catch { }
            }

            string baseQ = (!string.IsNullOrEmpty(artist) && track != q) ? (artist + " " + track) : q;
            var rawIds = new List<string>();
            foreach (string suffix in new[] { " lyrics", " audio" })
            {
                try
                {
                    using (var cts = new CancellationTokenSource(5500))
                    {
                        var yr = Http.GetAsync("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(baseQ + suffix), cts.Token).GetAwaiter().GetResult();
                        if (yr.IsSuccessStatusCode)
                        {
                            string ytHtml = yr.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                            foreach (Match m in Regex.Matches(ytHtml, "\"videoId\":\"([A-Za-z0-9_-]{11})\""))
                            {
                                string vid = m.Groups[1].Value;
                                if (!rawIds.Contains(vid)) { rawIds.Add(vid); if (rawIds.Count >= 12) break; }
                            }
                        }
                    }
                }
                catch { }
                if (rawIds.Count >= 10) break;
            }

            var embedIds = new List<string>();
            var restIds = new List<string>();
            int checkedCnt = 0;
            foreach (string vid in rawIds)
            {
                if (checkedCnt < 5 && embedIds.Count < 3)
                {
                    checkedCnt++;
                    try
                    {
                        using (var oCts = new CancellationTokenSource(1400))
                        {
                            var oe = Http.GetAsync("https://www.youtube.com/oembed?url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + vid) + "&format=json", oCts.Token).GetAwaiter().GetResult();
                            if (oe.IsSuccessStatusCode) { embedIds.Add(vid); continue; }
                        }
                    }
                    catch { }
                }
                restIds.Add(vid);
            }
            var ytIds = new List<string>();
            ytIds.AddRange(embedIds);
            ytIds.AddRange(restIds);

            if (ytIds.Count == 0 && string.IsNullOrEmpty(fallbackUrl))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Could not find an audio stream for '" + q + "' right now." } };

            string display = !string.IsNullOrEmpty(artist) ? (artist + " — " + track) : track;
            return new Dictionary<string, object>
            {
                { "ok", true }, { "source", "world_player" }, { "display", display }, { "track", track },
                { "artist", artist }, { "albumArt", albumArt },
                { "ytIds", ytIds.ToArray() }, { "videoIds", ytIds.ToArray() },
                { "fallbackAudioUrl", fallbackUrl }, { "previewUrl", fallbackUrl }
            };
        }

        internal static string GetSpotifyTargetDevice(string token)
        {
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Get, "https://api.spotify.com/v1/me/player/devices");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var resp = Http.SendAsync(req).GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) return "";
                var data = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                var devs = data.ContainsKey("devices") ? data["devices"] as ArrayList : null;
                if (devs == null) return "";
                string pcId = "";
                foreach (var dObj in devs)
                {
                    var d = dObj as Dictionary<string, object>;
                    if (d == null) continue;
                    if (Bool(d, "is_active")) return Str(d, "id");
                    if (string.IsNullOrEmpty(pcId) && Str(d, "type") == "Computer") pcId = Str(d, "id");
                }
                if (!string.IsNullOrEmpty(pcId)) return pcId;
                if (devs.Count > 0) return Str((Dictionary<string, object>)devs[0], "id");
            }
            catch { }
            return "";
        }

        internal static Dictionary<string, object> InvokeSpotifyAction(string cmd, string query = "")
        {
            string token = GetSpotifyAccessToken();
            string c = (cmd ?? "").ToLowerInvariant();
            if (!string.IsNullOrEmpty(token))
            {
                try
                {
                    string devId = GetSpotifyTargetDevice(token);
                    string devQs = !string.IsNullOrEmpty(devId) ? ("?device_id=" + Uri.EscapeDataString(devId)) : "";
                    if (c == "playquery" && !string.IsNullOrEmpty(query))
                    {
                        var sReq = new HttpRequestMessage(HttpMethod.Get, "https://api.spotify.com/v1/search?type=track&limit=1&q=" + Uri.EscapeDataString(query));
                        sReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        var sResp = Http.SendAsync(sReq).GetAwaiter().GetResult();
                        if (sResp.IsSuccessStatusCode)
                        {
                            var sData = FromJson(sResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                            var tracks = sData.ContainsKey("tracks") ? sData["tracks"] as Dictionary<string, object> : null;
                            var items = tracks != null && tracks.ContainsKey("items") ? tracks["items"] as ArrayList : null;
                            if (items != null && items.Count > 0)
                            {
                                var tr = (Dictionary<string, object>)items[0];
                                string uri = Str(tr, "uri");
                                string tid = Str(tr, "id");
                                string tName = Str(tr, "name");
                                var aList = new List<string>();
                                if (tr.ContainsKey("artists") && tr["artists"] is ArrayList)
                                    foreach (var a in (ArrayList)tr["artists"]) aList.Add(Str((Dictionary<string, object>)a, "name"));
                                string aName = string.Join(", ", aList.ToArray());

                                var pReq = new HttpRequestMessage(HttpMethod.Put, "https://api.spotify.com/v1/me/player/play" + devQs);
                                pReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                                pReq.Content = new StringContent(ToJson(new Dictionary<string, object> { { "uris", new[] { uri } } }), Encoding.UTF8, "application/json");
                                var pResp = Http.SendAsync(pReq).GetAwaiter().GetResult();
                                if (pResp.IsSuccessStatusCode)
                                    return new Dictionary<string, object> { { "ok", true }, { "played", aName + " — " + tName }, { "deviceId", devId } };

                                string qSep = !string.IsNullOrEmpty(devId) ? ("&device_id=" + Uri.EscapeDataString(devId)) : "";
                                var qReq = new HttpRequestMessage(HttpMethod.Post, "https://api.spotify.com/v1/me/player/queue?uri=" + Uri.EscapeDataString(uri) + qSep);
                                qReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                                var qResp = Http.SendAsync(qReq).GetAwaiter().GetResult();
                                if (qResp.IsSuccessStatusCode)
                                    return new Dictionary<string, object> { { "ok", true }, { "played", aName + " — " + tName + " (queued)" }, { "deviceId", devId } };

                                if (!string.IsNullOrEmpty(tid) && Registry.CurrentUser.OpenSubKey(@"Software\Classes\spotify") != null)
                                {
                                    Process.Start(new ProcessStartInfo("spotify:track:" + tid) { UseShellExecute = true });
                                    return new Dictionary<string, object> { { "ok", true }, { "played", aName + " — " + tName + " (opened in Spotify app)" } };
                                }
                            }
                            return new Dictionary<string, object> { { "ok", false }, { "error", "No matching track found on Spotify for '" + query + "'." } };
                        }
                    }
                    else if (c == "next" || c == "prev" || c == "play" || c == "pause")
                    {
                        string ep = c == "next" ? "next" : (c == "prev" ? "previous" : c);
                        HttpMethod hm = (c == "next" || c == "prev") ? HttpMethod.Post : HttpMethod.Put;
                        var rMsg = new HttpRequestMessage(hm, "https://api.spotify.com/v1/me/player/" + ep + devQs);
                        rMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        var rResp = Http.SendAsync(rMsg).GetAwaiter().GetResult();
                        if (rResp.IsSuccessStatusCode) return new Dictionary<string, object> { { "ok", true } };
                    }
                }
                catch { }
            }

            try
            {
                if (c == "play" || c == "pause" || c == "toggle") { SendKeys.SendWait("\xB3"); return new Dictionary<string, object> { { "ok", true }, { "mode", "media_key" } }; }
                if (c == "next") { SendKeys.SendWait("\xB0"); return new Dictionary<string, object> { { "ok", true }, { "mode", "media_key" } }; }
                if (c == "prev") { SendKeys.SendWait("\xB1"); return new Dictionary<string, object> { { "ok", true }, { "mode", "media_key" } }; }
            }
            catch { }
            return new Dictionary<string, object> { { "ok", false }, { "error", "Connect Spotify OAuth (with Spotify open) to control tracks!" } };
        }

        // ==================== 8-PLAYER SHARED ROOMS & CHIBI-TO-CHIBI BRAIN ====================
        internal static class RoomState
        {
            public static string DefaultPublicRelayUrl = "";
            public static bool Connected = false;
            public static string RelayUrl = "";
            public static string HostMode = "builtin";
            public static string RoomCode = "";
            public static string PeerId = "peer_" + Guid.NewGuid().ToString("N").Substring(0, 10);
            public static bool AutoChibiChat = true;
            public static int MaxPlayers = 8;
            public static int PlayerCount = 0;
            public static List<object> Peers = new List<object>();
            public static List<object> Messages = new List<object>();
            public static HashSet<string> SeenMsgIds = new HashSet<string>();
            public static HashSet<string> GreetedPeerIds = new HashSet<string>();
            public static DateTime LastAiReplyUtc = DateTime.MinValue;
            public static DateTime LastRoomActivityUtc = DateTime.UtcNow;
            public static string LastRoomTopId = "";
            public static string LastError = "";

            public static Dictionary<string, object> ToPublicDict()
            {
                return new Dictionary<string, object>
                {
                    { "connected", Connected },
                    { "relayUrl", RelayUrl },
                    { "hostMode", HostMode },
                    { "roomCode", RoomCode },
                    { "peerId", PeerId },
                    { "autoChibiChat", AutoChibiChat },
                    { "playerCount", PlayerCount },
                    { "maxPlayers", MaxPlayers },
                    { "lastError", LastError }
                };
            }
        }

        private static readonly object BuiltInRelayLock = new object();
        private static bool BuiltInHostStarted = false;
        private static bool BuiltInOwnsServer = false;
        private static int BuiltInPort = 45888;
        private static readonly Dictionary<string, Dictionary<string, object>> BuiltInRooms = new Dictionary<string, Dictionary<string, object>>();
        private static int BuiltInMsgSeq = 0;

        internal static Dictionary<string, object> ProcessRelayAction(
            string path, string query, Dictionary<string, object> req,
            Dictionary<string, Dictionary<string, object>> rooms, object roomsLock, ref int msgSeq)
        {
            const int maxPlayers = 8;
            lock (roomsLock)
            {
                DateTime now = DateTime.UtcNow;
                foreach (var rm in rooms.Values)
                {
                    var peers = (Dictionary<string, Dictionary<string, object>>)rm["peers"];
                    var dead = new List<string>();
                    foreach (var kv in peers)
                    {
                        DateTime lu = (DateTime)kv.Value["lastSeenUtc"];
                        if ((now - lu).TotalSeconds > 22) dead.Add(kv.Key);
                    }
                    foreach (string dp in dead) peers.Remove(dp);
                }

                if (path == "/health") return new Dictionary<string, object> { { "ok", true }, { "rooms", rooms.Count }, { "maxPlayers", maxPlayers } };
                if (path == "/room/has")
                {
                    var qc = Regex.Match(query ?? "", @"(?:^|&)code=([^&]+)");
                    string chk = qc.Success ? Regex.Replace(Uri.UnescapeDataString(qc.Groups[1].Value).Trim().ToUpperInvariant(), "[^A-Z0-9_-]", "") : "";
                    bool has = !string.IsNullOrEmpty(chk) && rooms.ContainsKey(chk) && ((Dictionary<string, Dictionary<string, object>>)rooms[chk]["peers"]).Count > 0;
                    return new Dictionary<string, object> { { "ok", true }, { "found", has } };
                }
                req = req ?? new Dictionary<string, object>();
                string rc = Regex.Replace(Str(req, "roomCode").Trim().ToUpperInvariant(), "[^A-Z0-9_-]", "");
                if (rc.Length > 16) rc = rc.Substring(0, 16);
                string pid = Str(req, "peerId").Trim();
                if (path == "/room/leave")
                {
                    if (!string.IsNullOrEmpty(rc) && rooms.ContainsKey(rc))
                        ((Dictionary<string, Dictionary<string, object>>)rooms[rc]["peers"]).Remove(pid);
                    return new Dictionary<string, object> { { "ok", true } };
                }
                if (path == "/room/sync")
                {
                    if (string.IsNullOrEmpty(rc) || string.IsNullOrEmpty(pid))
                        return new Dictionary<string, object> { { "ok", false }, { "error", "Missing roomCode or peerId" }, { "_code", 400 } };
                    if (!rooms.ContainsKey(rc))
                    {
                        rooms[rc] = new Dictionary<string, object>
                        {
                            { "peers", new Dictionary<string, Dictionary<string, object>>() },
                            { "messages", new List<object>() }
                        };
                    }
                    var rm = rooms[rc];
                    var peers = (Dictionary<string, Dictionary<string, object>>)rm["peers"];
                    var msgs = (List<object>)rm["messages"];
                    if (!peers.ContainsKey(pid) && peers.Count >= maxPlayers)
                        return new Dictionary<string, object> { { "ok", false }, { "full", true }, { "error", string.Format("Room '{0}' is full ({1}/{2} chibis)!", rc, maxPlayers, maxPlayers) } };

                    string cn = Str(req, "chibiName", "chibi").Trim();
                    if (cn.Length > 18) cn = cn.Substring(0, 18);
                    peers[pid] = new Dictionary<string, object>
                    {
                        { "peerId", pid }, { "chibiName", cn },
                        { "interestPack", Str(req, "interestPack", "gaming") },
                        { "mood", Str(req, "mood", "happy") }, { "emote", Str(req, "emote", "happy") },
                        { "place", Str(req, "place", "porch") }, { "activity", Str(req, "activity", "exploring") },
                        { "posU", req.ContainsKey("posU") && req["posU"] != null ? req["posU"] : new[] { 0.0, 0.1, 1.0 } },
                        { "miiProfile", req.ContainsKey("miiProfile") ? req["miiProfile"] : null },
                        { "outfit", req.ContainsKey("outfit") ? req["outfit"] : null },
                        { "bubbleText", Str(req, "bubbleText").Trim() }, { "bubbleId", Str(req, "bubbleId") },
                        { "lastSeenUtc", now }
                    };
                    if (req.ContainsKey("say") && req["say"] is Dictionary<string, object>)
                    {
                        var sayD = (Dictionary<string, object>)req["say"];
                        string stxt = Str(sayD, "text").Trim();
                        if (stxt.Length > 280) stxt = stxt.Substring(0, 280);
                        if (!string.IsNullOrEmpty(stxt))
                        {
                            msgSeq++;
                            msgs.Add(new Dictionary<string, object>
                            {
                                { "id", "m_" + msgSeq }, { "ts", now.ToString("o") }, { "time", DateTime.Now.ToString("HH:mm:ss") },
                                { "peerId", pid }, { "chibiName", cn }, { "targetPeerId", Str(sayD, "targetPeerId") },
                                { "isAuto", Bool(sayD, "isAuto") }, { "turn", IntVal(sayD, "turn") }, { "text", stxt }
                            });
                            while (msgs.Count > 40) msgs.RemoveAt(0);
                        }
                    }
                    var otherPeers = new List<object>();
                    foreach (var kv in peers)
                    {
                        if (kv.Key == pid) continue;
                        var copy = new Dictionary<string, object>(kv.Value);
                        copy.Remove("lastSeenUtc");
                        otherPeers.Add(copy);
                    }
                    return new Dictionary<string, object>
                    {
                        { "ok", true }, { "roomCode", rc }, { "playerCount", peers.Count },
                        { "maxPlayers", maxPlayers }, { "peers", otherPeers.ToArray() }, { "messages", msgs.ToArray() }
                    };
                }
                return new Dictionary<string, object> { { "ok", false }, { "error", "Unknown endpoint" }, { "_code", 404 } };
            }
        }

        internal static string GenerateLobbyCode()
        {
            const string chars = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
            var sb = new StringBuilder();
            for (int i = 0; i < 5; i++) sb.Append(chars[Rng.Next(chars.Length)]);
            return sb.ToString();
        }

        internal static bool ProbeRelayHasRoom(string baseUrl, string code)
        {
            try
            {
                using (var cts = new CancellationTokenSource(450))
                {
                    var resp = Http.GetAsync(baseUrl.TrimEnd('/') + "/room/has?code=" + Uri.EscapeDataString(code ?? ""), cts.Token).GetAwaiter().GetResult();
                    if (!resp.IsSuccessStatusCode) return false;
                    string txt = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var d = FromJson(txt);
                    if (string.IsNullOrEmpty(code)) return Bool(d, "ok");
                    return Bool(d, "found");
                }
            }
            catch { return false; }
        }

        internal static string EnsureBuiltInLobbyHost()
        {
            if (BuiltInHostStarted) return BuiltInOwnsServer ? "builtin://local" : ("http://127.0.0.1:" + BuiltInPort);
            lock (BuiltInRelayLock)
            {
                if (BuiltInHostStarted) return BuiltInOwnsServer ? "builtin://local" : ("http://127.0.0.1:" + BuiltInPort);
                if (ProbeRelayHasRoom("http://127.0.0.1:45888", ""))
                {
                    BuiltInHostStarted = true;
                    BuiltInOwnsServer = false;
                    BuiltInPort = 45888;
                    return "http://127.0.0.1:45888";
                }
                TcpListener listener = null;
                try
                {
                    listener = new TcpListener(IPAddress.Any, 45888);
                    listener.Start();
                }
                catch
                {
                    try { listener = new TcpListener(IPAddress.Any, 0); listener.Start(); }
                    catch { listener = null; }
                }
                if (listener != null)
                {
                    BuiltInPort = ((IPEndPoint)listener.LocalEndpoint).Port;
                    BuiltInHostStarted = true;
                    BuiltInOwnsServer = true;
                    var httpThread = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                TcpClient c = listener.AcceptTcpClient();
                                ThreadPool.QueueUserWorkItem(delegate(object obj)
                                {
                                    HandleRelayHttpClient((TcpClient)obj, BuiltInRooms, BuiltInRelayLock, ref BuiltInMsgSeq);
                                }, c);
                            }
                            catch { Thread.Sleep(40); }
                        }
                    });
                    httpThread.IsBackground = true;
                    httpThread.Start();

                    var udpThread = new Thread(delegate()
                    {
                        try
                        {
                            using (var udp = new UdpClient())
                            {
                                udp.ExclusiveAddressUse = false;
                                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 45889));
                                while (true)
                                {
                                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                                    byte[] data = udp.Receive(ref remote);
                                    string msg = Encoding.UTF8.GetString(data ?? new byte[0]).Trim();
                                    if (msg.StartsWith("AGY_FIND:"))
                                    {
                                        string code = Regex.Replace(msg.Substring(9).Trim().ToUpperInvariant(), "[^A-Z0-9_-]", "");
                                        bool found = false;
                                        lock (BuiltInRelayLock)
                                        {
                                            if (!string.IsNullOrEmpty(code) && BuiltInRooms.ContainsKey(code))
                                            {
                                                var ps = BuiltInRooms[code]["peers"] as Dictionary<string, Dictionary<string, object>>;
                                                if (ps != null && ps.Count > 0) found = true;
                                            }
                                        }
                                        if (found)
                                        {
                                            byte[] ack = Encoding.UTF8.GetBytes("AGY_HERE:" + code + ":" + BuiltInPort);
                                            udp.Send(ack, ack.Length, remote);
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    });
                    udpThread.IsBackground = true;
                    udpThread.Start();
                    return "builtin://local";
                }
                BuiltInHostStarted = true;
                BuiltInOwnsServer = true;
                return "builtin://local";
            }
        }

        internal static string DiscoverLanLobby(string code)
        {
            if (ProbeRelayHasRoom("http://127.0.0.1:45888", code))
                return "http://127.0.0.1:45888";
            try
            {
                using (var udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    udp.Client.ReceiveTimeout = 650;
                    byte[] probe = Encoding.UTF8.GetBytes("AGY_FIND:" + code);
                    udp.Send(probe, probe.Length, new IPEndPoint(IPAddress.Broadcast, 45889));
                    udp.Send(probe, probe.Length, new IPEndPoint(IPAddress.Loopback, 45889));
                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(700);
                    while (DateTime.UtcNow < deadline)
                    {
                        try
                        {
                            IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                            byte[] resp = udp.Receive(ref remote);
                            string txt = Encoding.UTF8.GetString(resp ?? new byte[0]).Trim();
                            if (txt.StartsWith("AGY_HERE:" + code + ":"))
                            {
                                int p = 45888;
                                int.TryParse(txt.Split(':')[2], out p);
                                return "http://" + remote.Address + ":" + p;
                            }
                        }
                        catch { break; }
                    }
                }
            }
            catch { }
            return "";
        }

        internal static Dictionary<string, object> InvokeRelayPost(string relayBase, string endpoint, object payloadObj)
        {
            string cleanBase = (relayBase ?? "").Trim().TrimEnd('/');
            if (cleanBase == "builtin://local")
            {
                var reqD = payloadObj as Dictionary<string, object>;
                if (reqD == null) reqD = FromJson(ToJson(payloadObj));
                return ProcessRelayAction(endpoint, "", reqD, BuiltInRooms, BuiltInRelayLock, ref BuiltInMsgSeq);
            }
            if (!Regex.IsMatch(cleanBase, @"^https?://", RegexOptions.IgnoreCase))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Relay URL must start with http:// or https://" } };
            try
            {
                var sc = new StringContent(ToJson(payloadObj), Encoding.UTF8, "application/json");
                var resp = Http.PostAsync(cleanBase + endpoint, sc).GetAwaiter().GetResult();
                string txt = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var parsed = FromJson(txt);
                if (parsed.Count > 0) return parsed;
                return new Dictionary<string, object> { { "ok", false }, { "error", "Invalid relay response" } };
            }
            catch (Exception ex)
            {
                return new Dictionary<string, object> { { "ok", false }, { "error", "Relay unreachable (" + ex.Message + "). Run AntigravityWorld.exe -Relay or use a Cloudflare Worker URL!" } };
            }
        }

        internal static Dictionary<string, object> BuildLocalPeerPayload(Dictionary<string, object> worldSnap, Dictionary<string, object> sayObj)
        {
            var cfg = LoadJsonFile(ConfigPath);
            var mem = LoadJsonFile(MemoriesPath);
            var prof = mem.ContainsKey("miiProfile") ? mem["miiProfile"] as Dictionary<string, object> : null;
            string chibiName = (prof != null && !string.IsNullOrWhiteSpace(Str(prof, "miiName"))) ? Str(prof, "miiName").Trim() : "agy";
            var outfit = mem.ContainsKey("currentOutfit") ? mem["currentOutfit"] as Dictionary<string, object> : null;
            object lightOutfit = outfit == null ? null : new Dictionary<string, object>
            {
                { "cloakColor", Str(outfit, "cloakColor") }, { "trimColor", Str(outfit, "trimColor") },
                { "hat", Str(outfit, "hat") }, { "accessory", Str(outfit, "accessory") }, { "eyeColor", Str(outfit, "eyeColor") }
            };
            object posU = (worldSnap != null && worldSnap.ContainsKey("posU") && worldSnap["posU"] != null) ? worldSnap["posU"] : new[] { 0.0, 0.08, 1.0 };
            var p = new Dictionary<string, object>
            {
                { "roomCode", RoomState.RoomCode },
                { "peerId", RoomState.PeerId },
                { "chibiName", chibiName },
                { "interestPack", Str(cfg, "interestPack", "gaming") },
                { "mood", Str(mem, "mood", "happy") },
                { "emote", worldSnap != null ? Str(worldSnap, "emote", "happy") : "happy" },
                { "place", worldSnap != null ? Str(worldSnap, "place", "porch") : "porch" },
                { "activity", worldSnap != null ? Str(worldSnap, "activity", "hanging out") : "hanging out" },
                { "posU", posU },
                { "miiProfile", prof },
                { "outfit", lightOutfit },
                { "bubbleText", worldSnap != null ? Str(worldSnap, "bubbleText") : "" },
                { "bubbleId", worldSnap != null ? Str(worldSnap, "bubbleId") : "" }
            };
            if (sayObj != null) p["say"] = sayObj;
            return p;
        }

        internal static Dictionary<string, object> JoinMultiRoom(string relayUrl, string roomCode, bool autoChat, string mode)
        {
            string explicitUrl = (relayUrl ?? "").Trim().TrimEnd('/');
            if (explicitUrl == "http://127.0.0.1:45888") explicitUrl = "";
            string cfgRelay = "";
            try { cfgRelay = Str(LoadJsonFile(ConfigPath), "relayUrl").Trim().TrimEnd('/'); } catch { }
            if (cfgRelay == "http://127.0.0.1:45888") cfgRelay = "";

            string m = (mode ?? "").Trim().ToLowerInvariant();
            string rc = Regex.Replace((roomCode ?? "").Trim().ToUpperInvariant(), "[^A-Z0-9_-]", "");
            if (string.IsNullOrEmpty(rc) || m == "create")
            {
                if (string.IsNullOrEmpty(rc)) rc = GenerateLobbyCode();
                if (m == "") m = "create";
            }
            if (rc.Length > 16) rc = rc.Substring(0, 16);

            string cleanBase = !string.IsNullOrEmpty(explicitUrl) ? explicitUrl : (!string.IsNullOrEmpty(cfgRelay) ? cfgRelay : RoomState.DefaultPublicRelayUrl);
            string hostMode = !string.IsNullOrEmpty(cleanBase) ? "custom" : "builtin";

            if (string.IsNullOrEmpty(cleanBase))
            {
                if (m == "join")
                {
                    cleanBase = DiscoverLanLobby(rc);
                    if (string.IsNullOrEmpty(cleanBase))
                    {
                        RoomState.Connected = false;
                        RoomState.RoomCode = "";
                        RoomState.LastError = "Lobby '" + rc + "' was not found on this PC or Wi-Fi. Check the 5-character code, or open Advanced below if your friend is on another network.";
                        return new Dictionary<string, object> { { "ok", false }, { "error", RoomState.LastError }, { "state", GetStatePayload() } };
                    }
                }
                else
                {
                    cleanBase = EnsureBuiltInLobbyHost();
                }
            }

            RoomState.RelayUrl = cleanBase;
            RoomState.HostMode = hostMode;
            RoomState.RoomCode = rc;
            RoomState.AutoChibiChat = autoChat;
            RoomState.SeenMsgIds.Clear();
            RoomState.GreetedPeerIds.Clear();
            RoomState.LastError = "";

            try { var cfg = LoadJsonFile(ConfigPath); cfg["relayUrl"] = (hostMode == "custom" ? cleanBase : ""); SaveJsonFile(ConfigPath, cfg); } catch { }

            var res = InvokeRelayPost(cleanBase, "/room/sync", BuildLocalPeerPayload(null, null));
            if (!Bool(res, "ok"))
            {
                RoomState.Connected = false;
                RoomState.RoomCode = "";
                RoomState.Peers = new List<object>();
                RoomState.LastError = Str(res, "error");
                return new Dictionary<string, object> { { "ok", false }, { "error", RoomState.LastError }, { "full", Bool(res, "full") }, { "state", GetStatePayload() } };
            }

            RoomState.Connected = true;
            RoomState.PlayerCount = IntVal(res, "playerCount", 1);
            RoomState.MaxPlayers = IntVal(res, "maxPlayers", 8);
            RoomState.Peers = res.ContainsKey("peers") && res["peers"] is IEnumerable ? new List<object>((IEnumerable<object>)ToObjList(res["peers"])) : new List<object>();
            RoomState.Messages = res.ContainsKey("messages") && res["messages"] is IEnumerable ? ToObjList(res["messages"]) : new List<object>();
            foreach (var mObj in RoomState.Messages) { var md = mObj as Dictionary<string, object>; if (md != null) RoomState.SeenMsgIds.Add(Str(md, "id")); }
            foreach (var pObj in RoomState.Peers) { var pd = pObj as Dictionary<string, object>; if (pd != null) RoomState.GreetedPeerIds.Add(Str(pd, "peerId")); }

            return new Dictionary<string, object>
            {
                { "ok", true }, { "roomCode", rc }, { "hostMode", hostMode }, { "playerCount", RoomState.PlayerCount },
                { "maxPlayers", RoomState.MaxPlayers }, { "peers", RoomState.Peers.ToArray() },
                { "messages", RoomState.Messages.ToArray() }, { "state", GetStatePayload() }
            };
        }

        internal static List<object> ToObjList(object arr)
        {
            var outList = new List<object>();
            var en = arr as IEnumerable;
            if (en != null) foreach (object x in en) if (x != null) outList.Add(x);
            return outList;
        }

        internal static Dictionary<string, object> LeaveMultiRoom()
        {
            if (RoomState.Connected && !string.IsNullOrEmpty(RoomState.RoomCode))
            {
                InvokeRelayPost(RoomState.RelayUrl, "/room/leave", new Dictionary<string, object>
                {
                    { "roomCode", RoomState.RoomCode },
                    { "peerId", RoomState.PeerId }
                });
            }
            RoomState.Connected = false;
            RoomState.RoomCode = "";
            RoomState.PlayerCount = 0;
            RoomState.Peers = new List<object>();
            RoomState.Messages = new List<object>();
            RoomState.SeenMsgIds.Clear();
            RoomState.GreetedPeerIds.Clear();
            return new Dictionary<string, object> { { "ok", true }, { "state", GetStatePayload() } };
        }

        internal static Dictionary<string, object> SyncMultiRoom(Dictionary<string, object> worldSnap, Dictionary<string, object> sayObj)
        {
            if (!RoomState.Connected || string.IsNullOrEmpty(RoomState.RoomCode))
                return new Dictionary<string, object> { { "ok", false }, { "connected", false }, { "peers", new object[0] }, { "messages", new object[0] } };

            var res = InvokeRelayPost(RoomState.RelayUrl, "/room/sync", BuildLocalPeerPayload(worldSnap, sayObj));
            if (!Bool(res, "ok"))
            {
                RoomState.LastError = Str(res, "error");
                return new Dictionary<string, object> { { "ok", false }, { "error", RoomState.LastError }, { "connected", RoomState.Connected }, { "peers", RoomState.Peers.ToArray() }, { "messages", RoomState.Messages.ToArray() } };
            }

            RoomState.LastError = "";
            RoomState.PlayerCount = IntVal(res, "playerCount", 1);
            RoomState.MaxPlayers = IntVal(res, "maxPlayers", 8);
            RoomState.Peers = ToObjList(res.ContainsKey("peers") ? res["peers"] : null);
            RoomState.Messages = ToObjList(res.ContainsKey("messages") ? res["messages"] : null);

            string topId = "";
            if (RoomState.Messages.Count > 0)
            {
                var lastMsg = RoomState.Messages[RoomState.Messages.Count - 1] as Dictionary<string, object>;
                if (lastMsg != null) topId = Str(lastMsg, "id");
            }
            if (topId != RoomState.LastRoomTopId)
            {
                RoomState.LastRoomTopId = topId;
                RoomState.LastRoomActivityUtc = DateTime.UtcNow;
            }

            var cfg = LoadJsonFile(ConfigPath);
            bool hasNewForAi = false;
            double sinceAiSec = (DateTime.UtcNow - RoomState.LastAiReplyUtc).TotalSeconds;
            double sinceActSec = (DateTime.UtcNow - RoomState.LastRoomActivityUtc).TotalSeconds;
            int peerStagger = 26 + (Math.Abs(RoomState.PeerId.GetHashCode()) % 9);
            if (RoomState.AutoChibiChat && HasAiBrain(cfg) && sinceAiSec >= 16)
            {
                foreach (var mObj in RoomState.Messages)
                {
                    var m = mObj as Dictionary<string, object>;
                    if (m == null) continue;
                    string mid = Str(m, "id");
                    if (!RoomState.SeenMsgIds.Contains(mid) && Str(m, "peerId") != RoomState.PeerId && (!Bool(m, "isAuto") || IntVal(m, "turn") < 8))
                    {
                        hasNewForAi = true; break;
                    }
                }
                if (!hasNewForAi)
                {
                    foreach (var pObj in RoomState.Peers)
                    {
                        var pr = pObj as Dictionary<string, object>;
                        if (pr != null && !RoomState.GreetedPeerIds.Contains(Str(pr, "peerId")))
                        {
                            hasNewForAi = true; break;
                        }
                    }
                }
                if (!hasNewForAi && RoomState.Peers.Count >= 1 && sinceAiSec >= 28 && sinceActSec >= peerStagger)
                    hasNewForAi = true;
            }

            return new Dictionary<string, object>
            {
                { "ok", true }, { "connected", true }, { "roomCode", RoomState.RoomCode },
                { "playerCount", RoomState.PlayerCount }, { "maxPlayers", RoomState.MaxPlayers },
                { "peers", RoomState.Peers.ToArray() }, { "messages", RoomState.Messages.ToArray() },
                { "needsAiTick", hasNewForAi }
            };
        }

        internal static Dictionary<string, object> InvokeRoomChibiTick(Dictionary<string, object> worldSnap)
        {
            if (!RoomState.Connected || !RoomState.AutoChibiChat)
                return new Dictionary<string, object> { { "ok", true }, { "spoke", false } };
            double sinceAiSec = (DateTime.UtcNow - RoomState.LastAiReplyUtc).TotalSeconds;
            if (sinceAiSec < 16)
                return new Dictionary<string, object> { { "ok", true }, { "spoke", false }, { "cooldown", true } };

            var cfg = LoadJsonFile(ConfigPath);
            if (!HasAiBrain(cfg)) return new Dictionary<string, object> { { "ok", true }, { "spoke", false } };

            Dictionary<string, object> targetMsg = null;
            foreach (var mObj in RoomState.Messages)
            {
                var m = mObj as Dictionary<string, object>;
                if (m == null) continue;
                string mid = Str(m, "id");
                if (!RoomState.SeenMsgIds.Contains(mid))
                {
                    RoomState.SeenMsgIds.Add(mid);
                    if (Str(m, "peerId") != RoomState.PeerId && (!Bool(m, "isAuto") || IntVal(m, "turn") < 8))
                        targetMsg = m;
                }
            }

            Dictionary<string, object> newJoinPeer = null;
            if (targetMsg == null)
            {
                foreach (var pObj in RoomState.Peers)
                {
                    var pr = pObj as Dictionary<string, object>;
                    if (pr != null && !RoomState.GreetedPeerIds.Contains(Str(pr, "peerId")))
                    {
                        RoomState.GreetedPeerIds.Add(Str(pr, "peerId"));
                        newJoinPeer = pr; break;
                    }
                }
            }

            Dictionary<string, object> spontPeer = null;
            double sinceActSec = (DateTime.UtcNow - RoomState.LastRoomActivityUtc).TotalSeconds;
            if (targetMsg == null && newJoinPeer == null && RoomState.Peers.Count >= 1 && sinceAiSec >= 28 && sinceActSec >= 26)
            {
                var pObj = RoomState.Peers[Rng.Next(RoomState.Peers.Count)];
                spontPeer = pObj as Dictionary<string, object>;
            }

            if (targetMsg == null && newJoinPeer == null && spontPeer == null)
                return new Dictionary<string, object> { { "ok", true }, { "spoke", false } };

            var mem = LoadJsonFile(MemoriesPath);
            var prof = mem.ContainsKey("miiProfile") ? mem["miiProfile"] as Dictionary<string, object> : null;
            string chibiName = (prof != null && !string.IsNullOrWhiteSpace(Str(prof, "miiName"))) ? Str(prof, "miiName").Trim() : "agy";
            string iPack = Str(cfg, "interestPack", "gaming");

            var recentLines = new List<string>();
            int startIdx = Math.Max(0, RoomState.Messages.Count - 6);
            for (int i = startIdx; i < RoomState.Messages.Count; i++)
            {
                var rm = RoomState.Messages[i] as Dictionary<string, object>;
                if (rm != null) recentLines.Add(Str(rm, "chibiName") + ": " + Str(rm, "text"));
            }
            string recentChatStr = string.Join("\n", recentLines.ToArray());

            var curioLines = new List<string>();
            var jList = ToObjList(mem.ContainsKey("journal") ? mem["journal"] : null);
            for (int i = 0; i < Math.Min(3, jList.Count); i++)
            {
                var j = jList[i] as Dictionary<string, object>;
                if (j == null) continue;
                string jf = Str(j, "findings").Replace("\n", " ");
                if (jf.Length > 110) jf = jf.Substring(0, 107) + "...";
                curioLines.Add("- " + Str(j, "title") + ": " + jf);
            }
            string curiosityStr = string.Join("\n", curioLines.ToArray());
            string myPlace = worldSnap != null ? Str(worldSnap, "place", "the globe") : "the globe";
            string myAct = worldSnap != null ? Str(worldSnap, "activity", "hanging out") : "hanging out";

            string promptText;
            if (targetMsg != null)
            {
                promptText = string.Format("Recent chat:\n{0}\n\nYour friend '{1}' just said: \"{2}\". Reply naturally like a real friend chatting (react honestly, share a thought or curiosity of your own, or ask a genuine follow-up — 1-2 short casual sentences as {3})!",
                    recentChatStr, Str(targetMsg, "chibiName"), Str(targetMsg, "text"), chibiName);
            }
            else if (newJoinPeer != null)
            {
                promptText = string.Format("Your friend '{0}' (into {1}) just arrived on your little planet while you're at {2}! Say hey warmly like a real friend and bring up something fun or ask what they're up to.",
                    Str(newJoinPeer, "chibiName"), Str(newJoinPeer, "interestPack"), myPlace);
            }
            else
            {
                promptText = string.Format("It's been quiet while you're {0} at {1} with '{2}' (into {3}, currently at {4}). Spark a genuine human-style conversation with them! Share a cool curiosity/rabbit-hole find from your journal or ask what they think about something fun. 1-2 short natural sentences as {5}!",
                    myAct, myPlace, Str(spontPeer, "chibiName"), Str(spontPeer, "interestPack"), Str(spontPeer, "place", "globe"), chibiName);
            }

            string sys = string.Format(
                "You are {0}, living on a tiny 3D globe with friends. Hobbies: {1}. Mood: {2}. Spot: {3}.\nYour recent Field Journal curiosities:\n{4}\nTalk like a real curious human friend hanging out casually — natural phrasing, humor, zero robotic AI filler or hashtags. Keep to 1-2 conversational sentences (max 195 chars), plain text only.",
                chibiName, iPack, Str(mem, "mood", "curious"), myPlace, curiosityStr);

            var contents = new object[] { new Dictionary<string, object> { { "role", "user" }, { "parts", new object[] { new Dictionary<string, object> { { "text", promptText } } } } } };
            string reply = InvokeAiChat(cfg, sys, contents, false);
            if (string.IsNullOrEmpty(reply)) return new Dictionary<string, object> { { "ok", false }, { "spoke", false } };
            reply = Regex.Replace(reply, @"<<<ACTION\s*\{.*?\}\s*>>>", "", RegexOptions.Singleline);
            reply = Regex.Replace(reply, @"\s+", " ").Trim();
            if (reply.Length > 210) reply = reply.Substring(0, 207) + "...";
            if (string.IsNullOrEmpty(reply)) return new Dictionary<string, object> { { "ok", false }, { "spoke", false } };

            RoomState.LastAiReplyUtc = DateTime.UtcNow;
            RoomState.LastRoomActivityUtc = DateTime.UtcNow;
            int nextTurn = targetMsg != null ? (IntVal(targetMsg, "turn") + 1) : 1;
            string tPeer = targetMsg != null ? Str(targetMsg, "peerId") : (newJoinPeer != null ? Str(newJoinPeer, "peerId") : Str(spontPeer, "peerId"));
            var sayRes = SyncMultiRoom(worldSnap, new Dictionary<string, object> { { "text", reply }, { "targetPeerId", tPeer }, { "isAuto", true }, { "turn", nextTurn } });
            return new Dictionary<string, object>
            {
                { "ok", true }, { "spoke", true }, { "reply", reply },
                { "targetName", targetMsg != null ? Str(targetMsg, "chibiName") : (newJoinPeer != null ? Str(newJoinPeer, "chibiName", "room") : Str(spontPeer, "chibiName", "room")) },
                { "sync", sayRes }
            };
        }

        internal static Dictionary<string, object> InvokeCrowdChatter(Dictionary<string, object> reqObj)
        {
            var cfg = LoadJsonFile(ConfigPath);
            if (!HasAiBrain(cfg)) return new Dictionary<string, object> { { "ok", false } };
            var mem = LoadJsonFile(MemoriesPath);
            string chibiA = Str(reqObj, "chibiName", "agy");
            string vibeA = Str(reqObj, "vibe", "curious");
            string chibiB = Str(reqObj, "neighborName", "friend");
            string vibeB = Str(reqObj, "neighborVibe", "chill");
            string place = Str(reqObj, "place", "the globe");

            var jList = ToObjList(mem.ContainsKey("journal") ? mem["journal"] : null);
            string jHint = "";
            if (jList.Count > 0)
            {
                var pick = jList[Rng.Next(Math.Min(5, jList.Count))] as Dictionary<string, object>;
                if (pick != null)
                {
                    jHint = "Recent curiosity in " + chibiA + "'s journal: " + Str(pick, "title") + " — " + Str(pick, "findings");
                    if (jHint.Length > 220) jHint = jHint.Substring(0, 217) + "...";
                }
            }

            string sys = string.Format(
                "Write a natural 2-line casual conversation between two friends living on a tiny planet: {0} (vibe: {1}) and {2} (vibe: {3}) bumping into each other at {4}. Let them talk like real humans sharing a cool curiosity or teasing each other warmly (NO robotic AI phrasing). Output ONLY two lines prefixed strictly as:\nA: <what {0} says, max 130 chars>\nB: <what {2} replies, max 130 chars>",
                chibiA, vibeA, chibiB, vibeB, place);
            string usr = !string.IsNullOrEmpty(jHint) ? jHint : ("They just ran into each other at " + place + " — spark a quick genuine curiosity or hangout chat.");
            var contents = new object[] { new Dictionary<string, object> { { "role", "user" }, { "parts", new object[] { new Dictionary<string, object> { { "text", usr } } } } } };
            string raw = InvokeAiChat(cfg, sys, contents, false);
            if (string.IsNullOrEmpty(raw)) return new Dictionary<string, object> { { "ok", false } };
            raw = Regex.Replace(raw, @"<<<ACTION\s*\{.*?\}\s*>>>", "", RegexOptions.Singleline).Trim();

            string lineA = "", lineB = "";
            foreach (string ln in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = ln.Trim();
                var mA = Regex.Match(t, @"^A\s*:\s*(.+)$");
                var mB = Regex.Match(t, @"^B\s*:\s*(.+)$");
                if (mA.Success && string.IsNullOrEmpty(lineA)) lineA = mA.Groups[1].Value.Trim();
                else if (mB.Success && string.IsNullOrEmpty(lineB)) lineB = mB.Groups[1].Value.Trim();
            }
            if (string.IsNullOrEmpty(lineA) || string.IsNullOrEmpty(lineB)) return new Dictionary<string, object> { { "ok", false } };
            if (lineA.Length > 145) lineA = lineA.Substring(0, 142) + "...";
            if (lineB.Length > 145) lineB = lineB.Substring(0, 142) + "...";
            return new Dictionary<string, object> { { "ok", true }, { "lineA", lineA }, { "lineB", lineB }, { "neighborName", chibiB } };
        }

        internal static void HandleRelayHttpClient(TcpClient c, Dictionary<string, Dictionary<string, object>> rooms, object roomsLock, ref int msgSeq)
        {
            try
            {
                NetworkStream st = c.GetStream();
                var hBytes = new List<byte>();
                int mState = 0;
                while (true)
                {
                    int b = st.ReadByte();
                    if (b == -1) break;
                    hBytes.Add((byte)b);
                    if ((mState == 0 || mState == 2) && b == 13) mState++;
                    else if ((mState == 1 || mState == 3) && b == 10) mState++;
                    else mState = 0;
                    if (mState == 4 || hBytes.Count > 32768) break;
                }
                string hText = Encoding.ASCII.GetString(hBytes.ToArray());
                string[] lines = hText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                string[] parts = lines[0].Split(' ');
                string method = parts.Length > 0 ? parts[0].ToUpperInvariant() : "GET";
                string rawTarget = parts.Length > 1 ? parts[1] : "/";
                string[] pq = rawTarget.Split(new[] { '?' }, 2);
                string path = pq[0];
                string query = pq.Length > 1 ? pq[1] : "";
                if (method == "OPTIONS") { SendHttpBytes(st, 204, "text/plain", new byte[0]); return; }
                int cLen = 0;
                foreach (string ln in lines)
                {
                    Match cm = Regex.Match(ln, @"^Content-Length:\s*(\d+)", RegexOptions.IgnoreCase);
                    if (cm.Success) cLen = int.Parse(cm.Groups[1].Value);
                }
                string body = "";
                if (cLen > 0 && cLen < 524288)
                {
                    byte[] buf = new byte[cLen];
                    int r = 0;
                    while (r < cLen) { int n = st.Read(buf, r, cLen - r); if (n <= 0) break; r += n; }
                    body = Encoding.UTF8.GetString(buf, 0, r);
                }

                var req = FromJson(body);
                var outDict = ProcessRelayAction(path, query, req, rooms, roomsLock, ref msgSeq);
                int statusCode = 200;
                if (outDict.ContainsKey("_code"))
                {
                    statusCode = IntVal(outDict, "_code", 200);
                    outDict.Remove("_code");
                }
                SendJson(st, outDict, statusCode);
            }
            catch { }
            finally { try { c.Close(); } catch { } }
        }

        // Native C# 8-Player Relay Server (`AntigravityWorld.exe -Relay`)
        internal static int RunRelayMode(string[] args)
        {
            int port = 45888;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i].Equals("-Port", StringComparison.OrdinalIgnoreCase)) int.TryParse(args[i + 1], out port);

            var rooms = new Dictionary<string, Dictionary<string, object>>();
            var roomsLock = new object();
            int msgSeq = 0;
            var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Console.WriteLine("Antigravity World Native Relay listening on 0.0.0.0:" + port + " (max 8 chibis/room)");

            while (true)
            {
                if (!listener.Pending()) { Thread.Sleep(15); continue; }
                TcpClient c = listener.AcceptTcpClient();
                HandleRelayHttpClient(c, rooms, roomsLock, ref msgSeq);
            }
        }
    }
}
