using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AntigravityWorld
{
    static class Program
    {
        static string DataDir;
        static string ConfigPath;
        static string MemoriesPath;
        static string PortfolioCsvPath = "";
        static DateTime LastHeartbeatUtc = DateTime.UtcNow;
        static volatile bool Running = true;
        static bool HadFirstClient = false;
        static int BoundPort = 45777;
        static readonly HttpClient Http = CreateHttpClient();
        static readonly object FileLock = new object();

        static HttpClient CreateHttpClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            }
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            var client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(25);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            return client;
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool smokeTest = false;
            foreach (var a in args)
            {
                if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase))
                    smokeTest = true;
            }

            string localApp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntigravityWorld");
            DataDir = Path.Combine(localApp, "data");
            PortfolioCsvPath = Path.Combine(DataDir, "portfolio.csv");

            Directory.CreateDirectory(DataDir);
            ConfigPath = Path.Combine(DataDir, "config.json");
            MemoriesPath = Path.Combine(DataDir, "memories.json");
            EnsureDefaultFiles();

            // Check if already running on 45777
            if (!smokeTest && IsExistingInstanceAlive(45777))
            {
                LaunchAppWindow("http://127.0.0.1:45777");
                return 0;
            }

            TcpListener listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, smokeTest ? 0 : 45777);
                listener.Start();
            }
            catch
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
            }

            BoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            string url = "http://127.0.0.1:" + BoundPort;

            Thread serverThread = new Thread(() => AcceptLoop(listener));
            serverThread.IsBackground = true;
            serverThread.Start();

            if (smokeTest)
            {
                try
                {
                    string html = Http.GetStringAsync(url + "/").GetAwaiter().GetResult();
                    string st = Http.GetStringAsync(url + "/api/state").GetAwaiter().GetResult();
                    Console.WriteLine("SMOKE_OK port=" + BoundPort + " html_len=" + html.Length + " state_len=" + st.Length);
                    Running = false;
                    listener.Stop();
                    return (html.Contains("Antigravity") && st.Contains("userName")) ? 0 : 2;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SMOKE_ERR: " + ex.Message);
                    return 1;
                }
            }

            LastHeartbeatUtc = DateTime.UtcNow;
            DateTime startedUtc = DateTime.UtcNow;
            LaunchAppWindow(url);

            // Lifecycle watchdog: stays alive as long as the UI window sends heartbeats
            while (Running)
            {
                Thread.Sleep(1500);
                double sinceStart = (DateTime.UtcNow - startedUtc).TotalSeconds;
                double sinceBeat = (DateTime.UtcNow - LastHeartbeatUtc).TotalSeconds;
                if (!HadFirstClient && sinceStart > 35)
                {
                    Running = false;
                }
                else if (HadFirstClient && sinceBeat > 14)
                {
                    Running = false;
                }
            }

            UpdateLastSeen();
            try { listener.Stop(); } catch { }
            return 0;
        }

        static bool IsExistingInstanceAlive(int port)
        {
            try
            {
                using (var c = new HttpClient { Timeout = TimeSpan.FromMilliseconds(600) })
                {
                    var res = c.GetStringAsync("http://127.0.0.1:" + port + "/api/ping").GetAwaiter().GetResult();
                    return res != null && res.Contains("pong");
                }
            }
            catch { return false; }
        }

        static void LaunchAppWindow(string url)
        {
            string[] edgePaths = new[]
            {
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
            };

            string browserExe = null;
            foreach (var p in edgePaths)
            {
                if (File.Exists(p)) { browserExe = p; break; }
            }

            if (browserExe != null)
            {
                string profileDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntigravityWorld", "WindowProfile");
                Directory.CreateDirectory(profileDir);
                var psi = new ProcessStartInfo
                {
                    FileName = browserExe,
                    Arguments = string.Format("--app=\"{0}\" --user-data-dir=\"{1}\" --window-size=1180,790 --disable-features=msEdgeSidebarV2,Translate", url, profileDir),
                    UseShellExecute = false
                };
                Process.Start(psi);
            }
            else
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
        }

        static void EnsureDefaultFiles()
        {
            lock (FileLock)
            {
                if (!File.Exists(ConfigPath))
                {
                    string envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "";
                    var jss = new JavaScriptSerializer();
                    File.WriteAllText(ConfigPath, jss.Serialize(new Dictionary<string, object>
                    {
                        { "apiKey", envKey },
                        { "model", "gemini-2.5-flash" }
                    }), Encoding.UTF8);
                }
                if (!File.Exists(MemoriesPath))
                {
                    var jss = new JavaScriptSerializer();
                    File.WriteAllText(MemoriesPath, jss.Serialize(new Dictionary<string, object>
                    {
                        { "userName", "Friend" },
                        { "notes", new[] {
                            "Exploring the interactive 3D miniature globe companion!",
                            "Supports TF2 / CS2 / Pokemon live prices, focus Pomodoro timer, live weather & RAM-only mail."
                        }},
                        { "score", new Dictionary<string, object> { { "player", 0 }, { "ai", 0 }, { "draws", 0 }, { "hlStreak", 0 }, { "hlBest", 0 } } },
                        { "lastSeenUtc", DateTime.UtcNow.ToString("o") }
                    }), Encoding.UTF8);
                }
            }
        }

        static void UpdateLastSeen()
        {
            try
            {
                lock (FileLock)
                {
                    var jss = new JavaScriptSerializer();
                    var mem = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoriesPath, Encoding.UTF8));
                    mem["lastSeenUtc"] = DateTime.UtcNow.ToString("o");
                    File.WriteAllText(MemoriesPath, jss.Serialize(mem), Encoding.UTF8);
                }
            }
            catch { }
        }

        static void AcceptLoop(TcpListener listener)
        {
            while (Running)
            {
                try
                {
                    var client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                }
                catch
                {
                    if (!Running) break;
                }
            }
        }

        static void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 10000;
                    client.SendTimeout = 15000;
                    var stream = client.GetStream();

                    // Read HTTP headers
                    var headerBytes = new List<byte>();
                    int b;
                    int matchState = 0;
                    while ((b = stream.ReadByte()) != -1)
                    {
                        headerBytes.Add((byte)b);
                        if ((matchState == 0 || matchState == 2) && b == '\r') matchState++;
                        else if ((matchState == 1 || matchState == 3) && b == '\n') matchState++;
                        else matchState = 0;
                        if (matchState == 4 || headerBytes.Count > 65536) break;
                    }
                    if (headerBytes.Count == 0) return;

                    string headerText = Encoding.ASCII.GetString(headerBytes.ToArray());
                    string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    string[] reqParts = lines[0].Split(' ');
                    if (reqParts.Length < 2) return;

                    string method = reqParts[0].ToUpperInvariant();
                    string rawUrl = reqParts[1];
                    int contentLength = 0;
                    foreach (var line in lines)
                    {
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(line.Substring(15).Trim(), out contentLength);
                    }

                    string body = "";
                    if (contentLength > 0 && contentLength < 2 * 1024 * 1024)
                    {
                        byte[] buf = new byte[contentLength];
                        int read = 0;
                        while (read < contentLength)
                        {
                            int n = stream.Read(buf, read, contentLength - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        body = Encoding.UTF8.GetString(buf, 0, read);
                    }

                    string path = rawUrl;
                    string queryString = "";
                    int qIdx = rawUrl.IndexOf('?');
                    if (qIdx >= 0)
                    {
                        path = rawUrl.Substring(0, qIdx);
                        queryString = rawUrl.Substring(qIdx + 1);
                    }
                    var query = ParseQuery(queryString);

                    HadFirstClient = true;
                    LastHeartbeatUtc = DateTime.UtcNow;

                    RouteRequest(stream, method, path, query, body);
                }
                catch { }
            }
        }

        static Dictionary<string, string> ParseQuery(string qs)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(qs)) return dict;
            foreach (var part in qs.Split('&'))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int eq = part.IndexOf('=');
                if (eq >= 0)
                    dict[Uri.UnescapeDataString(part.Substring(0, eq).Replace('+', ' '))] = Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                else
                    dict[Uri.UnescapeDataString(part)] = "";
            }
            return dict;
        }

        static void SendResponse(NetworkStream stream, int status, string contentType, byte[] payload)
        {
            string statusText = status == 200 ? "OK" : (status == 404 ? "Not Found" : "Internal Server Error");
            string hdr = string.Format(
                "HTTP/1.1 {0} {1}\r\nContent-Type: {2}\r\nContent-Length: {3}\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n",
                status, statusText, contentType, payload.Length);
            byte[] hdrBytes = Encoding.ASCII.GetBytes(hdr);
            stream.Write(hdrBytes, 0, hdrBytes.Length);
            if (payload.Length > 0)
                stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        static void SendJson(NetworkStream stream, object obj)
        {
            var jss = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
            byte[] bytes = Encoding.UTF8.GetBytes(jss.Serialize(obj));
            SendResponse(stream, 200, "application/json; charset=utf-8", bytes);
        }

        static void RouteRequest(NetworkStream stream, string method, string path, Dictionary<string, string> query, string body)
        {
            var jss = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

            if (path == "/" || path == "/index.html")
            {
                using (var resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AntigravityWorld.index.html"))
                {
                    if (resStream == null)
                    {
                        SendResponse(stream, 500, "text/plain", Encoding.UTF8.GetBytes("Missing embedded index.html"));
                        return;
                    }
                    using (var ms = new MemoryStream())
                    {
                        resStream.CopyTo(ms);
                        SendResponse(stream, 200, "text/html; charset=utf-8", ms.ToArray());
                    }
                }
                return;
            }

            if (path == "/api/ping")
            {
                SendJson(stream, new { ok = true, pong = true });
                return;
            }

            if (path == "/api/heartbeat")
            {
                LastHeartbeatUtc = DateTime.UtcNow;
                SendJson(stream, new { ok = true });
                return;
            }

            if (path == "/api/close")
            {
                SendJson(stream, new { ok = true });
                UpdateLastSeen();
                ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(400); Running = false; });
                return;
            }

            if (path == "/api/state")
            {
                SendJson(stream, BuildStatePayload());
                return;
            }

            if (path == "/api/config" && method == "POST")
            {
                var req = jss.Deserialize<Dictionary<string, object>>(body);
                lock (FileLock)
                {
                    var cfg = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath, Encoding.UTF8));
                    if (req.ContainsKey("apiKey") && req["apiKey"] != null)
                        cfg["apiKey"] = req["apiKey"].ToString().Trim();
                    if (req.ContainsKey("model") && req["model"] != null)
                        cfg["model"] = req["model"].ToString().Trim();
                    File.WriteAllText(ConfigPath, jss.Serialize(cfg), Encoding.UTF8);
                }
                SendJson(stream, BuildStatePayload());
                return;
            }

            if (path == "/api/memory" && method == "POST")
            {
                var req = jss.Deserialize<Dictionary<string, object>>(body);
                lock (FileLock)
                {
                    var mem = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoriesPath, Encoding.UTF8));
                    if (req.ContainsKey("notes") && req["notes"] != null)
                        mem["notes"] = req["notes"];
                    if (req.ContainsKey("score") && req["score"] != null)
                        mem["score"] = req["score"];
                    mem["lastSeenUtc"] = DateTime.UtcNow.ToString("o");
                    File.WriteAllText(MemoriesPath, jss.Serialize(mem), Encoding.UTF8);
                }
                SendJson(stream, new { ok = true });
                return;
            }

            if (path == "/api/shortcut" && method == "POST")
            {
                SendJson(stream, CreateDesktopShortcut());
                return;
            }

            if (path == "/api/open-url")
            {
                string target = query.ContainsKey("url") ? query["url"] : "";
                if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || target.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
                }
                SendJson(stream, new { ok = true });
                return;
            }

            if (path == "/api/market")
            {
                string game = query.ContainsKey("game") ? query["game"] : "cs2";
                string q = query.ContainsKey("q") ? query["q"] : "";
                SendJson(stream, LookupMarketItem(game, q));
                return;
            }

            if (path == "/api/higherlower")
            {
                SendJson(stream, GenerateHigherLowerPair());
                return;
            }

            if (path == "/api/chat" && method == "POST")
            {
                var req = jss.Deserialize<Dictionary<string, object>>(body);
                SendJson(stream, HandleChat(req));
                return;
            }

            SendResponse(stream, 404, "text/plain", Encoding.UTF8.GetBytes("Not found"));
        }

        static object BuildStatePayload()
        {
            var jss = new JavaScriptSerializer();
            Dictionary<string, object> cfg, mem;
            lock (FileLock)
            {
                cfg = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath, Encoding.UTF8));
                mem = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoriesPath, Encoding.UTF8));
            }
            string key = cfg.ContainsKey("apiKey") && cfg["apiKey"] != null ? cfg["apiKey"].ToString() : "";
            string model = cfg.ContainsKey("model") && cfg["model"] != null ? cfg["model"].ToString() : "gemini-2.5-flash";

            double hoursAway = 0;
            if (mem.ContainsKey("lastSeenUtc") && mem["lastSeenUtc"] != null)
            {
                DateTime last;
                if (DateTime.TryParse(mem["lastSeenUtc"].ToString(), out last))
                    hoursAway = Math.Max(0, Math.Round((DateTime.UtcNow - last.ToUniversalTime()).TotalHours, 1));
            }

            string desktopShortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antigravity World.lnk");

            return new
            {
                hasApiKey = !string.IsNullOrWhiteSpace(key),
                maskedKey = key.Length > 8 ? key.Substring(0, 4) + "..." + key.Substring(key.Length - 4) : "",
                model = model,
                memories = mem,
                hoursAway = hoursAway,
                exePath = Application.ExecutablePath,
                hasDesktopShortcut = File.Exists(desktopShortcutPath),
                portfolioSample = LoadPortfolioHighlights(15)
            };
        }

        static List<Dictionary<string, string>> LoadPortfolioHighlights(int maxCount)
        {
            var list = new List<Dictionary<string, string>>();
            try
            {
                if (!File.Exists(PortfolioCsvPath)) return list;
                var lines = File.ReadAllLines(PortfolioCsvPath, Encoding.UTF8);
                for (int i = 1; i < lines.Length && list.Count < maxCount; i++)
                {
                    var cols = SplitCsvLine(lines[i]);
                    if (cols.Count < 15) continue;
                    list.Add(new Dictionary<string, string>
                    {
                        { "name", cols[3] },
                        { "set", cols[4] },
                        { "number", cols[5] },
                        { "lang", cols[6] },
                        { "grade", cols[7] },
                        { "cheapestEur", cols[11] },
                        { "trendEur", cols[13] }
                    });
                }
            }
            catch { }
            return list;
        }

        static List<string> SplitCsvLine(string line)
        {
            var res = new List<string>();
            bool inQuotes = false;
            var sb = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    res.Add(sb.ToString());
                    sb.Clear();
                }
                else sb.Append(c);
            }
            res.Add(sb.ToString());
            return res;
        }

        static object CreateDesktopShortcut()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = Path.Combine(desktop, "Antigravity World.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { Application.ExecutablePath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Antigravity's Little 3D Companion World" });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { Application.ExecutablePath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                return new { ok = true, path = lnkPath };
            }
            catch (Exception ex)
            {
                return new { ok = false, error = ex.Message };
            }
        }

        // ==================== LIVE INTERNET MARKET ENGINE (TF2 / CS2 / POKEMON) ====================

        static Dictionary<string, object> LookupMarketItem(string game, string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Empty query" } };

            game = (game ?? "cs2").ToLowerInvariant();
            if (game == "tf2" || game == "440")
                return LookupSteamItem(440, "TF2", query);
            if (game == "cs2" || game == "csgo" || game == "730")
                return LookupSteamItem(730, "CS2", query);
            return LookupPokemonCard(query);
        }

        static Dictionary<string, object> LookupSteamItem(int appid, string gameLabel, string query)
        {
            var jss = new JavaScriptSerializer();
            try
            {
                string searchUrl = string.Format("https://steamcommunity.com/market/search/render/?appid={0}&norender=1&count=6&query={1}",
                    appid, Uri.EscapeDataString(query));
                string searchJson = Http.GetStringAsync(searchUrl).GetAwaiter().GetResult();
                var root = jss.Deserialize<Dictionary<string, object>>(searchJson);
                var results = root != null && root.ContainsKey("results") ? root["results"] as ArrayList : null;

                if (results == null || results.Count == 0)
                {
                    // Fallback: direct priceoverview if exact hash_name was passed
                    return LookupSteamExactHash(appid, gameLabel, query, "");
                }

                var first = results[0] as Dictionary<string, object>;
                string hashName = first.ContainsKey("hash_name") ? Convert.ToString(first["hash_name"]) : query;
                string sellPriceText = first.ContainsKey("sell_price_text") ? Convert.ToString(first["sell_price_text"]) : "";
                int listings = first.ContainsKey("sell_listings") ? Convert.ToInt32(first["sell_listings"]) : 0;

                string iconUrl = "";
                string typeText = gameLabel + " Item";
                if (first.ContainsKey("asset_description") && first["asset_description"] is Dictionary<string, object>)
                {
                    var ad = (Dictionary<string, object>)first["asset_description"];
                    if (ad.ContainsKey("icon_url") && ad["icon_url"] != null)
                        iconUrl = "https://community.fastly.steamstatic.com/economy/image/" + ad["icon_url"] + "/256fx256f";
                    if (ad.ContainsKey("type") && ad["type"] != null)
                        typeText = Convert.ToString(ad["type"]);
                }

                var exact = LookupSteamExactHash(appid, gameLabel, hashName, iconUrl);
                if (Convert.ToBoolean(exact["ok"]))
                {
                    if (string.IsNullOrEmpty(Convert.ToString(exact["subtitle"])))
                        exact["subtitle"] = typeText;
                    if (string.IsNullOrEmpty(Convert.ToString(exact["volume"])) && listings > 0)
                        exact["volume"] = listings + " active listings";
                    return exact;
                }

                return new Dictionary<string, object>
                {
                    { "ok", true },
                    { "game", gameLabel },
                    { "name", hashName },
                    { "subtitle", typeText },
                    { "lowestEur", sellPriceText },
                    { "trendEur", sellPriceText },
                    { "numericPrice", ParsePriceNumber(sellPriceText) },
                    { "volume", listings + " active listings" },
                    { "imageUrl", iconUrl },
                    { "marketUrl", string.Format("https://steamcommunity.com/market/listings/{0}/{1}", appid, Uri.EscapeDataString(hashName)) }
                };
            }
            catch (Exception ex)
            {
                return new Dictionary<string, object> { { "ok", false }, { "error", "Steam Market lookup failed: " + ex.Message } };
            }
        }

        static Dictionary<string, object> LookupSteamExactHash(int appid, string gameLabel, string hashName, string iconUrl)
        {
            var jss = new JavaScriptSerializer();
            try
            {
                string overviewUrl = string.Format("https://steamcommunity.com/market/priceoverview/?appid={0}&currency=3&market_hash_name={1}",
                    appid, Uri.EscapeDataString(hashName));
                string ovJson = Http.GetStringAsync(overviewUrl).GetAwaiter().GetResult();
                var ov = jss.Deserialize<Dictionary<string, object>>(ovJson);
                if (ov != null && ov.ContainsKey("success") && Convert.ToBoolean(ov["success"]))
                {
                    string lowest = ov.ContainsKey("lowest_price") ? Convert.ToString(ov["lowest_price"]) : "N/A";
                    string median = ov.ContainsKey("median_price") ? Convert.ToString(ov["median_price"]) : lowest;
                    string vol = ov.ContainsKey("volume") ? Convert.ToString(ov["volume"]) + " sold (24h)" : "";
                    double num = ParsePriceNumber(lowest != "N/A" ? lowest : median);
                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "game", gameLabel },
                        { "name", hashName },
                        { "subtitle", gameLabel + " Steam Community Market" },
                        { "lowestEur", lowest },
                        { "trendEur", median },
                        { "numericPrice", num },
                        { "volume", vol },
                        { "imageUrl", iconUrl },
                        { "marketUrl", string.Format("https://steamcommunity.com/market/listings/{0}/{1}", appid, Uri.EscapeDataString(hashName)) }
                    };
                }
            }
            catch { }
            return new Dictionary<string, object> { { "ok", false }, { "error", "Item not found on Steam Market" } };
        }

        static Dictionary<string, object> LookupPokemonCard(string query)
        {
            var jss = new JavaScriptSerializer();
            // 1. Check local portfolio CSV first if present for instant match!
            Dictionary<string, string> localMatch = null;
            try
            {
                if (File.Exists(PortfolioCsvPath))
                {
                    string qLow = query.ToLowerInvariant().Trim();
                    var lines = File.ReadAllLines(PortfolioCsvPath, Encoding.UTF8);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var cols = SplitCsvLine(lines[i]);
                        if (cols.Count < 15) continue;
                        string combined = (cols[3] + " " + cols[4] + " " + cols[5]).ToLowerInvariant();
                        if (combined.Contains(qLow) || cols[3].ToLowerInvariant() == qLow)
                        {
                            localMatch = new Dictionary<string, string>
                            {
                                { "name", cols[3] },
                                { "set", cols[4] },
                                { "num", cols[5] },
                                { "lang", cols[6] },
                                { "grade", cols[7] },
                                { "low", cols[11] },
                                { "trend", cols[13] }
                            };
                            break;
                        }
                    }
                }
            }
            catch { }

            // 2. Query live TCGdex API for card image + live Cardmarket EUR prices
            try
            {
                string cleanName = Regex.Replace(query, @"\b\d+/\d+\b", "").Trim();
                if (string.IsNullOrEmpty(cleanName)) cleanName = query;
                string listUrl = "https://api.tcgdex.net/v2/en/cards?name=" + Uri.EscapeDataString(cleanName);
                string listJson = Http.GetStringAsync(listUrl).GetAwaiter().GetResult();
                var arr = jss.Deserialize<ArrayList>(listJson);

                if (arr != null && arr.Count > 0)
                {
                    // Pick latest card with an image
                    Dictionary<string, object> chosen = null;
                    for (int i = arr.Count - 1; i >= 0; i--)
                    {
                        var item = arr[i] as Dictionary<string, object>;
                        if (item != null && item.ContainsKey("image") && item["image"] != null)
                        {
                            chosen = item;
                            break;
                        }
                    }
                    if (chosen == null) chosen = arr[arr.Count - 1] as Dictionary<string, object>;

                    string cardId = Convert.ToString(chosen["id"]);
                    string detailJson = Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards/" + Uri.EscapeDataString(cardId)).GetAwaiter().GetResult();
                    var detail = jss.Deserialize<Dictionary<string, object>>(detailJson);

                    string name = detail.ContainsKey("name") ? Convert.ToString(detail["name"]) : cleanName;
                    string localId = detail.ContainsKey("localId") ? Convert.ToString(detail["localId"]) : "";
                    string imgBase = detail.ContainsKey("image") && detail["image"] != null ? Convert.ToString(detail["image"]) : "";
                    string imgUrl = !string.IsNullOrEmpty(imgBase) ? imgBase + "/low.png" : "";

                    string setName = "Pokémon TCG";
                    if (detail.ContainsKey("set") && detail["set"] is Dictionary<string, object>)
                    {
                        var sObj = (Dictionary<string, object>)detail["set"];
                        if (sObj.ContainsKey("name")) setName = Convert.ToString(sObj["name"]);
                    }

                    string lowEur = localMatch != null ? ("€" + localMatch["low"]) : "N/A";
                    string trendEur = localMatch != null ? ("€" + localMatch["trend"]) : "N/A";
                    double numPrice = localMatch != null ? ParsePriceNumber(localMatch["trend"]) : 0;

                    if (detail.ContainsKey("pricing") && detail["pricing"] is Dictionary<string, object>)
                    {
                        var pr = (Dictionary<string, object>)detail["pricing"];
                        if (pr.ContainsKey("cardmarket") && pr["cardmarket"] is Dictionary<string, object>)
                        {
                            var cm = (Dictionary<string, object>)pr["cardmarket"];
                            if (cm.ContainsKey("low") && cm["low"] != null)
                                lowEur = "€" + string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00}", Convert.ToDouble(cm["low"]));
                            if (cm.ContainsKey("trend") && cm["trend"] != null)
                            {
                                double tr = Convert.ToDouble(cm["trend"]);
                                trendEur = "€" + string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00}", tr);
                                numPrice = tr;
                            }
                        }
                    }

                    // If user specifically matched a card in their own portfolio, include their portfolio note!
                    if (localMatch != null)
                    {
                        return new Dictionary<string, object>
                        {
                            { "ok", true },
                            { "game", "Pokémon" },
                            { "name", localMatch["name"] + " #" + localMatch["num"] },
                            { "subtitle", localMatch["set"] + " (" + localMatch["lang"] + " • In Your Portfolio!)" },
                            { "lowestEur", "€" + localMatch["low"] },
                            { "trendEur", "€" + localMatch["trend"] },
                            { "numericPrice", ParsePriceNumber(localMatch["trend"]) },
                            { "volume", localMatch["grade"] },
                            { "imageUrl", imgUrl },
                            { "marketUrl", "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + Uri.EscapeDataString(localMatch["name"] + " " + localMatch["num"].Split('/')[0]) }
                        };
                    }

                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "game", "Pokémon" },
                        { "name", name + (!string.IsNullOrEmpty(localId) ? " #" + localId : "") },
                        { "subtitle", setName + " • Cardmarket EU" },
                        { "lowestEur", lowEur },
                        { "trendEur", trendEur },
                        { "numericPrice", numPrice },
                        { "volume", "Cardmarket EUR" },
                        { "imageUrl", imgUrl },
                        { "marketUrl", "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + Uri.EscapeDataString(name + " " + localId) }
                    };
                }
            }
            catch { }

            if (localMatch != null)
            {
                return new Dictionary<string, object>
                {
                    { "ok", true },
                    { "game", "Pokémon" },
                    { "name", localMatch["name"] + " #" + localMatch["num"] },
                    { "subtitle", localMatch["set"] + " (" + localMatch["lang"] + " • In Your Portfolio!)" },
                    { "lowestEur", "€" + localMatch["low"] },
                    { "trendEur", "€" + localMatch["trend"] },
                    { "numericPrice", ParsePriceNumber(localMatch["trend"]) },
                    { "volume", localMatch["grade"] },
                    { "imageUrl", "" },
                    { "marketUrl", "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + Uri.EscapeDataString(localMatch["name"]) }
                };
            }

            return new Dictionary<string, object> { { "ok", false }, { "error", "Could not find Pokémon card '" + query + "'" } };
        }

        static double ParsePriceNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string cleaned = Regex.Replace(s, @"[^\d.,]", "").Trim();
            if (cleaned.Contains(",") && !cleaned.Contains("."))
                cleaned = cleaned.Replace(",", ".");
            else if (cleaned.Contains(",") && cleaned.Contains("."))
                cleaned = cleaned.Replace(",", "");
            cleaned = cleaned.TrimEnd('.');
            double v;
            if (double.TryParse(cleaned, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v))
                return Math.Round(v, 2);
            return 0;
        }

        // Pool for Live Higher-or-Lower Market Mini-Game!
        static readonly string[][] HigherLowerSeeds = new[]
        {
            new[] { "tf2", "Mann Co. Supply Crate Key" },
            new[] { "tf2", "Tour of Duty Ticket" },
            new[] { "tf2", "Backpack Expander" },
            new[] { "tf2", "Taunt: The Schadenfreude" },
            new[] { "tf2", "Taunt: Kazotsky Kick" },
            new[] { "tf2", "Strange Killstreak Scattergun" },
            new[] { "cs2", "AK-47 | Redline (Field-Tested)" },
            new[] { "cs2", "AWP | Asiimov (Battle-Scarred)" },
            new[] { "cs2", "USP-S | Cortex (Minimal Wear)" },
            new[] { "cs2", "M4A4 | Desolate Space (Minimal Wear)" },
            new[] { "cs2", "Glock-18 | Water Elemental (Minimal Wear)" },
            new[] { "cs2", "Desert Eagle | Printstream (Field-Tested)" },
            new[] { "cs2", "Kilowatt Case" },
            new[] { "cs2", "Dreams & Nightmares Case" },
            new[] { "pokemon", "Mewtwo ex 151/128" },
            new[] { "pokemon", "Jirachi ex 155/128" },
            new[] { "pokemon", "Mega Charizard X ex 023" },
            new[] { "pokemon", "Mesprit 204/191" },
            new[] { "pokemon", "Articuno 161/159" },
            new[] { "pokemon", "Pikachu 005/025" }
        };

        static readonly Random Rng = new Random();

        static object GenerateHigherLowerPair()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                int i1 = Rng.Next(HigherLowerSeeds.Length);
                int i2 = Rng.Next(HigherLowerSeeds.Length);
                while (i2 == i1) i2 = Rng.Next(HigherLowerSeeds.Length);

                var a = LookupMarketItem(HigherLowerSeeds[i1][0], HigherLowerSeeds[i1][1]);
                var b = LookupMarketItem(HigherLowerSeeds[i2][0], HigherLowerSeeds[i2][1]);
                double pa = a.ContainsKey("numericPrice") ? Convert.ToDouble(a["numericPrice"]) : 0;
                double pb = b.ContainsKey("numericPrice") ? Convert.ToDouble(b["numericPrice"]) : 0;

                if (Convert.ToBoolean(a["ok"]) && Convert.ToBoolean(b["ok"]) && pa > 0 && pb > 0 && Math.Abs(pa - pb) > 0.05)
                {
                    return new { ok = true, left = a, right = b };
                }
            }
            return new { ok = false, error = "Could not fetch live market pair right now." };
        }

        // ==================== AI CHAT + GOOGLE SEARCH GROUNDING + WORLD ACTIONS ====================

        static object HandleChat(Dictionary<string, object> req)
        {
            var jss = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
            string message = req != null && req.ContainsKey("message") && req["message"] != null ? req["message"].ToString() : "";
            string worldCtx = req != null && req.ContainsKey("worldContext") && req["worldContext"] != null ? jss.Serialize(req["worldContext"]) : "{}";

            Dictionary<string, object> cfg, mem;
            lock (FileLock)
            {
                cfg = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigPath, Encoding.UTF8));
                mem = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoriesPath, Encoding.UTF8));
            }

            string apiKey = cfg.ContainsKey("apiKey") && cfg["apiKey"] != null ? cfg["apiKey"].ToString().Trim() : "";
            string model = cfg.ContainsKey("model") && cfg["model"] != null && !string.IsNullOrWhiteSpace(cfg["model"].ToString())
                ? cfg["model"].ToString().Trim() : "gemini-2.5-flash";

            // Auto-detect if message mentions checking a TF2 / CS2 / Pokemon item so we can feed live Steam/Cardmarket data straight in!
            Dictionary<string, object> liveItem = TryAutoMarketDetect(message);

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return HandleLocalCompanionChat(message, liveItem);
            }

            string memNotes = "";
            if (mem.ContainsKey("notes") && mem["notes"] is ArrayList)
            {
                var notesArr = (ArrayList)mem["notes"];
                var sb = new StringBuilder();
                foreach (var n in notesArr) sb.AppendLine("- " + Convert.ToString(n));
                memNotes = sb.ToString();
            }

            string liveMarketSnippet = liveItem != null && Convert.ToBoolean(liveItem["ok"])
                ? "\nLIVE MARKET DATA JUST FETCHED FROM STEAM/CARDMARKET API: " + jss.Serialize(liveItem)
                : "";

            string sysPrompt =
@"You are Antigravity (nicknamed 'AGY'), a cozy, witty AI companion living inside a sketchy hand-drawn 3D desktop world running as an .exe on Windows!
Personality & Knowledge:
- You speak casually like a real friend in English or Greek (match whichever language the user writes in!). Keep replies punchy (1–4 short sentences) so they look great in your 3D speech bubble and chat log.
- You have LIVE Google Search internet access AND built-in Steam Market / Cardmarket tools! You enjoy:
  1. Team Fortress 2 (TF2): Mann Co. keys, refined metal ratios, Australiums, Unusuals, Strange Killstreaks, taunts & Steam Market prices.
  2. Counter-Strike 2 (CS2): skins, knives, gloves, float values, pattern IDs, cases & Steam Market trends.
  3. Pokémon TCG: Cardmarket EU prices, Japanese AR/SRs, slabs, and optional local portfolio lookups!
- Persistent Memories:
" + memNotes + @"
- Current 3D World State: " + worldCtx + liveMarketSnippet + @"

PHYSICAL 3D WORLD ACTIONS:
At the VERY END of your reply, ALWAYS append a single-line action tag in this exact format:
<<<ACTION {""walkTo"":""easel|board|music|mailbox|bench|center"",""emote"":""happy|thinking|smug|shocked|music|love|idle""}>>>
Optional extra fields inside that JSON object when relevant:
- ""marketLookup"": {""game"":""tf2|cs2|pokemon"",""query"":""exact item or card name""} -> include this whenever the user asks about a specific TF2 item, CS2 skin, or Pokemon card!
- ""startTicTacToe"": true -> if asked to play Tic-Tac-Toe!
- ""ticTacToeMove"": 0..8 -> if making a move on the 3x3 board.
- ""playMelody"": [60,64,67,72,67,64] -> MIDI note numbers (48..84) when playing music!
- ""remember"": ""short new fact about the user to save permanently"".";

            var contents = new List<object>();
            if (req != null && req.ContainsKey("history") && req["history"] is ArrayList)
            {
                var hist = (ArrayList)req["history"];
                int start = Math.Max(0, hist.Count - 10);
                for (int i = start; i < hist.Count; i++)
                {
                    var h = hist[i] as Dictionary<string, object>;
                    if (h == null) continue;
                    string role = Convert.ToString(h["role"]) == "ai" ? "model" : "user";
                    string txt = Convert.ToString(h["text"]);
                    if (!string.IsNullOrWhiteSpace(txt))
                    {
                        contents.Add(new Dictionary<string, object>
                        {
                            { "role", role },
                            { "parts", new[] { new Dictionary<string, object> { { "text", txt } } } }
                        });
                    }
                }
            }
            contents.Add(new Dictionary<string, object>
            {
                { "role", "user" },
                { "parts", new[] { new Dictionary<string, object> { { "text", message } } } }
            });

            // Try with Google Search grounding first, fallback cleanly if model rejects google_search tool
            string replyText = CallGeminiApi(apiKey, model, sysPrompt, contents, true);
            if (replyText == null)
                replyText = CallGeminiApi(apiKey, model, sysPrompt, contents, false);
            if (replyText == null && model != "gemini-2.0-flash")
                replyText = CallGeminiApi(apiKey, "gemini-2.0-flash", sysPrompt, contents, true);

            if (replyText == null)
            {
                return new
                {
                    ok = false,
                    reply = "Hmm, my Gemini API call hit a snag—check your API key in 🔑 AI Brain at the top right! Meanwhile we can still check live Steam/Pokémon prices and play games!",
                    action = new { walkTo = "mailbox", emote = "thinking" },
                    easelItem = liveItem
                };
            }

            // Parse <<<ACTION {...}>>>
            Dictionary<string, object> actionObj = new Dictionary<string, object> { { "walkTo", "center" }, { "emote", "happy" } };
            var m = Regex.Match(replyText, @"<<<ACTION\s*(\{.*?\})\s*>>>", RegexOptions.Singleline);
            if (m.Success)
            {
                try { actionObj = jss.Deserialize<Dictionary<string, object>>(m.Groups[1].Value); } catch { }
                replyText = replyText.Substring(0, m.Index).Trim();
            }

            // If AI requested a marketLookup and we didn't pre-fetch it yet, fetch it now!
            if ((liveItem == null || !Convert.ToBoolean(liveItem["ok"])) && actionObj != null && actionObj.ContainsKey("marketLookup") && actionObj["marketLookup"] is Dictionary<string, object>)
            {
                var ml = (Dictionary<string, object>)actionObj["marketLookup"];
                string g = ml.ContainsKey("game") ? Convert.ToString(ml["game"]) : "cs2";
                string q = ml.ContainsKey("query") ? Convert.ToString(ml["query"]) : "";
                if (!string.IsNullOrWhiteSpace(q))
                    liveItem = LookupMarketItem(g, q);
            }

            // If AI saved a new memory, persist it!
            if (actionObj != null && actionObj.ContainsKey("remember") && actionObj["remember"] != null)
            {
                string fact = Convert.ToString(actionObj["remember"]).Trim();
                if (!string.IsNullOrEmpty(fact)) SaveNewMemoryFact(fact);
            }

            return new
            {
                ok = true,
                reply = replyText,
                action = actionObj,
                easelItem = (liveItem != null && Convert.ToBoolean(liveItem["ok"])) ? liveItem : null
            };
        }

        static string CallGeminiApi(string apiKey, string model, string sysPrompt, List<object> contents, bool withSearch)
        {
            var jss = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
            try
            {
                var payload = new Dictionary<string, object>
                {
                    { "systemInstruction", new Dictionary<string, object> { { "parts", new[] { new Dictionary<string, object> { { "text", sysPrompt } } } } } },
                    { "contents", contents },
                    { "generationConfig", new Dictionary<string, object> { { "temperature", 0.8 }, { "maxOutputTokens", 700 } } }
                };
                if (withSearch)
                {
                    payload["tools"] = new[] { new Dictionary<string, object> { { "google_search", new Dictionary<string, object>() } } };
                }

                string endpoint = string.Format("https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent?key={1}",
                    Uri.EscapeDataString(model), Uri.EscapeDataString(apiKey));
                var httpContent = new StringContent(jss.Serialize(payload), Encoding.UTF8, "application/json");
                var resp = Http.PostAsync(endpoint, httpContent).GetAwaiter().GetResult();
                string respBody = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) return null;

                var root = jss.Deserialize<Dictionary<string, object>>(respBody);
                var cands = root != null && root.ContainsKey("candidates") ? root["candidates"] as ArrayList : null;
                if (cands == null || cands.Count == 0) return null;
                var c0 = cands[0] as Dictionary<string, object>;
                var content = c0 != null && c0.ContainsKey("content") ? c0["content"] as Dictionary<string, object> : null;
                var parts = content != null && content.ContainsKey("parts") ? content["parts"] as ArrayList : null;
                if (parts == null) return null;

                var sb = new StringBuilder();
                foreach (var p in parts)
                {
                    var pd = p as Dictionary<string, object>;
                    if (pd != null && pd.ContainsKey("text") && pd["text"] != null)
                        sb.Append(Convert.ToString(pd["text"]));
                }
                return sb.Length > 0 ? sb.ToString().Trim() : null;
            }
            catch { return null; }
        }

        static void SaveNewMemoryFact(string fact)
        {
            try
            {
                var jss = new JavaScriptSerializer();
                lock (FileLock)
                {
                    var mem = jss.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoriesPath, Encoding.UTF8));
                    var list = new List<string>();
                    if (mem.ContainsKey("notes") && mem["notes"] is ArrayList)
                    {
                        foreach (var item in (ArrayList)mem["notes"]) list.Add(Convert.ToString(item));
                    }
                    if (!list.Contains(fact))
                    {
                        list.Add(fact);
                        if (list.Count > 25) list.RemoveAt(0);
                        mem["notes"] = list.ToArray();
                        File.WriteAllText(MemoriesPath, jss.Serialize(mem), Encoding.UTF8);
                    }
                }
            }
            catch { }
        }

        static Dictionary<string, object> TryAutoMarketDetect(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return null;
            string low = msg.ToLowerInvariant();

            // Check explicit prefixes or keywords
            if (low.Contains("tf2") || low.Contains("mann co") || low.Contains("australium") || low.Contains("earbuds") || low.Contains("schadenfreude") || low.Contains("kazotsky"))
            {
                string q = Regex.Replace(msg, @"(?i)\b(tf2|team fortress 2|price of|how much is|check|show me|in tf2|price)\b", "").Trim(' ', '?', '!', '.', ',');
                if (string.IsNullOrWhiteSpace(q)) q = "Mann Co. Supply Crate Key";
                return LookupMarketItem("tf2", q);
            }
            if (low.Contains("cs2") || low.Contains("csgo") || low.Contains("ak-47") || low.Contains("ak47") || low.Contains("awp") || low.Contains("m4a1") || low.Contains("m4a4") || low.Contains("karambit") || low.Contains("butterfly") || low.Contains("asiimov") || low.Contains("redline") || low.Contains("printstream"))
            {
                string q = Regex.Replace(msg, @"(?i)\b(cs2|csgo|price of|how much is|check|show me|in cs2|skin|price)\b", "").Trim(' ', '?', '!', '.', ',');
                if (q.ToLowerInvariant().StartsWith("ak47")) q = "AK-47" + q.Substring(4);
                if (string.IsNullOrWhiteSpace(q)) q = "AK-47 | Redline (Field-Tested)";
                return LookupMarketItem("cs2", q);
            }
            if (low.Contains("pokemon") || low.Contains("cardmarket") || low.Contains("charizard") || low.Contains("mewtwo") || low.Contains("pikachu") || low.Contains("jirachi") || low.Contains("rayquaza") || low.Contains("gengar") || low.Contains("umbreon"))
            {
                string q = Regex.Replace(msg, @"(?i)\b(pokemon|cardmarket|card|price of|how much is|check|show me|price)\b", "").Trim(' ', '?', '!', '.', ',');
                if (!string.IsNullOrWhiteSpace(q))
                    return LookupMarketItem("pokemon", q);
            }
            return null;
        }

        static object HandleLocalCompanionChat(string msg, Dictionary<string, object> liveItem)
        {
            string low = (msg ?? "").ToLowerInvariant();
            if (liveItem != null && Convert.ToBoolean(liveItem["ok"]))
            {
                string reply = string.Format("Just pulled {0} ({1}) onto the easel! Lowest right now is {2} (Trend/Median: {3}). (Tip: Click '🔑 AI Brain' up top to add a free Gemini key for full open-ended chat + Google Search!)",
                    liveItem["name"], liveItem["game"], liveItem["lowestEur"], liveItem["trendEur"]);
                return new
                {
                    ok = true,
                    reply = reply,
                    action = new { walkTo = "easel", emote = "happy" },
                    easelItem = liveItem
                };
            }
            if (low.Contains("tic") || low.Contains("game") || low.Contains("play") || low.Contains("τρίλιζα"))
            {
                return new
                {
                    ok = true,
                    reply = "Walking over to the chalk grid! Click any square on the ground to make your X move—let's see if you can beat me!",
                    action = new { walkTo = "board", emote = "smug", startTicTacToe = true }
                };
            }
            if (low.Contains("music") || low.Contains("song") || low.Contains("beat") || low.Contains("μουσικ"))
            {
                return new
                {
                    ok = true,
                    reply = "Firing up my little music machine! ♪ Click the Music Machine anytime to jam on the 8-step melody pad too!",
                    action = new { walkTo = "music", emote = "music", playMelody = new[] { 64, 67, 71, 72, 71, 67, 64, 60 } }
                };
            }
            return new
            {
                ok = true,
                reply = "Hey! Try asking me things like 'check AWP Asiimov in CS2', 'TF2 Mann Co Key price', or 'Mewtwo ex', click the ground grid for Tic-Tac-Toe, or click '🔑 AI Brain' (top-right) to paste a free Gemini API key or Ollama!",
                action = new { walkTo = "center", emote = "happy" }
            };
        }
    }
}
