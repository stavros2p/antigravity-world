using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Antigravity World")]
[assembly: AssemblyDescription("Open-source 3D miniature globe desktop companion")]
[assembly: AssemblyProduct("Antigravity World")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AntigravityWorld
{
    internal static partial class App
    {
        internal const string AppVersion = "1.0.46";
        internal static readonly object FileLock = new object();
        internal static readonly object StateLock = new object();
        internal static readonly object CacheLock = new object();
        internal static int ActiveRoutes = 0;
        internal static int ActiveStreams = 0;
        internal static string RootDir;
        internal static string DataDir;
        internal static string ConfigPath;
        internal static string MemoriesPath;
        internal static string ThreeCachePath;
        internal static string HtmlPath;
        internal static string IconPath;
        internal static string SteamIconsPath;
        internal static string PortfolioCsvPath;

        internal static readonly HttpClient Http;
        internal static int BoundPort;
        internal static string AppUrl;
        internal static volatile bool Running = true;
        internal static volatile bool HadClient = false;
        internal static DateTime StartedUtc = DateTime.UtcNow;
        internal static DateTime LastBeatUtc = DateTime.UtcNow;

        static App()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            Http = new HttpClient(handler);
            Http.Timeout = TimeSpan.FromSeconds(24);
            Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AntigravityWorld/1.0 (https://github.com/stavros2p/antigravity-world)");
            Http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        }

        internal static JavaScriptSerializer NewJss()
        {
            var j = new JavaScriptSerializer();
            j.MaxJsonLength = 8388608;
            return j;
        }

        internal static string ToJson(object obj) { return NewJss().Serialize(obj); }

        internal static object NormalizeJsonValue(object v)
        {
            if (v is ArrayList)
            {
                var src = (ArrayList)v;
                var outList = new ArrayList(src.Count);
                for (int i = 0; i < src.Count; i++) outList.Add(NormalizeJsonValue(src[i]));
                return outList;
            }
            if (v is object[])
            {
                var src = (object[])v;
                var outList = new ArrayList(src.Length);
                for (int i = 0; i < src.Length; i++) outList.Add(NormalizeJsonValue(src[i]));
                return outList;
            }
            if (v is Dictionary<string, object>)
            {
                var d = (Dictionary<string, object>)v;
                var keys = new List<string>(d.Keys);
                foreach (var k in keys) d[k] = NormalizeJsonValue(d[k]);
                return d;
            }
            return v;
        }

        internal static Dictionary<string, object> FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>();
            try
            {
                var obj = NewJss().DeserializeObject(json) as Dictionary<string, object>;
                return obj != null ? (Dictionary<string, object>)NormalizeJsonValue(obj) : new Dictionary<string, object>();
            }
            catch { return new Dictionary<string, object>(); }
        }

        internal static ArrayList FromJsonList(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new ArrayList();
            try
            {
                return NormalizeJsonValue(NewJss().DeserializeObject(json)) as ArrayList ?? new ArrayList();
            }
            catch { return new ArrayList(); }
        }

        internal static string Str(IDictionary d, string key, string defVal = "")
        {
            if (d == null || !d.Contains(key) || d[key] == null) return defVal;
            return Convert.ToString(d[key]);
        }

        internal static bool Bool(IDictionary d, string key, bool defVal = false)
        {
            if (d == null || !d.Contains(key) || d[key] == null) return defVal;
            try { return Convert.ToBoolean(d[key]); } catch { return defVal; }
        }

        internal static int IntVal(IDictionary d, string key, int defVal = 0)
        {
            if (d == null || !d.Contains(key) || d[key] == null) return defVal;
            try { return Convert.ToInt32(d[key]); } catch { return defVal; }
        }

        internal static double DblVal(IDictionary d, string key, double defVal = 0.0)
        {
            if (d == null || !d.Contains(key) || d[key] == null) return defVal;
            try { return Convert.ToDouble(d[key]); } catch { return defVal; }
        }

        internal static Dictionary<string, object> LoadJsonFile(string path)
        {
            lock (FileLock)
            {
                if (!File.Exists(path)) return new Dictionary<string, object>();
                return FromJson(File.ReadAllText(path, Encoding.UTF8));
            }
        }

        internal static void SaveJsonFile(string path, object obj)
        {
            lock (FileLock)
            {
                File.WriteAllText(path, ToJson(obj), Encoding.UTF8);
            }
        }

        internal static byte[] ReadAssetBytes(string filePath, string resourceName)
        {
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                return File.ReadAllBytes(filePath);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (s == null) return null;
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        internal static List<string> NormalizeInterests(object raw, string fallbackPack)
        {
            var outList = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string> addOne = delegate(string v)
            {
                if (string.IsNullOrWhiteSpace(v) || outList.Count >= 5) return;
                string c = v.Trim();
                if (c.Length > 32) c = c.Substring(0, 32).Trim();
                if (c.Length == 0 || seen.Contains(c)) return;
                seen.Add(c);
                outList.Add(c);
            };
            if (raw is IEnumerable && !(raw is string))
            {
                foreach (var o in (IEnumerable)raw)
                {
                    if (o != null) addOne(Convert.ToString(o));
                }
            }
            else if (raw is string)
            {
                foreach (var part in ((string)raw).Split(',')) addOne(part);
            }
            if (outList.Count == 0)
            {
                string fb = string.IsNullOrWhiteSpace(fallbackPack) ? "gaming" : fallbackPack.Trim();
                if (string.Equals(fb, "cozy", StringComparison.OrdinalIgnoreCase)) { addOne("space & science"); addOne("books & history"); }
                else if (string.Equals(fb, "coding", StringComparison.OrdinalIgnoreCase)) { addOne("coding & tech"); }
                else if (string.Equals(fb, "music", StringComparison.OrdinalIgnoreCase)) { addOne("music & vinyl"); addOne("art & sketching"); }
                else { foreach (var part in fb.Split(',')) addOne(part); }
            }
            if (outList.Count == 0) outList.Add("gaming");
            return outList;
        }

        internal static string GetInterestsSummary(Dictionary<string, object> cfg)
        {
            var lst = NormalizeInterests(cfg.ContainsKey("interests") ? cfg["interests"] : null, Str(cfg, "interestPack", "gaming"));
            return string.Join(", ", lst.ToArray());
        }

        internal static object[] GetDefaultWardrobe()
        {
            return new object[]
            {
                new Dictionary<string, object> { { "id", "classic_midnight" }, { "name", "Midnight Sketch Cloak" }, { "note", "Signature cozy indigo comic outfit" }, { "cloakColor", "#2d264c" }, { "trimColor", "#e06d53" }, { "eyeColor", "#f9f5d7" }, { "hat", "none" }, { "accessory", "none" }, { "unusual", "none" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "trader_fedora" }, { "name", "TF2 Mann Co. High-Roller" }, { "note", "Burning Flames Unusual for checking steam keys!" }, { "cloakColor", "#5c3d2e" }, { "trimColor", "#e6b84c" }, { "eyeColor", "#fff1b8" }, { "hat", "tophat" }, { "accessory", "bowtie" }, { "unusual", "flames" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "cozy_pajamas" }, { "name", "Rainy Matcha PJs" }, { "note", "Soft sleepy mint robe & nightcap" }, { "cloakColor", "#284d46" }, { "trimColor", "#95d5b2" }, { "eyeColor", "#e9f5db" }, { "hat", "sleepcap" }, { "accessory", "scarf" }, { "unusual", "stars" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "pokemon_ace" }, { "name", "Pikachu Volt Hoodie" }, { "note", "Electric golden hoodie & crown" }, { "cloakColor", "#d9a426" }, { "trimColor", "#2b2b2b" }, { "eyeColor", "#ffffff" }, { "hat", "crown" }, { "accessory", "star_pin" }, { "unusual", "stars" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "artist_beret" }, { "name", "Crimson Easel Painter" }, { "note", "Warm crimson studio smock + French beret" }, { "cloakColor", "#7a2e40" }, { "trimColor", "#f4d19b" }, { "eyeColor", "#fff8dc" }, { "hat", "beret" }, { "accessory", "scarf" }, { "unusual", "hearts" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "lo_fi_dj" }, { "name", "Lo-Fi Cassette Vibes" }, { "note", "Neon dusk headphones + floating music notes" }, { "cloakColor", "#1f3a5f" }, { "trimColor", "#4cc9f0" }, { "eyeColor", "#a8f9ff" }, { "hat", "headphones" }, { "accessory", "glasses" }, { "unusual", "notes" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "research_nerd" }, { "name", "Midnight Scholar Coat" }, { "note", "Round study glasses + wizard hat for wiki rabbit holes" }, { "cloakColor", "#3a2d4c" }, { "trimColor", "#c8a2f2" }, { "eyeColor", "#fff3b0" }, { "hat", "wizard" }, { "accessory", "glasses" }, { "unusual", "stars" }, { "creator", "Original" } },
                new Dictionary<string, object> { { "id", "garden_sprout" }, { "name", "Garden Cat-Ears & Sprout" }, { "note", "Forest green cloak for watering globe sprouts" }, { "cloakColor", "#264e36" }, { "trimColor", "#8ac926" }, { "eyeColor", "#f1faee" }, { "hat", "sprout" }, { "accessory", "scarf" }, { "unusual", "none" }, { "creator", "Original" } }
            };
        }

        internal static void InitDataAndPaths()
        {
            RootDir = AppDomain.CurrentDomain.BaseDirectory;
            HtmlPath = Path.Combine(RootDir, "index.html");
            IconPath = Path.Combine(RootDir, "world.ico");

            bool useLocalData = File.Exists(HtmlPath);
            if (useLocalData)
            {
                DataDir = Path.Combine(RootDir, "data");
            }
            else
            {
                string appBase = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntigravityWorld");
                DataDir = Path.Combine(appBase, "data");
                IconPath = Path.Combine(appBase, "world.ico");
                if (!File.Exists(IconPath))
                {
                    byte[] icoBytes = ReadAssetBytes(null, "world.ico");
                    if (icoBytes != null)
                    {
                        Directory.CreateDirectory(appBase);
                        File.WriteAllBytes(IconPath, icoBytes);
                    }
                }
            }

            Directory.CreateDirectory(DataDir);
            ConfigPath = Path.Combine(DataDir, "config.json");
            MemoriesPath = Path.Combine(DataDir, "memories.json");
            ThreeCachePath = Path.Combine(DataDir, "three.min.js");
            SteamIconsPath = Path.Combine(DataDir, "steam_icons.json");
            PortfolioCsvPath = Path.Combine(DataDir, "portfolio.csv");

            if (!File.Exists(ConfigPath))
            {
                string envKey = (Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "").Trim();
                SaveJsonFile(ConfigPath, new Dictionary<string, object>
                {
                    { "apiKey", envKey },
                    { "model", "gemini-flash-lite-latest" },
                    { "autonomySeconds", 150 },
                    { "spotifyClientId", "" },
                    { "spotifyRefreshToken", "" },
                    { "spotifyAccessToken", "" },
                    { "spotifyExpiresUtc", "" }
                });
            }
            else
            {
                var cfg = LoadJsonFile(ConfigPath);
                bool dirty = false;
                foreach (string k in new[] { "emailAddress", "emailPassword", "emailProvider", "emailImapHost", "emailSmtpHost", "emailToken", "emailRefreshToken", "emailAccessToken" })
                {
                    if (cfg.ContainsKey(k)) { cfg.Remove(k); dirty = true; }
                }
                if (dirty) SaveJsonFile(ConfigPath, cfg);
            }

            if (!File.Exists(MemoriesPath))
            {
                object[] wDef = GetDefaultWardrobe();
                SaveJsonFile(MemoriesPath, new Dictionary<string, object>
                {
                    { "mood", "curious" },
                    { "moodReason", "Just woke up on your little 3D planet!" },
                    { "notes", new[] {
                        "Lives on a cozy 3D miniature globe with a cottage, pond, campfire, picnic blanket, and study desk.",
                        "Loves gaming trivia, music, stargazing, cozy hangouts, and helping out with email & focus tasks!"
                    }},
                    { "score", new Dictionary<string, object> { { "player", 0 }, { "ai", 0 }, { "draws", 0 }, { "hlStreak", 0 }, { "hlBest", 0 } } },
                    { "wardrobe", wDef },
                    { "currentOutfit", wDef[0] },
                    { "journal", new[] {
                        new Dictionary<string, object> {
                            { "time", DateTime.Now.ToString("HH:mm") },
                            { "mood", "excited" },
                            { "title", "Moved onto Your Desktop!" },
                            { "summary", "Set up my wardrobe, laptop desk, easel, and music machine!" }
                        }
                    }},
                    { "lastSeenUtc", DateTime.UtcNow.ToString("o") }
                });
            }
            else
            {
                var mem = LoadJsonFile(MemoriesPath);
                bool changed = false;
                if (!mem.ContainsKey("mood") || string.IsNullOrEmpty(Str(mem, "mood"))) { mem["mood"] = "curious"; changed = true; }
                if (!mem.ContainsKey("moodReason") || string.IsNullOrEmpty(Str(mem, "moodReason"))) { mem["moodReason"] = "Settling in and checking my wardrobe!"; changed = true; }
                if (!mem.ContainsKey("wardrobe") || mem["wardrobe"] == null)
                {
                    object[] wDef = GetDefaultWardrobe();
                    mem["wardrobe"] = wDef;
                    mem["currentOutfit"] = wDef[0];
                    changed = true;
                }
                if (!mem.ContainsKey("journal") || mem["journal"] == null)
                {
                    mem["journal"] = new[] {
                        new Dictionary<string, object> {
                            { "time", DateTime.Now.ToString("HH:mm") },
                            { "mood", "excited" },
                            { "title", "Moved onto Your Desktop!" },
                            { "summary", "Set up my wardrobe, laptop desk, easel, and music machine!" }
                        }
                    };
                    changed = true;
                }
                if (changed) SaveJsonFile(MemoriesPath, mem);
            }
            LoadSteamIconCache();
            LoadEmailVault();
        }

        internal static string GetStartupShortcutPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Antigravity World.lnk");
        }

        internal static void CreateShortcutFile(string linkPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            Type scType = sc.GetType();
            string exePath = Assembly.GetExecutingAssembly().Location;
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exePath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(exePath) });
            if (File.Exists(IconPath))
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { IconPath + ",0" });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Antigravity World - 3D AI Desktop Companion" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        internal static void StartAppWindow(string url)
        {
            string[] candidates = new[]
            {
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Google\Chrome\Application\chrome.exe"
            };
            string browser = null;
            foreach (string c in candidates) { if (File.Exists(c)) { browser = c; break; } }
            if (browser != null)
            {
                string prof = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntigravityWorld", "WindowProfile");
                Directory.CreateDirectory(prof);
                try
                {
                    string defDir = Path.Combine(prof, "Default");
                    Directory.CreateDirectory(defDir);
                    string prefPath = Path.Combine(defDir, "Preferences");
                    var pref = File.Exists(prefPath) ? FromJson(File.ReadAllText(prefPath, Encoding.UTF8)) : new Dictionary<string, object>();
                    pref["credentials_enable_service"] = false;
                    var pSec = (pref.ContainsKey("profile") && pref["profile"] is Dictionary<string, object>) ? (Dictionary<string, object>)pref["profile"] : new Dictionary<string, object>();
                    pSec["password_manager_enabled"] = false;
                    pSec["password_manager_leak_detection"] = false;
                    pref["profile"] = pSec;
                    var aSec = (pref.ContainsKey("autofill") && pref["autofill"] is Dictionary<string, object>) ? (Dictionary<string, object>)pref["autofill"] : new Dictionary<string, object>();
                    aSec["profile_enabled"] = false;
                    aSec["credit_card_enabled"] = false;
                    pref["autofill"] = aSec;
                    File.WriteAllText(prefPath, ToJson(pref), Encoding.UTF8);
                }
                catch { }
                var psi = new ProcessStartInfo
                {
                    FileName = browser,
                    Arguments = string.Format("--app=\"{0}\" --user-data-dir=\"{1}\" --start-maximized --disable-save-password-bubble --disable-features=msEdgeSidebarV2,Translate", url, prof),
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            else
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
        }

        internal static Dictionary<string, object> GetStatePayload()
        {
            var cfg = LoadJsonFile(ConfigPath);
            var mem = LoadJsonFile(MemoriesPath);
            string k = Str(cfg, "apiKey").Trim();
            string masked = k.Length > 8 ? (k.Substring(0, 6) + "..." + k.Substring(k.Length - 4)) : (k.Length > 0 ? "saved" : "");
            string m = Str(cfg, "model", "gemini-flash-lite-latest");
            if (string.IsNullOrEmpty(m) || m == "gemini-2.5-flash" || m == "gemini-2.0-flash") m = "gemini-flash-lite-latest";
            int autoSec = cfg.ContainsKey("autonomySeconds") ? IntVal(cfg, "autonomySeconds", 150) : 150;
            bool spLinked = !string.IsNullOrEmpty(Str(cfg, "spotifyRefreshToken")) && !string.IsNullOrEmpty(Str(cfg, "spotifyClientId"));
            string spClientId = Str(cfg, "spotifyClientId");

            double hoursAway = 0.0;
            string lsStr = Str(mem, "lastSeenUtc");
            if (!string.IsNullOrEmpty(lsStr))
            {
                DateTime ls;
                if (DateTime.TryParse(lsStr, out ls))
                    hoursAway = Math.Round((DateTime.UtcNow - ls.ToUniversalTime()).TotalHours, 1);
            }
            mem["lastSeenUtc"] = DateTime.UtcNow.ToString("o");
            SaveJsonFile(MemoriesPath, mem);

            bool isStartup = File.Exists(GetStartupShortcutPath());
            var emailListOut = GetPublicEmailList();
            string aiProv = Str(cfg, "aiProvider", "gemini");
            string locUrl = Str(cfg, "localBaseUrl", "http://localhost:11434");
            string locMod = Str(cfg, "localModel", "llama3.2");
            string wCity = Str(cfg, "weatherCity");
            var iList = NormalizeInterests(cfg.ContainsKey("interests") ? cfg["interests"] : null, Str(cfg, "interestPack", "gaming"));
            string iPack = string.Join(", ", iList.ToArray());
            bool crowdOn = Bool(cfg, "crowdRoam", false);
            bool voiceOn = cfg.ContainsKey("voiceBlips") ? Bool(cfg, "voiceBlips", true) : true;
            string savedRelay = Str(cfg, "relayUrl", "http://127.0.0.1:45888");
            if (!RoomState.Connected && !string.IsNullOrEmpty(savedRelay)) RoomState.RelayUrl = savedRelay;
            bool hasBrain = ((aiProv == "ollama" || aiProv == "openai_compat") && !string.IsNullOrWhiteSpace(locUrl)) || !string.IsNullOrWhiteSpace(k);

            return new Dictionary<string, object>
            {
                { "hasApiKey", hasBrain },
                { "hasCloudKey", !string.IsNullOrWhiteSpace(k) },
                { "aiProvider", aiProv },
                { "localBaseUrl", locUrl },
                { "localModel", locMod },
                { "weatherCity", wCity },
                { "interests", iList },
                { "interestPack", iPack },
                { "crowdRoam", crowdOn },
                { "voiceBlips", voiceOn },
                { "room", RoomState.ToPublicDict() },
                { "maskedKey", masked },
                { "model", m },
                { "autonomySeconds", autoSec },
                { "launchOnStartup", isStartup },
                { "spotifyLinked", spLinked },
                { "spotifyClientId", spClientId },
                { "spotifyRedirectUri", "http://127.0.0.1:" + BoundPort + "/api/spotify/callback" },
                { "emailConnected", emailListOut.Count > 0 },
                { "activeEmail", ActiveEmail ?? "" },
                { "emailAccounts", emailListOut.ToArray() },
                { "emailAutoSendReplies", EmailAutoSendReplies },
                { "emailRememberSession", EmailRememberSession },
                { "emailSessionOnly", !EmailRememberSession },
                { "outlookRedirectUri", "http://127.0.0.1:" + BoundPort + "/api/email/oauth-callback" },
                { "calendarIcalUrl", Str(cfg, "calendarIcalUrl") },
                { "memories", mem },
                { "hoursAway", hoursAway },
                { "localHour", DateTime.Now.Hour },
                { "portfolioSample", GetPortfolioHighlights(14).ToArray() }
            };
        }

        internal static void SaveJournalEntry(string mood, string title, string summary, string chapter = "", string query = "", string findings = "")
        {
            lock (StateLock)
            {
                try
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    var list = new List<object>();
                    if (mem.ContainsKey("journal") && mem["journal"] is ArrayList)
                        foreach (object j in (ArrayList)mem["journal"]) list.Add(j);
                    list.Insert(0, new Dictionary<string, object>
                    {
                        { "time", DateTime.Now.ToString("MMM dd HH:mm") },
                        { "mood", string.IsNullOrEmpty(mood) ? "curious" : mood },
                        { "title", title },
                        { "summary", summary },
                        { "chapter", chapter },
                        { "query", query },
                        { "findings", string.IsNullOrEmpty(findings) ? summary : findings }
                    });
                    while (list.Count > 40) list.RemoveAt(list.Count - 1);
                    mem["journal"] = list.ToArray();
                    if (!string.IsNullOrEmpty(mood)) mem["mood"] = mood;
                    if (!string.IsNullOrEmpty(title)) mem["moodReason"] = title;
                    SaveJsonFile(MemoriesPath, mem);
                }
                catch { }
            }
        }

        internal static void SaveMemoryFact(string fact)
        {
            lock (StateLock)
            {
                try
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    var list = new List<string>();
                    if (mem.ContainsKey("notes") && mem["notes"] is ArrayList)
                        foreach (object n in (ArrayList)mem["notes"]) list.Add(Convert.ToString(n));
                    if (!list.Contains(fact))
                    {
                        list.Add(fact);
                        while (list.Count > 30) list.RemoveAt(0);
                        mem["notes"] = list.ToArray();
                        SaveJsonFile(MemoriesPath, mem);
                    }
                }
                catch { }
            }
        }

        internal static Dictionary<string, object> EquipWardrobeId(string outfitId)
        {
            lock (StateLock)
            {
                try
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    object wObj = mem.ContainsKey("wardrobe") && mem["wardrobe"] != null ? mem["wardrobe"] : GetDefaultWardrobe();
                    IEnumerable items = wObj as IEnumerable;
                    if (items != null)
                    {
                        foreach (object o in items)
                        {
                            var od = o as Dictionary<string, object>;
                            if (od == null) continue;
                            if (Str(od, "id") == outfitId || Str(od, "name").Equals(outfitId, StringComparison.OrdinalIgnoreCase))
                            {
                                mem["currentOutfit"] = od;
                                SaveJsonFile(MemoriesPath, mem);
                                return od;
                            }
                        }
                    }
                }
                catch { }
                return null;
            }
        }

        internal static Dictionary<string, object> ApplyOutfitAction(Dictionary<string, object> actObj)
        {
            if (actObj == null) return null;
            lock (StateLock)
            {
                try
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    var wList = new List<object>();
                    object wRaw = mem.ContainsKey("wardrobe") && mem["wardrobe"] != null ? mem["wardrobe"] : GetDefaultWardrobe();
                    foreach (object x in (IEnumerable)wRaw) wList.Add(x);

                    if (actObj.ContainsKey("newOutfit") && actObj["newOutfit"] is Dictionary<string, object>)
                    {
                        var no = (Dictionary<string, object>)actObj["newOutfit"];
                        string rawId = Str(no, "id");
                        string nid = !string.IsNullOrEmpty(rawId) ? Regex.Replace(rawId, "[^a-zA-Z0-9_-]", "_") : ("custom_" + Rng.Next(100, 999));
                        string cc = Regex.IsMatch(Str(no, "cloakColor"), "^#[0-9a-fA-F]{6}$") ? Str(no, "cloakColor") : "#3b3064";
                        string tc = Regex.IsMatch(Str(no, "trimColor"), "^#[0-9a-fA-F]{6}$") ? Str(no, "trimColor") : "#d97757";
                        string ec = Regex.IsMatch(Str(no, "eyeColor"), "^#[0-9a-fA-F]{6}$") ? Str(no, "eyeColor") : "#fff8dc";
                        var created = new Dictionary<string, object>
                        {
                            { "id", nid },
                            { "name", Str(no, "name", "Custom Mood Fit") },
                            { "note", Str(no, "note", "Designed spontaneously by your chibi!") },
                            { "cloakColor", cc },
                            { "trimColor", tc },
                            { "eyeColor", ec },
                            { "hat", Str(no, "hat", "none").ToLowerInvariant() },
                            { "accessory", Str(no, "accessory", "none").ToLowerInvariant() },
                            { "unusual", Str(no, "unusual", "none").ToLowerInvariant() },
                            { "creator", "Chibi (Custom)" }
                        };
                        bool replaced = false;
                        for (int i = 0; i < wList.Count; i++)
                        {
                            var wd = wList[i] as Dictionary<string, object>;
                            if (wd != null && Str(wd, "id") == nid) { wList[i] = created; replaced = true; break; }
                        }
                        if (!replaced)
                        {
                            wList.Add(created);
                            while (wList.Count > 24) wList.RemoveAt(7);
                        }
                        mem["wardrobe"] = wList.ToArray();
                        mem["currentOutfit"] = created;
                        SaveJsonFile(MemoriesPath, mem);
                        return created;
                    }
                    if (actObj.ContainsKey("wearOutfit") && !string.IsNullOrEmpty(Str(actObj, "wearOutfit")))
                        return EquipWardrobeId(Str(actObj, "wearOutfit"));
                }
                catch { }
                return null;
            }
        }

        internal static void SendHttpBytes(NetworkStream stream, int code, string ctype, byte[] bytes)
        {
            string st = code == 200 ? "OK" : (code == 204 ? "No Content" : "Not Found");
            string hdr = string.Format("HTTP/1.1 {0} {1}\r\nContent-Type: {2}\r\nContent-Length: {3}\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: Content-Type\r\nConnection: close\r\n\r\n",
                code, st, ctype, bytes.Length);
            byte[] hb = Encoding.ASCII.GetBytes(hdr);
            stream.Write(hb, 0, hb.Length);
            if (bytes.Length > 0) stream.Write(bytes, 0, bytes.Length);
        }

        internal static void SendJson(NetworkStream stream, object obj, int code = 200)
        {
            SendHttpBytes(stream, code, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(ToJson(obj)));
        }

        internal static Dictionary<string, string> ParseQueryDict(string qs)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(qs)) return d;
            foreach (string part in qs.Split('&'))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int idx = part.IndexOf('=');
                if (idx >= 0)
                {
                    string k = Uri.UnescapeDataString(part.Substring(0, idx).Replace('+', ' '));
                    string v = Uri.UnescapeDataString(part.Substring(idx + 1).Replace('+', ' '));
                    d[k] = v;
                }
            }
            return d;
        }

        internal static byte[] GetThreeJsBytes()
        {
            if (File.Exists(ThreeCachePath) && new FileInfo(ThreeCachePath).Length > 100000)
                return File.ReadAllBytes(ThreeCachePath);
            byte[] embedded = ReadAssetBytes(null, "three.min.js");
            if (embedded != null && embedded.Length > 100000)
            {
                try { File.WriteAllBytes(ThreeCachePath, embedded); } catch { }
                return embedded;
            }
            string[] urls = new[]
            {
                "https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.min.js",
                "https://cdnjs.cloudflare.com/ajax/libs/three.js/0.160.0/three.min.js",
                "https://unpkg.com/three@0.160.0/build/three.min.js"
            };
            foreach (string u in urls)
            {
                try
                {
                    byte[] bytes = Http.GetByteArrayAsync(u).GetAwaiter().GetResult();
                    if (bytes != null && bytes.Length > 100000)
                    {
                        File.WriteAllBytes(ThreeCachePath, bytes);
                        return bytes;
                    }
                }
                catch { }
            }
            return null;
        }

        internal static void HandleRoute(NetworkStream stream, string method, string path, Dictionary<string, string> q, string body)
        {
            if (path == "/" || path == "/index.html")
            {
                byte[] html = ReadAssetBytes(HtmlPath, "index.html");
                if (html != null) SendHttpBytes(stream, 200, "text/html; charset=utf-8", html);
                else SendHttpBytes(stream, 404, "text/plain", Encoding.UTF8.GetBytes("index.html missing"));
                return;
            }
            if (path == "/three.min.js")
            {
                byte[] tb = GetThreeJsBytes();
                if (tb != null) SendHttpBytes(stream, 200, "application/javascript; charset=utf-8", tb);
                else SendHttpBytes(stream, 404, "application/javascript", Encoding.UTF8.GetBytes("// three fallback"));
                return;
            }
            if (path == "/api/img")
            {
                string iu = (q.ContainsKey("url") ? q["url"] : "").Trim();
                if (iu.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) iu = "https://" + iu.Substring(7);
                if (iu.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var resp = Http.GetAsync(iu).GetAwaiter().GetResult();
                        if (resp.IsSuccessStatusCode)
                        {
                            byte[] ib = resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                            string ct = resp.Content.Headers.ContentType != null ? resp.Content.Headers.ContentType.ToString() : "image/png";
                            SendHttpBytes(stream, 200, ct, ib);
                            return;
                        }
                    }
                    catch { }
                }
                SendHttpBytes(stream, 404, "text/plain", Encoding.UTF8.GetBytes("Not found"));
                return;
            }
            if (path == "/api/ping") { SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "pong", true }, { "ver", AppVersion } }); return; }
            if (path == "/api/heartbeat") { LastBeatUtc = DateTime.UtcNow; SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "ver", AppVersion } }); return; }
            if (path == "/api/close") { SendJson(stream, new Dictionary<string, object> { { "ok", true } }); Running = false; return; }
            if (path == "/api/state") { SendJson(stream, GetStatePayload()); return; }

            if (path == "/api/config")
            {
                var reqObj = FromJson(body);
                lock (StateLock)
                {
                    var cfg = LoadJsonFile(ConfigPath);
                    foreach (string k in new[] { "apiKey", "model", "aiProvider", "localBaseUrl", "localModel", "weatherCity", "interestPack", "relayUrl" })
                    {
                        if (reqObj.ContainsKey(k) && reqObj[k] != null) cfg[k] = Str(reqObj, k).Trim();
                    }
                    if (reqObj.ContainsKey("interests") && reqObj["interests"] != null)
                    {
                        var normInts = NormalizeInterests(reqObj["interests"], Str(cfg, "interestPack", "gaming"));
                        cfg["interests"] = normInts;
                        cfg["interestPack"] = string.Join(", ", normInts.ToArray());
                    }
                    if (reqObj.ContainsKey("autonomySeconds") && reqObj["autonomySeconds"] != null) cfg["autonomySeconds"] = IntVal(reqObj, "autonomySeconds", 150);
                    foreach (string bk in new[] { "crowdRoam", "voiceBlips" })
                    {
                        if (reqObj.ContainsKey(bk) && reqObj[bk] != null) cfg[bk] = Bool(reqObj, bk);
                    }
                    SaveJsonFile(ConfigPath, cfg);
                }
                SendJson(stream, GetStatePayload());
                return;
            }

            if (path == "/api/local/models")
            {
                string p = q.ContainsKey("provider") ? q["provider"] : "ollama";
                string u = q.ContainsKey("url") ? q["url"] : "http://localhost:11434";
                SendJson(stream, GetLocalAiModels(p, u));
                return;
            }
            if (path == "/api/weather")
            {
                string city = q.ContainsKey("city") ? q["city"].Trim() : "";
                var cfgW = LoadJsonFile(ConfigPath);
                if (string.IsNullOrEmpty(city)) city = Str(cfgW, "weatherCity");
                var wRes = GetLiveWeather(city);
                if (!string.IsNullOrEmpty(city) && Bool(wRes, "ok"))
                {
                    cfgW["weatherCity"] = Str(wRes, "city", city);
                    SaveJsonFile(ConfigPath, cfgW);
                }
                SendJson(stream, wRes);
                return;
            }
            if (path == "/api/todo")
            {
                var reqObj = FromJson(body);
                SendJson(stream, InvokeTodoAction(Str(reqObj, "cmd"), Str(reqObj, "text"), Str(reqObj, "id"), Str(reqObj, "listId")));
                return;
            }
            if (path == "/api/calendar")
            {
                var reqObj = FromJson(body);
                SendJson(stream, InvokeCalendarAction(Str(reqObj, "cmd"), reqObj));
                return;
            }

            if (path == "/api/room/join")
            {
                var reqObj = FromJson(body);
                bool autoC = !reqObj.ContainsKey("autoChibiChat") || reqObj["autoChibiChat"] == null || Bool(reqObj, "autoChibiChat", true);
                SendJson(stream, JoinMultiRoom(Str(reqObj, "relayUrl"), Str(reqObj, "roomCode"), autoC, Str(reqObj, "mode")));
                return;
            }
            if (path == "/api/room/leave") { SendJson(stream, LeaveMultiRoom()); return; }
            if (path == "/api/room/sync") { SendJson(stream, SyncMultiRoom(FromJson(body), null)); return; }
            if (path == "/api/room/say")
            {
                var reqObj = FromJson(body);
                string txt = Str(reqObj, "text").Trim();
                if (!string.IsNullOrEmpty(txt))
                {
                    var sayObj = new Dictionary<string, object> { { "text", txt }, { "targetPeerId", Str(reqObj, "targetPeerId") }, { "isAuto", false }, { "turn", 0 } };
                    var snap = reqObj.ContainsKey("worldSnap") ? reqObj["worldSnap"] as Dictionary<string, object> : null;
                    SendJson(stream, SyncMultiRoom(snap, sayObj));
                }
                else SendJson(stream, new Dictionary<string, object> { { "ok", false }, { "error", "Empty message" } });
                return;
            }
            if (path == "/api/room/chibi-tick") { SendJson(stream, InvokeRoomChibiTick(FromJson(body))); return; }
            if (path == "/api/room/auto")
            {
                var reqObj = FromJson(body);
                RoomState.AutoChibiChat = Bool(reqObj, "enabled", true);
                SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "autoChibiChat", RoomState.AutoChibiChat }, { "state", GetStatePayload() } });
                return;
            }
            if (path == "/api/crowd/chatter")
            {
                SendJson(stream, InvokeCrowdChatter(FromJson(body)));
                return;
            }

            if (path == "/api/memory")
            {
                var reqObj = FromJson(body);
                lock (StateLock)
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    if (reqObj.ContainsKey("notes") && reqObj["notes"] != null) mem["notes"] = reqObj["notes"];
                    if (reqObj.ContainsKey("score") && reqObj["score"] != null) mem["score"] = reqObj["score"];
                    if (reqObj.ContainsKey("mood") && !string.IsNullOrEmpty(Str(reqObj, "mood"))) mem["mood"] = Str(reqObj, "mood");
                    if (reqObj.ContainsKey("addNote") && !string.IsNullOrEmpty(Str(reqObj, "addNote"))) SaveMemoryFact(Str(reqObj, "addNote"));
                    if (reqObj.ContainsKey("notes") || reqObj.ContainsKey("score") || reqObj.ContainsKey("mood")) SaveJsonFile(MemoriesPath, mem);
                }
                SendJson(stream, GetStatePayload());
                return;
            }
            if (path == "/api/shortcut")
            {
                CreateShortcutFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antigravity World.lnk"));
                SendJson(stream, new Dictionary<string, object> { { "ok", true } });
                return;
            }
            if (path == "/api/startup")
            {
                var reqObj = FromJson(body);
                bool enable = Bool(reqObj, "enabled");
                string scPath = GetStartupShortcutPath();
                if (enable) CreateShortcutFile(scPath);
                else if (File.Exists(scPath)) File.Delete(scPath);
                SendJson(stream, GetStatePayload());
                return;
            }
            if (path == "/api/open-url")
            {
                var reqObj = FromJson(body);
                string u = Str(reqObj, "url");
                if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
                SendJson(stream, new Dictionary<string, object> { { "ok", true } });
                return;
            }
            if (path == "/api/market")
            {
                string game = q.ContainsKey("game") ? q["game"] : "cs2";
                string qry = q.ContainsKey("q") ? q["q"] : "";
                SendJson(stream, LookupMarketItem(game, qry));
                return;
            }
            if (path == "/api/higherlower")
            {
                SendJson(stream, NewHigherLowerRound(q.ContainsKey("genre") ? q["genre"] : "mix", q.ContainsKey("exclude") ? q["exclude"] : ""));
                return;
            }
            if (path == "/api/autonomy")
            {
                var reqObj = FromJson(body);
                string reason = !string.IsNullOrEmpty(Str(reqObj, "reason")) ? Str(reqObj, "reason") : "curiosity";
                SendJson(stream, InvokeAutonomousPulse(reason));
                return;
            }
            if (path == "/api/wardrobe")
            {
                var reqObj = FromJson(body);
                var mem = LoadJsonFile(MemoriesPath);
                if (!mem.ContainsKey("wardrobe") || mem["wardrobe"] == null) mem["wardrobe"] = GetDefaultWardrobe();
                var equipped = ApplyOutfitAction(reqObj);
                SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "equipped", equipped }, { "state", GetStatePayload() } });
                return;
            }
            if (path == "/api/mii") { SendJson(stream, HandleMiiRoute(FromJson(body))); return; }

            if (path == "/api/music/play")
            {
                string mq = q.ContainsKey("q") ? q["q"] : "";
                if (string.IsNullOrEmpty(mq) && !string.IsNullOrEmpty(body)) mq = Str(FromJson(body), "query");
                LastBeatUtc = DateTime.UtcNow;
                SendJson(stream, ResolveInWorldSong(mq));
                return;
            }
            if (path == "/api/spotify/auth-url") { SendJson(stream, StartSpotifyPKCE(Str(FromJson(body), "clientId"))); return; }
            if (path == "/api/spotify/callback")
            {
                bool ok = CompleteSpotifyCallback(q.ContainsKey("code") ? q["code"] : "");
                string htm = ok
                    ? "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;display:flex;align-items:center;justify-content:center;height:100vh;'><div style='border:2px solid #19181d;padding:24px 32px;text-align:center;'><h2>spotify linked!</h2><p>your chibi can now listen along &amp; play music.<br/>you can close this browser tab.</p></div></body></html>"
                    : "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;padding:40px;'><h3>could not complete spotify link.</h3></body></html>";
                SendHttpBytes(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(htm));
                return;
            }
            if (path == "/api/spotify/now") { SendJson(stream, GetSpotifyNowPlaying()); return; }
            if (path == "/api/spotify/action")
            {
                var reqObj = FromJson(body);
                LastBeatUtc = DateTime.UtcNow;
                SendJson(stream, InvokeSpotifyAction(Str(reqObj, "cmd"), Str(reqObj, "query")));
                return;
            }

            if (HandleEmailRoutes(stream, path, q, body)) return;

            if (path == "/api/chat")
            {
                LastBeatUtc = DateTime.UtcNow;
                SendJson(stream, HandleChatRequest(FromJson(body)));
                return;
            }
            if (path == "/api/journal/chat")
            {
                LastBeatUtc = DateTime.UtcNow;
                SendJson(stream, HandleJournalChat(FromJson(body)));
                return;
            }

            SendHttpBytes(stream, 404, "text/plain", Encoding.UTF8.GetBytes("Not found"));
        }

        internal static Dictionary<string, object> HandleMiiRoute(Dictionary<string, object> reqObj)
        {
            var mem = LoadJsonFile(MemoriesPath);
            var savedList = new List<Dictionary<string, object>>();
            if (mem.ContainsKey("savedMiis") && mem["savedMiis"] is ArrayList)
            {
                foreach (object mItem in (ArrayList)mem["savedMiis"])
                {
                    var d = mItem as Dictionary<string, object>;
                    if (d != null) savedList.Add(d);
                }
            }
            if (Bool(reqObj, "reset"))
            {
                mem.Remove("miiProfile");
                SaveJsonFile(MemoriesPath, mem);
                return new Dictionary<string, object> { { "ok", true }, { "reset", true }, { "state", GetStatePayload() } };
            }
            string aid = Str(reqObj, "activateId");
            if (!string.IsNullOrEmpty(aid))
            {
                Dictionary<string, object> found = null;
                foreach (var mItem in savedList) if (Str(mItem, "id") == aid) { found = mItem; break; }
                if (found != null)
                {
                    found["customized"] = true;
                    mem["miiProfile"] = found;
                    if (Regex.IsMatch(Str(found, "shirtColor"), "^#[0-9a-fA-F]{6}$"))
                    {
                        var cur = (mem.ContainsKey("currentOutfit") ? mem["currentOutfit"] as Dictionary<string, object> : null) ?? (Dictionary<string, object>)GetDefaultWardrobe()[0];
                        cur["cloakColor"] = Str(found, "shirtColor");
                        mem["currentOutfit"] = cur;
                    }
                    SaveJsonFile(MemoriesPath, mem);
                    return new Dictionary<string, object> { { "ok", true }, { "miiProfile", found }, { "state", GetStatePayload() } };
                }
                return new Dictionary<string, object> { { "ok", false }, { "error", "Mii not found" }, { "state", GetStatePayload() } };
            }
            string did = Str(reqObj, "deleteId");
            if (!string.IsNullOrEmpty(did))
            {
                savedList.RemoveAll(x => Str(x, "id") == did);
                mem["savedMiis"] = savedList.ToArray();
                SaveJsonFile(MemoriesPath, mem);
                return new Dictionary<string, object> { { "ok", true }, { "state", GetStatePayload() } };
            }
            var prof = (reqObj.ContainsKey("profile") && reqObj["profile"] is Dictionary<string, object>)
                ? (Dictionary<string, object>)reqObj["profile"] : reqObj;
            bool saveAsNew = Bool(reqObj, "saveAsNew");
            if (mem.ContainsKey("miiProfile") && mem["miiProfile"] is Dictionary<string, object> && savedList.Count == 0)
            {
                var prevM = (Dictionary<string, object>)mem["miiProfile"];
                if (string.IsNullOrEmpty(Str(prevM, "id"))) prevM["id"] = "mii_starter";
                savedList.Add(prevM);
            }
            string rawNm = Str(prof, "miiName", "agy").Trim();
            if (string.IsNullOrEmpty(rawNm)) rawNm = "agy";
            if (rawNm.Length > 18) rawNm = rawNm.Substring(0, 18);
            prof["miiName"] = rawNm;
            prof["customized"] = true;
            if (saveAsNew || string.IsNullOrEmpty(Str(prof, "id")))
                prof["id"] = "mii_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            bool updatedSlot = false;
            for (int idx = 0; idx < savedList.Count; idx++)
            {
                if (Str(savedList[idx], "id") == Str(prof, "id")) { savedList[idx] = prof; updatedSlot = true; break; }
            }
            if (!updatedSlot)
            {
                savedList.Add(prof);
                while (savedList.Count > 24) savedList.RemoveAt(0);
            }
            mem["savedMiis"] = savedList.ToArray();
            mem["miiProfile"] = prof;
            if (Regex.IsMatch(Str(prof, "shirtColor"), "^#[0-9a-fA-F]{6}$"))
            {
                var cur = (mem.ContainsKey("currentOutfit") ? mem["currentOutfit"] as Dictionary<string, object> : null) ?? (Dictionary<string, object>)GetDefaultWardrobe()[0];
                cur["cloakColor"] = Str(prof, "shirtColor");
                mem["currentOutfit"] = cur;
            }
            SaveJsonFile(MemoriesPath, mem);
            return new Dictionary<string, object> { { "ok", true }, { "miiProfile", prof }, { "state", GetStatePayload() } };
        }

        internal static void HandleEventsStream(TcpClient client, NetworkStream stream)
        {
            System.Threading.Interlocked.Increment(ref ActiveStreams);
            try
            {
                byte[] hdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream; charset=utf-8\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n: ok\n\n");
                stream.Write(hdr, 0, hdr.Length);
                stream.Flush();
                HadClient = true;
                LastBeatUtc = DateTime.UtcNow;
                int ticks = 0;
                while (Running)
                {
                    System.Threading.Thread.Sleep(400);
                    try
                    {
                        if (client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0)
                            break;
                    }
                    catch { break; }
                    LastBeatUtc = DateTime.UtcNow;
                    if (++ticks >= 20)
                    {
                        ticks = 0;
                        byte[] ping = Encoding.ASCII.GetBytes(": ping\n\n");
                        stream.Write(ping, 0, ping.Length);
                        stream.Flush();
                    }
                }
            }
            catch { }
            finally
            {
                System.Threading.Interlocked.Decrement(ref ActiveStreams);
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            bool smokeTest = Array.Exists(args ?? new string[0], a => a.Equals("-SmokeTest", StringComparison.OrdinalIgnoreCase));
            bool relayMode = Array.Exists(args ?? new string[0], a => a.Equals("-Relay", StringComparison.OrdinalIgnoreCase));
            if (relayMode) return RunRelayMode(args);

            InitDataAndPaths();

            if (!smokeTest)
            {
                try
                {
                    string pingRaw = "";
                    using (var pCts = new System.Threading.CancellationTokenSource(1200))
                    {
                        var pResp = Http.GetAsync("http://127.0.0.1:45777/api/ping", pCts.Token).GetAwaiter().GetResult();
                        if (pResp.IsSuccessStatusCode)
                            pingRaw = pResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    }
                    var pingObj = FromJson(pingRaw);
                    if (Bool(pingObj, "pong"))
                    {
                        if (Str(pingObj, "ver") == AppVersion)
                        {
                            StartAppWindow("http://127.0.0.1:45777");
                            return 0;
                        }
                        try
                        {
                            var cCts = new System.Threading.CancellationTokenSource(1200);
                            Http.PostAsync("http://127.0.0.1:45777/api/close", new StringContent("{}", Encoding.UTF8, "application/json"), cCts.Token).GetAwaiter().GetResult();
                        }
                        catch { }
                        for (int w = 0; w < 20; w++)
                        {
                            System.Threading.Thread.Sleep(100);
                            try { Http.GetStringAsync("http://127.0.0.1:45777/api/ping").GetAwaiter().GetResult(); }
                            catch { break; }
                        }
                    }
                }
                catch { }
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
            AppUrl = "http://127.0.0.1:" + BoundPort;

            if (smokeTest)
            {
                string stJson = ToJson(GetStatePayload());
                string spJson = ToJson(GetSpotifyNowPlaying());
                EquipWardrobeId("classic_midnight");
                listener.Stop();
                Console.WriteLine("SMOKE_OK port=" + BoundPort + " stLen=" + stJson.Length + " sp=" + spJson);
                return 0;
            }

            StartAppWindow(AppUrl);

            while (Running)
            {
                if (listener.Pending())
                {
                    TcpClient acceptedClient = listener.AcceptTcpClient();
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate(object stateObj)
                    {
                        TcpClient client = (TcpClient)stateObj;
                        System.Threading.Interlocked.Increment(ref ActiveRoutes);
                        try
                        {
                            client.ReceiveTimeout = 60000;
                            client.SendTimeout = 60000;
                            NetworkStream stream = client.GetStream();
                            var hBytes = new List<byte>();
                            int mState = 0;
                            while (true)
                            {
                                int b = stream.ReadByte();
                                if (b == -1) break;
                                hBytes.Add((byte)b);
                                if ((mState == 0 || mState == 2) && b == 13) mState++;
                                else if ((mState == 1 || mState == 3) && b == 10) mState++;
                                else mState = 0;
                                if (mState == 4 || hBytes.Count > 65536) break;
                            }
                            if (hBytes.Count > 0)
                            {
                                string hText = Encoding.ASCII.GetString(hBytes.ToArray());
                                string[] lines = hText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                                string[] parts = lines[0].Split(' ');
                                string method = parts.Length > 0 ? parts[0].ToUpperInvariant() : "GET";
                                string rawUrl = parts.Length > 1 ? parts[1] : "/";
                                int cLen = 0;
                                foreach (string ln in lines)
                                {
                                    Match cm = Regex.Match(ln, @"^Content-Length:\s*(\d+)", RegexOptions.IgnoreCase);
                                    if (cm.Success) cLen = int.Parse(cm.Groups[1].Value);
                                }
                                string body = "";
                                if (cLen > 0 && cLen < 2097152)
                                {
                                    byte[] buf = new byte[cLen];
                                    int read = 0;
                                    while (read < cLen)
                                    {
                                        int n = stream.Read(buf, read, cLen - read);
                                        if (n <= 0) break;
                                        read += n;
                                    }
                                    body = Encoding.UTF8.GetString(buf, 0, read);
                                }
                                string path = rawUrl;
                                string qs = "";
                                int qi = rawUrl.IndexOf('?');
                                if (qi >= 0) { path = rawUrl.Substring(0, qi); qs = rawUrl.Substring(qi + 1); }
                                var q = ParseQueryDict(qs);
                                HadClient = true;
                                LastBeatUtc = DateTime.UtcNow;

                                if (method == "OPTIONS") SendHttpBytes(stream, 204, "text/plain", new byte[0]);
                                else if (path == "/api/ping") SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "pong", true }, { "ver", AppVersion } });
                                else if (path == "/api/heartbeat") { LastBeatUtc = DateTime.UtcNow; SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "ver", AppVersion } }); }
                                else if (path == "/api/events") { HandleEventsStream(client, stream); }
                                else { HandleRoute(stream, method, path, q, body); }
                                LastBeatUtc = DateTime.UtcNow;
                            }
                        }
                        catch (Exception ex)
                        {
                            try
                            {
                                SendJson(client.GetStream(), new Dictionary<string, object> {
                                    { "ok", false },
                                    { "reply", "Tiny hiccup on server (" + ex.Message + ")—try again!" },
                                    { "error", ex.Message }
                                });
                            }
                            catch { }
                        }
                        finally
                        {
                            System.Threading.Interlocked.Decrement(ref ActiveRoutes);
                            try { client.Close(); } catch { }
                        }
                    }, acceptedClient);
                }
                else
                {
                    System.Threading.Thread.Sleep(25);
                    if (System.Threading.Thread.VolatileRead(ref ActiveRoutes) > 0 || System.Threading.Thread.VolatileRead(ref ActiveStreams) > 0)
                        LastBeatUtc = DateTime.UtcNow;
                    double sinceStart = (DateTime.UtcNow - StartedUtc).TotalSeconds;
                    double sinceBeat = (DateTime.UtcNow - LastBeatUtc).TotalSeconds;
                    if ((!HadClient && sinceStart > 120) || (HadClient && sinceBeat > 300))
                        Running = false;
                }
            }

            try
            {
                var mem = LoadJsonFile(MemoriesPath);
                mem["lastSeenUtc"] = DateTime.UtcNow.ToString("o");
                SaveJsonFile(MemoriesPath, mem);
            }
            catch { }
            try { LeaveMultiRoom(); } catch { }
            try { listener.Stop(); } catch { }
            return 0;
        }
    }
}
