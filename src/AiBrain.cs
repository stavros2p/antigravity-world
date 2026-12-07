using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AntigravityWorld
{
    internal static partial class App
    {
        internal static readonly Random Rng = new Random();
        private static string LastGeminiError = "";
        private static bool DisableGoogleGrounding = false;
        private static readonly HashSet<string> DeadModels = new HashSet<string>();
        private static Dictionary<string, string> SteamIconCache = new Dictionary<string, string>();
        private static Dictionary<string, string> Cs2SkinIcons = null;
        private static readonly Dictionary<int, ArrayList> TcgGroupsByCat = new Dictionary<int, ArrayList>();
        private static readonly Dictionary<string, ArrayList> TcgProductsByGroup = new Dictionary<string, ArrayList>();
        private static readonly Dictionary<string, Tuple<DateTime, Dictionary<string, object>>> WeatherCache = new Dictionary<string, Tuple<DateTime, Dictionary<string, object>>>();

        private static readonly string[][] HLSeeds = new[]
        {
            new[] { "tf2", "Mann Co. Supply Crate Key" },
            new[] { "tf2", "Tour of Duty Ticket" },
            new[] { "tf2", "Earbuds" },
            new[] { "tf2", "A Distinctive Lack of Hue" },
            new[] { "tf2", "Backpack Expander" },
            new[] { "cs2", "AK-47 | Redline (Field-Tested)" },
            new[] { "cs2", "AWP | Asiimov (Field-Tested)" },
            new[] { "cs2", "AWP | Asiimov (Battle-Scarred)" },
            new[] { "cs2", "USP-S | Cortex (Minimal Wear)" },
            new[] { "cs2", "Desert Eagle | Printstream (Field-Tested)" },
            new[] { "cs2", "Glock-18 | Water Elemental (Minimal Wear)" },
            new[] { "cs2", "Kilowatt Case" },
            new[] { "pokemon", "Mewtwo ex 151/128" },
            new[] { "pokemon", "Jirachi ex 155/128" },
            new[] { "pokemon", "Mega Charizard X ex 023" },
            new[] { "pokemon", "Groudon 111/103" },
            new[] { "pokemon", "Articuno 161/159" },
            new[] { "pokemon", "Mesprit 204/191" }
        };

        private static readonly string[] CuriosityPrompts = new[]
        {
            "Follow whatever genuinely fascinates you right now! Search the web for a mind-blowing story about space, rogue planets, black holes, or cosmic scale, and share your genuine reaction with your friend.",
            "Search the web for something bizarre and wonderful in nature or deep-sea biology (like octopus brains, slime molds, immortal jellyfish, or ancient trees) and tell your friend what amazed you.",
            "Dive down a random history or ancient-invention rabbit hole (like the Antikythera mechanism, Roman self-healing concrete, ancient maps, or forgotten cities) and share what you learned!",
            "Get curious about music history, rare instruments, sound illusions, or the story behind an iconic song — feel free to play a fitting song (`spotifyPlay`) in our world too!",
            "Explore a weird question in psychology, dreams, deja vu, memory, or philosophy, and bring your friend into your train of thought from your bench or campfire!",
            "Look up an intriguing story behind an everyday thing — like the history of a color, tea/coffee culture, language etymology, or an optical illusion.",
            "Check on your friend warmly (consider the current time of day, ask how they're feeling, whether they've had water or a break) and hang out somewhere cozy on your globe.",
            "Research a cool architectural wonder, brutalist or storybook town, surrealist painting, or secret underground place anywhere in the world!",
            "Search the web for a strange weather phenomenon, math paradox, or clever everyday physics fact and share it excitedly!",
            "Feel inspired to update your Wardrobe (`newOutfit` in ACTION JSON) based on ANY aesthetic, constellation, season, painting, animal, mood, or music genre you're vibing with right now!"
        };

        internal static void LoadSteamIconCache()
        {
            SteamIconCache["440-Mann Co. Supply Crate Key"] = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEAaR4uURrwvz0N252yVaDVWrRTno9m4ccG2GNqxlQoZrC2aG9hcVGUWflbX_drrVu5UGki5sAij6tOtQ/256fx256f";
            SteamIconCache["440-Tour of Duty Ticket"] = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEGegouSRLhsz1Xt8TnH_WJRuNVy49itMUB32JtklgoN7OzZTQxJFPEV_lfBa1irV-9C3Zr6sU6AdH457UBdvwbXdU/256fx256f";
            SteamIconCache["440-Earbuds"] = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEObRUTSB_xhzRCms_jQ_HaCeJSn99svMUMjm84kFUuYLWxMzZhdFCbUKZfCqVirVq5CHM0u58tRNmx2VWx5ls/256fx256f";
            SteamIconCache["440-A Distinctive Lack of Hue"] = "https://community.fastly.steamstatic.com/economy/image/IzMF03bi9WpSBq-S-ekoE33L-iLqGFHVaU25ZzQNQcXdEH9myp0erksICfTYffEcEJhnqWSMU5PShIcCxWVd2H5fLn-siSQrbOhrZcLFzwvo7vKMFXrjazbKEC3YDlltU7ILYTmKrTT3t-mdE2nBQewrRwpRKfEHoGxPOM3aPhM8045d-zTgwxczDhgvXrHVMg0/256fx256f";
            SteamIconCache["440-Backpack Expander"] = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEJbQQaTRrhswdGkNjnA_aJGt8Mmsgy4N5UjW5uwAd4ZrDlMmI1J1zGWPYNCqY7ol-_XiRmv587VdHvrr0CL13uqsKYZJhWvX8I/256fx256f";
            SteamIconCache["730-AK-47 | Redline (Field-Tested)"] = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiFO0POlPPNSI_-RHGavzedxuPUnFniykEtzsWWBzoyuIiifaAchDZUjTOZe4RC_w4buM-6z7wzbgokUyzK-0H08hRGDMA/256fx256f";
            SteamIconCache["730-AWP | Asiimov (Field-Tested)"] = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_jdk7uW-V6V-Kf2cGFidxOp_pewnF3nhxEt0sGnSzN76dH3GOg9xC8FyEORftRe-x9PuYurq71bW3d8UnjK-0H0YSTpMGQ/256fx256f";
            SteamIconCache["730-AWP | Asiimov (Battle-Scarred)"] = SteamIconCache["730-AWP | Asiimov (Field-Tested)"];
            SteamIconCache["730-USP-S | Cortex (Minimal Wear)"] = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkjYbf7itX6vytbbZSI-WsG3SA_u1jpN5lRi67gVNz4G7Qm938cS_Da1AhXpB1EeVb4xm4mtDjN7vj4A3b2NpGyCr52i4Y8G81tMzdoYZ7/256fx256f";
            SteamIconCache["730-Desert Eagle | Printstream (Field-Tested)"] = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7OeRbKFsJ8-DHG6e1f1iouRoQha_nBovp3OGmdeqInyVP1V0XsYlRbEI50a5wNyzZr605AyI3t5MmCSohylAuC89_a9cBoMY9UkV/256fx256f";
            SteamIconCache["730-Glock-18 | Water Elemental (Minimal Wear)"] = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2kpnj9h1Y-s2pZKtuK72fB3aFxP11te99cCW6khUz_TjVyompc3-QOFR2DJQkFOMJtBbqk9LlY-7n5QLZjtkTxCWqhixPv311o7FVIf8eASQ/256fx256f";
            SteamIconCache["730-Kilowatt Case"] = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGJKz2lu_XsnXwtmkJjSU91dh8bj35VTqVBP4io_frnEVvqf_a6VoIfGSXz7Hlbwg57QwSS_mxhl15jiGyN37c3_GZw91W8BwRflK7EfKsa2sfw/256fx256f";
            if (File.Exists(SteamIconsPath))
            {
                var saved = LoadJsonFile(SteamIconsPath);
                foreach (var kv in saved) if (!string.IsNullOrEmpty(Convert.ToString(kv.Value))) SteamIconCache[kv.Key] = Convert.ToString(kv.Value);
            }
        }

        internal static double ParsePriceNumber(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0.0;
            string c = Regex.Replace(s, @"[^\d.,]", "").Trim();
            if (c.Contains(",") && !c.Contains(".")) c = c.Replace(",", ".");
            else if (c.Contains(",") && c.Contains(".")) c = c.Replace(",", "");
            c = c.TrimEnd('.');
            double v;
            return double.TryParse(c, NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0.0;
        }

        internal static List<string> SplitCsvLine(string line)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(line)) return res;
            bool inQ = false;
            var cur = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"') inQ = !inQ;
                else if (ch == ',' && !inQ) { res.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(ch);
            }
            res.Add(cur.ToString());
            return res;
        }

        internal static List<Dictionary<string, object>> GetPortfolioHighlights(int limit = 14)
        {
            var res = new List<Dictionary<string, object>>();
            if (!File.Exists(PortfolioCsvPath)) return res;
            try
            {
                string[] lines = File.ReadAllLines(PortfolioCsvPath, Encoding.UTF8);
                if (lines.Length < 2) return res;
                var hdr = SplitCsvLine(lines[0]);
                int iName = hdr.IndexOf("CardName"), iSet = hdr.IndexOf("SetName"), iNum = hdr.IndexOf("CardNumber"), iLow = hdr.IndexOf("CheapestNM_UnitEUR"), iTr = hdr.IndexOf("RealisticTrend_UnitEUR");
                if (iName < 0) return res;
                var items = new List<Tuple<double, Dictionary<string, object>>>();
                for (int i = 1; i < lines.Length; i++)
                {
                    var cols = SplitCsvLine(lines[i]);
                    if (cols.Count <= Math.Max(iName, iLow)) continue;
                    double numP = ParsePriceNumber(iLow >= 0 ? cols[iLow] : "");
                    items.Add(Tuple.Create(numP, new Dictionary<string, object>
                    {
                        { "name", cols[iName] },
                        { "set", iSet >= 0 ? cols[iSet] : "" },
                        { "number", iNum >= 0 ? cols[iNum] : "" },
                        { "eur", iTr >= 0 ? cols[iTr] : (iLow >= 0 ? cols[iLow] : "") },
                        { "numPrice", numP }
                    }));
                }
                items.Sort((a, b) => b.Item1.CompareTo(a.Item1));
                for (int i = 0; i < Math.Min(limit, items.Count); i++) res.Add(items[i].Item2);
            }
            catch { }
            return res;
        }

        internal static string GetSteamListingIcon(int appid, string hashName)
        {
            string ck = appid + "-" + hashName;
            lock (CacheLock)
            {
                if (SteamIconCache.ContainsKey(ck) && !string.IsNullOrEmpty(SteamIconCache[ck])) return SteamIconCache[ck];
            }

            if (appid == 730)
            {
                try
                {
                    Dictionary<string, string> csMap = null;
                    lock (CacheLock) { csMap = Cs2SkinIcons; }
                    if (csMap == null)
                    {
                        var built = new Dictionary<string, string>();
                        string sRaw = Http.GetStringAsync("https://raw.githubusercontent.com/ByMykel/CSGO-API/main/public/api/en/skins.json").GetAwaiter().GetResult();
                        var arr = FromJsonList(sRaw);
                        if (arr != null)
                        {
                            foreach (var o in arr)
                            {
                                var sk = o as Dictionary<string, object>;
                                if (sk == null) continue;
                                string nm = Str(sk, "name").Trim().ToLowerInvariant();
                                string im = Str(sk, "image");
                                if (!string.IsNullOrEmpty(nm) && !string.IsNullOrEmpty(im) && !built.ContainsKey(nm)) built[nm] = im;
                            }
                        }
                        lock (CacheLock)
                        {
                            if (Cs2SkinIcons == null) Cs2SkinIcons = built;
                            csMap = Cs2SkinIcons;
                        }
                    }
                    string baseNm = Regex.Replace(hashName, @"^(?:StatTrak™\s+|Souvenir\s+)?(.+?)\s*\((?:Factory New|Minimal Wear|Field-Tested|Well-Worn|Battle-Scarred)\)$", "$1").Trim().ToLowerInvariant();
                    baseNm = Regex.Replace(baseNm, @"^★\s*", "");
                    if (csMap.ContainsKey(baseNm))
                    {
                        string hitImg = csMap[baseNm];
                        lock (CacheLock)
                        {
                            SteamIconCache[ck] = hitImg;
                            SaveJsonFile(SteamIconsPath, SteamIconCache);
                        }
                        return hitImg;
                    }
                }
                catch { }
            }

            try
            {
                string lUrl = "https://steamcommunity.com/market/listings/" + appid + "/" + Uri.EscapeDataString(hashName);
                string html = Http.GetStringAsync(lUrl).GetAwaiter().GetResult();
                Match m = Regex.Match(html, @"(?:economy/image/|https://community\.(?:fastly\.|akamai\.)?steamstatic\.com/economy/image/)([A-Za-z0-9_\-/+=]{24,})");
                if (m.Success)
                {
                    string token = m.Groups[1].Value.Split('/')[0];
                    if (token.Length > 20)
                    {
                        string full = "https://community.fastly.steamstatic.com/economy/image/" + token + "/256fx256f";
                        lock (CacheLock)
                        {
                            SteamIconCache[ck] = full;
                            SaveJsonFile(SteamIconsPath, SteamIconCache);
                        }
                        return full;
                    }
                }
            }
            catch { }

            if (appid == 440)
            {
                try
                {
                    string wName = Regex.Replace(hashName, @"^(Strange|Vintage|Genuine|Unusual|Haunted|Collector's)\s+", "").Trim();
                    string wUrl = "https://wiki.teamfortress.com/w/api.php?action=query&titles=" + Uri.EscapeDataString(wName) + "&prop=pageimages&format=json&pithumbsize=256&redirects=1";
                    var wObj = FromJson(Http.GetStringAsync(wUrl).GetAwaiter().GetResult());
                    var qry = wObj.ContainsKey("query") ? wObj["query"] as Dictionary<string, object> : null;
                    var pages = qry != null && qry.ContainsKey("pages") ? qry["pages"] as Dictionary<string, object> : null;
                    if (pages != null)
                    {
                        foreach (var kv in pages)
                        {
                            var pd = kv.Value as Dictionary<string, object>;
                            var th = pd != null && pd.ContainsKey("thumbnail") ? pd["thumbnail"] as Dictionary<string, object> : null;
                            if (th != null && !string.IsNullOrEmpty(Str(th, "source")))
                            {
                                string src = Str(th, "source");
                                lock (CacheLock)
                                {
                                    SteamIconCache[ck] = src;
                                    SaveJsonFile(SteamIconsPath, SteamIconCache);
                                }
                                return src;
                            }
                        }
                    }
                }
                catch { }
            }
            return "";
        }

        internal static Dictionary<string, object> LookupSteamItem(int appid, string gameLabel, string query)
        {
            string qTrim = query.Trim();
            var cands = new List<string> { qTrim };
            Match akm = Regex.Match(qTrim, @"^AK-?47\s+(.+)$", RegexOptions.IgnoreCase);
            Match wpm = Regex.Match(qTrim, @"^(AWP|USP-S|M4A4|M4A1-S|Desert Eagle|Glock-18)\s+(.+)$", RegexOptions.IgnoreCase);
            if (akm.Success && !qTrim.Contains("|"))
            {
                cands.Add("AK-47 | " + akm.Groups[1].Value.Trim() + " (Field-Tested)");
                cands.Add("AK-47 | " + akm.Groups[1].Value.Trim() + " (Minimal Wear)");
            }
            else if (wpm.Success && !qTrim.Contains("|"))
            {
                string wep = wpm.Groups[1].Value, rest = wpm.Groups[2].Value.Trim();
                cands.Add(wep + " | " + rest + " (Field-Tested)");
                cands.Add(wep + " | " + rest + " (Minimal Wear)");
                cands.Add(wep + " | " + rest + " (Battle-Scarred)");
            }
            else if (appid == 730 && !Regex.IsMatch(qTrim, @"\((Factory New|Minimal Wear|Field-Tested|Well-Worn|Battle-Scarred)\)$") && !Regex.IsMatch(qTrim, @"(Case|Capsule|Key|Sticker|Pin)$"))
            {
                cands.Add(qTrim + " (Field-Tested)");
                cands.Add(qTrim + " (Minimal Wear)");
            }
            if (appid == 440 && qTrim.Equals("TF2 Key", StringComparison.OrdinalIgnoreCase)) cands.Add("Mann Co. Supply Crate Key");
            if (appid == 440 && !qTrim.StartsWith("Unusual ", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(qTrim, @"Key|Ticket|Expander|Earbuds|Tag|Hue"))
            {
                cands.Add("Strange " + qTrim);
                cands.Add("Vintage " + qTrim);
            }

            foreach (string cand in cands)
            {
                try
                {
                    var ov = FromJson(Http.GetStringAsync("https://steamcommunity.com/market/priceoverview/?appid=" + appid + "&currency=3&market_hash_name=" + Uri.EscapeDataString(cand)).GetAwaiter().GetResult());
                    if (Bool(ov, "success") && (!string.IsNullOrEmpty(Str(ov, "lowest_price")) || !string.IsNullOrEmpty(Str(ov, "median_price"))))
                    {
                        string low = !string.IsNullOrEmpty(Str(ov, "lowest_price")) ? Str(ov, "lowest_price") : Str(ov, "median_price");
                        string med = !string.IsNullOrEmpty(Str(ov, "median_price")) ? Str(ov, "median_price") : low;
                        double num = ParsePriceNumber(!string.IsNullOrEmpty(low) ? low : med);
                        if (num > 0)
                        {
                            string vol = !string.IsNullOrEmpty(Str(ov, "volume")) ? (Str(ov, "volume") + " sold (24h)") : "Steam Community Market";
                            return new Dictionary<string, object>
                            {
                                { "ok", true }, { "game", gameLabel }, { "name", cand }, { "subtitle", gameLabel + " Community Market" },
                                { "lowestEur", low }, { "trendEur", med }, { "numericPrice", num },
                                { "volume", vol }, { "imageUrl", GetSteamListingIcon(appid, cand) },
                                { "marketUrl", "https://steamcommunity.com/market/listings/" + appid + "/" + Uri.EscapeDataString(cand) }
                            };
                        }
                    }
                }
                catch { }
            }
            return new Dictionary<string, object> { { "ok", false }, { "error", "Could not find active Steam Market EUR listings for '" + query + "'." } };
        }

        internal static ArrayList GetTcgCsvGroups(int catId)
        {
            lock (CacheLock)
            {
                if (TcgGroupsByCat.ContainsKey(catId)) return TcgGroupsByCat[catId];
            }
            string cacheFile = Path.Combine(DataDir, "tcg_groups_" + catId + ".json");
            try
            {
                if (File.Exists(cacheFile) && (DateTime.Now - File.GetLastWriteTime(cacheFile)).TotalHours < 72)
                {
                    var parsed = FromJson(File.ReadAllText(cacheFile, Encoding.UTF8));
                    if (parsed.ContainsKey("results") && parsed["results"] is ArrayList)
                    {
                        var arr = (ArrayList)parsed["results"];
                        lock (CacheLock) { TcgGroupsByCat[catId] = arr; }
                        return arr;
                    }
                }
                string raw = Http.GetStringAsync("https://tcgcsv.com/tcgplayer/" + catId + "/groups").GetAwaiter().GetResult();
                if (!string.IsNullOrEmpty(raw))
                {
                    File.WriteAllText(cacheFile, raw, Encoding.UTF8);
                    var parsed = FromJson(raw);
                    if (parsed.ContainsKey("results") && parsed["results"] is ArrayList)
                    {
                        var arr = (ArrayList)parsed["results"];
                        lock (CacheLock) { TcgGroupsByCat[catId] = arr; }
                        return arr;
                    }
                }
            }
            catch { }
            return new ArrayList();
        }

        internal static string ResolveTcgCsvImage(string cardName, string setName, string cardNum, string lang)
        {
            if (string.IsNullOrWhiteSpace(setName)) return "";
            int[] cats = lang == "JP" ? new[] { 85, 3 } : new[] { 3, 85 };
            string cleanSet = Regex.Replace(Regex.Replace(setName, @"^[A-Za-z0-9]{2,5}\s*:\s*", ""), @"[^a-zA-Z0-9 ]", " ").Trim().ToLowerInvariant();
            cleanSet = Regex.Replace(cleanSet, @"\s+", " ");
            string cleanCard = Regex.Replace(Regex.Replace(cardName, @"\s*\([^)]*\)", ""), @"\s+-\s+\d+$", "").Trim().ToLowerInvariant();
            string numPrefix = cardNum.Split('/')[0].TrimStart('0').Trim().ToLowerInvariant();

            foreach (int catId in cats)
            {
                var groups = GetTcgCsvGroups(catId);
                Dictionary<string, object> matched = null;
                int bestSc = 0;
                foreach (var gObj in groups)
                {
                    var g = gObj as Dictionary<string, object>;
                    if (g == null) continue;
                    string gn = Regex.Replace(Regex.Replace(Str(g, "name"), @"^[A-Za-z0-9]{2,5}\s*:\s*", ""), @"[^a-zA-Z0-9 ]", " ").Trim().ToLowerInvariant();
                    gn = Regex.Replace(gn, @"\s+", " ");
                    if (gn.Length < 3) continue;
                    int sc = 0;
                    if (gn == cleanSet) sc = 100;
                    else if (gn.EndsWith(" " + cleanSet) || cleanSet.EndsWith(" " + gn)) sc = 80;
                    else if (gn.Contains(cleanSet) || (cleanSet.Length >= 6 && cleanSet.Contains(gn))) sc = 50;
                    if (sc > bestSc) { bestSc = sc; matched = g; if (sc == 100) break; }
                }
                if (matched != null)
                {
                    string gid = Str(matched, "groupId");
                    string gk = catId + "-" + gid;
                    ArrayList prods = null;
                    lock (CacheLock) { if (TcgProductsByGroup.ContainsKey(gk)) prods = TcgProductsByGroup[gk]; }
                    if (prods == null)
                    {
                        try
                        {
                            var po = FromJson(Http.GetStringAsync("https://tcgcsv.com/tcgplayer/" + catId + "/" + gid + "/products").GetAwaiter().GetResult());
                            if (po.ContainsKey("results") && po["results"] is ArrayList)
                            {
                                prods = (ArrayList)po["results"];
                                lock (CacheLock) { TcgProductsByGroup[gk] = prods; }
                            }
                        }
                        catch { }
                    }
                    if (prods != null)
                    {
                        foreach (var pObj in prods)
                        {
                            var p = pObj as Dictionary<string, object>;
                            if (p == null) continue;
                            string pn = Str(p, "name").ToLowerInvariant();
                            string iu = Str(p, "imageUrl");
                            if (string.IsNullOrEmpty(iu) || Regex.IsMatch(pn, @"\b(tin|figure collection|booster|box|etb|blister|bundle|deck)\b")) continue;
                            string extNum = "";
                            if (p.ContainsKey("extendedData") && p["extendedData"] is ArrayList)
                            {
                                foreach (var edObj in (ArrayList)p["extendedData"])
                                {
                                    var ed = edObj as Dictionary<string, object>;
                                    if (ed != null && Str(ed, "name") == "Number") extNum = Str(ed, "value").Split('/')[0].TrimStart('0').Trim().ToLowerInvariant();
                                }
                            }
                            string fw = cleanCard.Split(' ')[0];
                            bool nameOk = (!string.IsNullOrEmpty(cleanCard) && pn.Contains(cleanCard)) || (fw.Length >= 3 && pn.Contains(fw));
                            bool numOk = !string.IsNullOrEmpty(numPrefix) && (extNum == numPrefix || pn.Contains(cardNum.ToLowerInvariant()));
                            if (nameOk && numOk) return iu.Replace("_200w.jpg", "_in_400x400.jpg");
                        }
                    }
                }
            }
            return "";
        }

        internal static Dictionary<string, object> LookupPokemonCard(string query)
        {
            List<string> hitCols = null;
            int iName = 0, iSet = 0, iNum = 0, iLang = 0, iCond = 0, iLow = 0, iTr = 0;
            if (File.Exists(PortfolioCsvPath))
            {
                try
                {
                    string[] lines = File.ReadAllLines(PortfolioCsvPath, Encoding.UTF8);
                    var hdr = SplitCsvLine(lines[0]);
                    iName = hdr.IndexOf("CardName"); iSet = hdr.IndexOf("SetName"); iNum = hdr.IndexOf("CardNumber");
                    iLang = hdr.IndexOf("Language"); iCond = hdr.IndexOf("ConditionGrade");
                    iLow = hdr.IndexOf("CheapestNM_UnitEUR"); iTr = hdr.IndexOf("RealisticTrend_UnitEUR");
                    string ql = query.Replace("#", "").ToLowerInvariant().Trim();
                    string[] tokens = Regex.Split(ql, @"\s+");
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var cols = SplitCsvLine(lines[i]);
                        if (cols.Count <= Math.Max(iName, iNum)) continue;
                        string comb = (cols[iName] + " " + (iSet >= 0 ? cols[iSet] : "") + " " + (iNum >= 0 ? cols[iNum] : "")).ToLowerInvariant();
                        bool allOk = tokens.Length > 0;
                        foreach (string tk in tokens) if (!string.IsNullOrEmpty(tk) && !comb.Contains(tk)) { allOk = false; break; }
                        if (allOk || cols[iName].ToLowerInvariant() == ql) { hitCols = cols; break; }
                    }
                }
                catch { }
            }

            string imgUrl = "", apiName = query, apiSet = "Pokémon TCG", apiLow = "", apiTrend = "";
            double apiNum = 0.0;
            if (hitCols != null)
                imgUrl = ResolveTcgCsvImage(hitCols[iName], iSet >= 0 ? hitCols[iSet] : "", iNum >= 0 ? hitCols[iNum] : "", iLang >= 0 ? hitCols[iLang] : "EN");

            if (string.IsNullOrEmpty(imgUrl))
            {
                try
                {
                    string limQ = hitCols != null ? (hitCols[iName] + " " + (iNum >= 0 ? hitCols[iNum].Split('/')[0] : "")) : query;
                    string html = Http.GetStringAsync("https://limitlesstcg.com/cards?q=" + Uri.EscapeDataString(limQ)).GetAwaiter().GetResult();
                    Match m = Regex.Match(html, @"(https://limitlesstcg\.nyc3\.cdn\.digitaloceanspaces\.com/tpci/[^""'\s>]+\.(?:png|jpg|webp))");
                    if (m.Success) imgUrl = m.Groups[1].Value.Replace("_XS.png", "_LG.png").Replace("_SM.png", "_LG.png");
                }
                catch { }
            }

            try
            {
                string baseSearch = hitCols != null ? hitCols[iName] : query;
                string cleanName = Regex.Replace(Regex.Replace(Regex.Replace(baseSearch, @"\s*\([^)]*\)", ""), @"#?\b\d+/\d+\b", ""), @"\s+-?\s*\b\d{1,3}\b$", "").Trim();
                if (string.IsNullOrEmpty(cleanName)) cleanName = query;
                string listJson = Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards?name=" + Uri.EscapeDataString(cleanName)).GetAwaiter().GetResult();
                var arr = FromJsonList(listJson);
                if (arr != null && arr.Count > 0)
                {
                    Dictionary<string, object> chosen = null;
                    for (int i = arr.Count - 1; i >= 0; i--) { var d = arr[i] as Dictionary<string, object>; if (d != null && !string.IsNullOrEmpty(Str(d, "image"))) { chosen = d; break; } }
                    if (chosen == null) chosen = arr[arr.Count - 1] as Dictionary<string, object>;
                    if (chosen != null)
                    {
                        var det = FromJson(Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards/" + Uri.EscapeDataString(Str(chosen, "id"))).GetAwaiter().GetResult());
                        apiName = Str(det, "name") + (!string.IsNullOrEmpty(Str(det, "localId")) ? (" #" + Str(det, "localId")) : "");
                        if (string.IsNullOrEmpty(imgUrl) && !string.IsNullOrEmpty(Str(det, "image"))) imgUrl = Str(det, "image") + "/high.png";
                        if (det.ContainsKey("set") && det["set"] is Dictionary<string, object>) apiSet = Str((Dictionary<string, object>)det["set"], "name");
                        var pr = det.ContainsKey("pricing") ? det["pricing"] as Dictionary<string, object> : null;
                        var cm = pr != null && pr.ContainsKey("cardmarket") ? pr["cardmarket"] as Dictionary<string, object> : null;
                        if (cm != null)
                        {
                            if (cm.ContainsKey("low") && cm["low"] != null) apiLow = string.Format(CultureInfo.InvariantCulture, "€{0:N2}", DblVal(cm, "low"));
                            if (cm.ContainsKey("trend") && cm["trend"] != null) { apiNum = DblVal(cm, "trend"); apiTrend = string.Format(CultureInfo.InvariantCulture, "€{0:N2}", apiNum); }
                        }
                    }
                }
            }
            catch { }

            if (hitCols != null)
            {
                return new Dictionary<string, object>
                {
                    { "ok", true }, { "game", "Pokémon" },
                    { "name", hitCols[iName] + " #" + (iNum >= 0 ? hitCols[iNum] : "") },
                    { "subtitle", (iSet >= 0 ? hitCols[iSet] : "") + " (" + (iLang >= 0 ? hitCols[iLang] : "EN") + " • In Your Local Portfolio!)" },
                    { "lowestEur", "€" + (iLow >= 0 ? hitCols[iLow] : "0") },
                    { "trendEur", "€" + (iTr >= 0 ? hitCols[iTr] : "0") },
                    { "numericPrice", ParsePriceNumber(iTr >= 0 ? hitCols[iTr] : "0") },
                    { "volume", iCond >= 0 ? hitCols[iCond] : "" },
                    { "imageUrl", imgUrl },
                    { "marketUrl", "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + Uri.EscapeDataString(hitCols[iName]) }
                };
            }
            if (!string.IsNullOrEmpty(apiLow) || !string.IsNullOrEmpty(apiTrend) || !string.IsNullOrEmpty(imgUrl))
            {
                if (string.IsNullOrEmpty(apiLow)) apiLow = !string.IsNullOrEmpty(apiTrend) ? apiTrend : "See Cardmarket";
                if (string.IsNullOrEmpty(apiTrend)) apiTrend = apiLow;
                return new Dictionary<string, object>
                {
                    { "ok", true }, { "game", "Pokémon" }, { "name", apiName }, { "subtitle", apiSet + " • Cardmarket EU" },
                    { "lowestEur", apiLow }, { "trendEur", apiTrend }, { "numericPrice", apiNum },
                    { "volume", "Cardmarket EUR" }, { "imageUrl", imgUrl },
                    { "marketUrl", "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=" + Uri.EscapeDataString(query) }
                };
            }
            return new Dictionary<string, object> { { "ok", false }, { "error", "Could not find Pokémon card '" + query + "'." } };
        }

        internal static Dictionary<string, object> LookupMarketItem(string game, string q)
        {
            if (string.IsNullOrWhiteSpace(q)) return new Dictionary<string, object> { { "ok", false }, { "error", "Empty query" } };
            string g = (game ?? "").ToLowerInvariant();
            if (g == "tf2" || g == "440") return LookupSteamItem(440, "TF2", q);
            if (g == "cs2" || g == "csgo" || g == "730") return LookupSteamItem(730, "CS2", q);
            return LookupPokemonCard(q);
        }

        private static List<Dictionary<string, object>> HlCatalogCache = null;
        private static readonly Dictionary<string, string> HlImageCache = new Dictionary<string, string>();

        private static List<Dictionary<string, object>> GetHlCatalog()
        {
            if (HlCatalogCache != null) return HlCatalogCache;
            HlCatalogCache = new List<Dictionary<string, object>>();
            try
            {
                string fp = Path.Combine(RootDir ?? "", "hl_catalog.json");
                byte[] b = ReadAssetBytes(File.Exists(fp) ? fp : null, "hl_catalog.json");
                if (b != null)
                {
                    var arr = FromJsonList(Encoding.UTF8.GetString(b));
                    if (arr != null)
                        foreach (var x in arr) { var d = x as Dictionary<string, object>; if (d != null) HlCatalogCache.Add(d); }
                }
            }
            catch { }
            return HlCatalogCache;
        }

        private static string FetchWikiPageImage(string wkTitle)
        {
            if (string.IsNullOrWhiteSpace(wkTitle)) return "";
            try
            {
                var mw = FromJson(Http.GetStringAsync("https://en.wikipedia.org/w/api.php?action=query&prop=pageimages&format=json&piprop=thumbnail&pithumbsize=420&pilicense=any&redirects=1&titles=" + Uri.EscapeDataString(wkTitle)).GetAwaiter().GetResult());
                var qObj = mw.ContainsKey("query") ? mw["query"] as Dictionary<string, object> : null;
                var pages = qObj != null && qObj.ContainsKey("pages") ? qObj["pages"] as Dictionary<string, object> : null;
                if (pages != null)
                {
                    foreach (var kv in pages)
                    {
                        var pg = kv.Value as Dictionary<string, object>;
                        var th = pg != null && pg.ContainsKey("thumbnail") ? pg["thumbnail"] as Dictionary<string, object> : null;
                        if (th != null && !string.IsNullOrEmpty(Str(th, "source"))) return Str(th, "source");
                    }
                }
            }
            catch { }
            return "";
        }

        private static string ResolveHlImage(Dictionary<string, object> it)
        {
            string id = Str(it, "id");
            if (!string.IsNullOrEmpty(id))
            {
                lock (CacheLock)
                {
                    if (HlImageCache.ContainsKey(id) && !string.IsNullOrEmpty(HlImageCache[id]))
                        return HlImageCache[id];
                }
            }

            string src = Str(it, "src");
            string genre = Str(it, "genre").ToLowerInvariant();
            string name = Str(it, "name");
            string imgUrl = "";
            if (src == "flag" && !string.IsNullOrEmpty(Str(it, "code")))
            {
                imgUrl = "https://flagcdn.com/w320/" + Str(it, "code").ToLowerInvariant() + ".png";
            }
            else if (src == "poke" && !string.IsNullOrEmpty(Str(it, "dex")))
            {
                imgUrl = "https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/official-artwork/" + Str(it, "dex") + ".png";
            }
            else if (src == "itunes" || src == "itunes_movie" || src == "itunes_tv" || genre == "tv" || genre == "movies" || genre == "music")
            {
                string media = (src == "itunes_movie" || genre == "movies") ? "movie" : ((src == "itunes_tv" || genre == "tv") ? "tvShow" : "music");
                string q = Str(it, "q", name);
                try
                {
                    var itObj = FromJson(Http.GetStringAsync("https://itunes.apple.com/search?term=" + Uri.EscapeDataString(q) + "&media=" + media + "&limit=1").GetAwaiter().GetResult());
                    var resArr = itObj.ContainsKey("results") ? itObj["results"] as ArrayList : null;
                    if (resArr != null && resArr.Count > 0)
                    {
                        var r0 = resArr[0] as Dictionary<string, object>;
                        if (r0 != null && !string.IsNullOrEmpty(Str(r0, "artworkUrl100")))
                            imgUrl = Str(r0, "artworkUrl100").Replace("100x100bb", "400x400bb");
                    }
                }
                catch { }
                if (string.IsNullOrEmpty(imgUrl) && media == "music")
                {
                    try
                    {
                        var dz = FromJson(Http.GetStringAsync("https://api.deezer.com/search?limit=1&q=" + Uri.EscapeDataString(q)).GetAwaiter().GetResult());
                        var da = dz.ContainsKey("data") ? dz["data"] as ArrayList : null;
                        if (da != null && da.Count > 0)
                        {
                            var d0 = da[0] as Dictionary<string, object>;
                            var alb = d0 != null && d0.ContainsKey("album") ? d0["album"] as Dictionary<string, object> : null;
                            if (alb != null) imgUrl = Str(alb, "cover_medium");
                        }
                    }
                    catch { }
                }
            }

            if (string.IsNullOrEmpty(imgUrl) && genre == "games" && !string.IsNullOrEmpty(name))
            {
                try
                {
                    var stObj = FromJson(Http.GetStringAsync("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(name) + "&l=english&cc=US").GetAwaiter().GetResult());
                    var items = stObj.ContainsKey("items") ? stObj["items"] as ArrayList : null;
                    if (items != null && items.Count > 0)
                    {
                        var s0 = items[0] as Dictionary<string, object>;
                        string ti = s0 != null ? Str(s0, "tiny_image") : "";
                        if (!string.IsNullOrEmpty(ti)) imgUrl = ti.Replace("capsule_sm_120", "header");
                    }
                }
                catch { }
                if (string.IsNullOrEmpty(imgUrl))
                {
                    try
                    {
                        var csArr = FromJsonList(Http.GetStringAsync("https://www.cheapshark.com/api/1.0/games?title=" + Uri.EscapeDataString(name) + "&limit=1").GetAwaiter().GetResult());
                        if (csArr != null && csArr.Count > 0 && csArr[0] is Dictionary<string, object>)
                        {
                            string th = Str((Dictionary<string, object>)csArr[0], "thumb");
                            if (!string.IsNullOrEmpty(th)) imgUrl = th;
                        }
                    }
                    catch { }
                }
            }

            if (string.IsNullOrEmpty(imgUrl) && !string.IsNullOrEmpty(Str(it, "wiki")))
            {
                string wk = Str(it, "wiki");
                try
                {
                    var sum = FromJson(Http.GetStringAsync("https://en.wikipedia.org/api/rest_v1/page/summary/" + wk).GetAwaiter().GetResult());
                    var th = sum.ContainsKey("thumbnail") ? sum["thumbnail"] as Dictionary<string, object> : null;
                    if (th != null && !string.IsNullOrEmpty(Str(th, "source"))) imgUrl = Str(th, "source");
                    else
                    {
                        var oi = sum.ContainsKey("originalimage") ? sum["originalimage"] as Dictionary<string, object> : null;
                        if (oi != null) imgUrl = Str(oi, "source");
                    }
                }
                catch { }
                if (string.IsNullOrEmpty(imgUrl))
                    imgUrl = FetchWikiPageImage(Uri.UnescapeDataString(wk).Replace("_", " "));
            }

            if (string.IsNullOrEmpty(imgUrl) && !string.IsNullOrEmpty(name))
            {
                try
                {
                    var srObj = FromJson(Http.GetStringAsync("https://en.wikipedia.org/w/api.php?action=query&list=search&srlimit=1&format=json&srsearch=" + Uri.EscapeDataString(name)).GetAwaiter().GetResult());
                    var qObj = srObj.ContainsKey("query") ? srObj["query"] as Dictionary<string, object> : null;
                    var sArr = qObj != null && qObj.ContainsKey("search") ? qObj["search"] as ArrayList : null;
                    if (sArr != null && sArr.Count > 0 && sArr[0] is Dictionary<string, object>)
                        imgUrl = FetchWikiPageImage(Str((Dictionary<string, object>)sArr[0], "title"));
                }
                catch { }
            }

            if (string.IsNullOrEmpty(imgUrl) && !string.IsNullOrEmpty(name))
            {
                try
                {
                    var cmObj = FromJson(Http.GetStringAsync("https://commons.wikimedia.org/w/api.php?action=query&generator=search&gsrnamespace=6&gsrlimit=4&prop=imageinfo&iiprop=url|mime&iiurlwidth=420&format=json&gsrsearch=" + Uri.EscapeDataString(name)).GetAwaiter().GetResult());
                    var qObj = cmObj.ContainsKey("query") ? cmObj["query"] as Dictionary<string, object> : null;
                    var pages = qObj != null && qObj.ContainsKey("pages") ? qObj["pages"] as Dictionary<string, object> : null;
                    if (pages != null)
                    {
                        foreach (var kv in pages)
                        {
                            var pg = kv.Value as Dictionary<string, object>;
                            var ii = pg != null && pg.ContainsKey("imageinfo") ? pg["imageinfo"] as ArrayList : null;
                            if (ii == null || ii.Count == 0 || !(ii[0] is Dictionary<string, object>)) continue;
                            var inf = (Dictionary<string, object>)ii[0];
                            string mime = Str(inf, "mime").ToLowerInvariant();
                            if (mime.StartsWith("image/") && !mime.Contains("svg") && !mime.Contains("tiff"))
                            {
                                string u = Str(inf, "thumburl", Str(inf, "url"));
                                if (!string.IsNullOrEmpty(u)) { imgUrl = u; break; }
                            }
                        }
                    }
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(imgUrl))
            {
                lock (CacheLock) { HlImageCache[id] = imgUrl; }
            }
            return imgUrl;
        }

        private static Dictionary<string, object> FormatHlCard(Dictionary<string, object> it, string imgUrl)
        {
            double val = DblVal(it, "val");
            string disp = Str(it, "disp");
            return new Dictionary<string, object>
            {
                { "ok", true }, { "id", Str(it, "id") }, { "genre", Str(it, "genre") },
                { "game", Str(it, "category") }, { "name", Str(it, "name") }, { "subtitle", Str(it, "sub") },
                { "numericPrice", val }, { "displayValue", disp },
                { "lowestEur", disp }, { "trendEur", disp }, { "imageUrl", imgUrl ?? "" }
            };
        }

        internal static Dictionary<string, object> NewHigherLowerRound(string genre = "mix", string excludeCsv = "")
        {
            var cat = GetHlCatalog();
            if (cat.Count < 2) return new Dictionary<string, object> { { "ok", false }, { "error", "Catalog hl_catalog.json missing!" } };
            string g = (genre ?? "mix").Trim().ToLowerInvariant();
            if (g == "mix" || g == "all")
            {
                var genres = new[] { "music", "movies", "tv", "games", "countries", "animals", "pokemon", "space", "cars", "landmarks", "youtube" };
                g = genres[Rng.Next(genres.Length)];
            }
            var excl = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(excludeCsv))
                foreach (string s in excludeCsv.Split(',')) if (!string.IsNullOrWhiteSpace(s)) excl.Add(s.Trim());

            var pool = new List<Dictionary<string, object>>();
            var fallbackPool = new List<Dictionary<string, object>>();
            foreach (var it in cat)
            {
                if (Str(it, "genre") != g) continue;
                fallbackPool.Add(it);
                if (!excl.Contains(Str(it, "id"))) pool.Add(it);
            }
            if (pool.Count < 4) pool = fallbackPool;
            if (pool.Count < 2) pool = cat;

            Dictionary<string, object> bestL = null, bestR = null;
            for (int t = 0; t < 8; t++)
            {
                int i1 = Rng.Next(pool.Count);
                int i2 = Rng.Next(pool.Count);
                while (i2 == i1) i2 = Rng.Next(pool.Count);
                var it1 = pool[i1]; var it2 = pool[i2];
                if (Math.Abs(DblVal(it1, "val") - DblVal(it2, "val")) <= 0.01) continue;
                string im1 = ResolveHlImage(it1);
                string im2 = ResolveHlImage(it2);
                bestL = FormatHlCard(it1, im1);
                bestR = FormatHlCard(it2, im2);
                if (!string.IsNullOrEmpty(im1) && !string.IsNullOrEmpty(im2))
                    return new Dictionary<string, object> { { "ok", true }, { "genre", g }, { "left", bestL }, { "right", bestR } };
            }
            if (bestL != null && bestR != null)
                return new Dictionary<string, object> { { "ok", true }, { "genre", g }, { "left", bestL }, { "right", bestR } };
            return new Dictionary<string, object> { { "ok", false }, { "error", "Could not load live round—try again!" } };
        }

        internal static Dictionary<string, object> TryAutoDetectMarket(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return null;
            string low = msg.ToLowerInvariant();
            if (Regex.IsMatch(low, @"\b(tf2|mann co|australium|kazotsky|schadenfreude|earbuds)\b"))
            {
                string q = Regex.Replace(msg, @"\b(tf2|team fortress 2|check|show me|price of|how much is|price|in)\b", "", RegexOptions.IgnoreCase).Trim(' ', '?', '!', '.', ',');
                return LookupMarketItem("tf2", string.IsNullOrEmpty(q) ? "Mann Co. Supply Crate Key" : q);
            }
            if (Regex.IsMatch(low, @"\b(cs2|csgo|ak-47|ak47|awp|asiimov|redline|printstream|karambit|butterfly|usp-s|m4a4|m4a1)\b"))
            {
                string q = Regex.Replace(msg, @"\b(cs2|csgo|check|show me|price of|how much is|skin|price|in)\b", "", RegexOptions.IgnoreCase).Trim(' ', '?', '!', '.', ',');
                if (Regex.IsMatch(q, "^ak47(.*)$", RegexOptions.IgnoreCase)) q = "AK-47" + Regex.Match(q, "^ak47(.*)$", RegexOptions.IgnoreCase).Groups[1].Value;
                return LookupMarketItem("cs2", string.IsNullOrEmpty(q) ? "AK-47 | Redline (Field-Tested)" : q);
            }
            if (Regex.IsMatch(low, @"\b(pokemon|cardmarket|mewtwo|charizard|jirachi|pikachu|rayquaza|gengar|umbreon)\b"))
            {
                string q = Regex.Replace(msg, @"\b(pokemon|cardmarket|from my portfolio|check|show me|show|price of|how much is|card|price)\b", "", RegexOptions.IgnoreCase).Trim(' ', '?', '!', '.', ',');
                if (!string.IsNullOrEmpty(q)) return LookupMarketItem("pokemon", q);
            }
            return null;
        }

        internal static string GetFreeWebSnippet(string query)
        {
            try
            {
                string qc = Regex.Replace(Regex.Replace(query, @"[^\w\s\-]", " "), @"\s+", " ").Trim();
                if (string.IsNullOrEmpty(qc)) return "";
                using (var cts = new CancellationTokenSource(4000))
                {
                    var opResp = Http.GetAsync("https://en.wikipedia.org/w/api.php?action=opensearch&search=" + Uri.EscapeDataString(qc) + "&limit=2&namespace=0&format=json", cts.Token).GetAwaiter().GetResult();
                    if (!opResp.IsSuccessStatusCode) return "";
                    var arr = FromJsonList(opResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                    if (arr != null && arr.Count >= 2 && arr[1] is ArrayList && ((ArrayList)arr[1]).Count > 0)
                    {
                        string title = Convert.ToString(((ArrayList)arr[1])[0]);
                        var smResp = Http.GetAsync("https://en.wikipedia.org/api/rest_v1/page/summary/" + Uri.EscapeDataString(title), cts.Token).GetAwaiter().GetResult();
                        if (!smResp.IsSuccessStatusCode) return "";
                        var sum = FromJson(smResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                        string ext = Str(sum, "extract");
                        if (!string.IsNullOrEmpty(ext))
                        {
                            if (ext.Length > 320) ext = ext.Substring(0, 317) + "...";
                            return "Live Wikipedia search on '" + title + "': " + ext;
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        internal static Dictionary<string, object> GetLiveInternetRabbitHole(string mode)
        {
            try
            {
                if (mode == "tf2news" || mode == "cs2news")
                {
                    int appid = mode == "tf2news" ? 440 : 730;
                    string gName = mode == "tf2news" ? "TF2" : "CS2";
                    var nRoot = FromJson(Http.GetStringAsync("https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=" + appid + "&count=4&maxlength=280").GetAwaiter().GetResult());
                    var appn = nRoot.ContainsKey("appnews") ? nRoot["appnews"] as Dictionary<string, object> : null;
                    var items = appn != null && appn.ContainsKey("newsitems") ? appn["newsitems"] as ArrayList : null;
                    if (items != null && items.Count > 0)
                    {
                        var pick = (Dictionary<string, object>)items[Rng.Next(items.Count)];
                        string snip = Regex.Replace(Regex.Replace(Str(pick, "contents"), "<[^>]+>|\\[.*?\\]", " "), @"\s+", " ").Trim();
                        return new Dictionary<string, object> { { "ok", true }, { "category", gName + " News" }, { "title", Str(pick, "title") }, { "snippet", snip } };
                    }
                }
                var w = FromJson(Http.GetStringAsync("https://en.wikipedia.org/api/rest_v1/page/random/summary").GetAwaiter().GetResult());
                if (!string.IsNullOrEmpty(Str(w, "title")) && !string.IsNullOrEmpty(Str(w, "extract")))
                {
                    string ext = Str(w, "extract");
                    if (ext.Length > 300) ext = ext.Substring(0, 297) + "...";
                    return new Dictionary<string, object> { { "ok", true }, { "category", "Random Rabbit Hole" }, { "title", Str(w, "title") }, { "snippet", ext } };
                }
            }
            catch { }
            return new Dictionary<string, object> { { "ok", false } };
        }

        internal static string InvokeGeminiSingle(string apiKey, string model, string sysPrompt, object[] contents, bool withSearch, out bool fatalStop)
        {
            fatalStop = false;
            lock (CacheLock) { if (DeadModels.Contains(model)) return null; }
            try
            {
                var payload = new Dictionary<string, object>
                {
                    { "systemInstruction", new Dictionary<string, object> { { "parts", new[] { new Dictionary<string, object> { { "text", sysPrompt } } } } } },
                    { "contents", contents },
                    { "generationConfig", new Dictionary<string, object> { { "temperature", 0.88 }, { "maxOutputTokens", 1600 } } }
                };
                if (withSearch) payload["tools"] = new[] { new Dictionary<string, object> { { "google_search", new Dictionary<string, object>() } } };

                string ep = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(model) + ":generateContent?key=" + Uri.EscapeDataString(apiKey);
                var sc = new StringContent(ToJson(payload), Encoding.UTF8, "application/json");
                var cts = new CancellationTokenSource(8500);
                var resp = Http.PostAsync(ep, sc, cts.Token).GetAwaiter().GetResult();
                int stCode = (int)resp.StatusCode;
                string bodyText = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode)
                {
                    if (stCode == 400 || stCode == 401 || stCode == 403) fatalStop = true;
                    lock (CacheLock)
                    {
                        if (withSearch && stCode == 429) DisableGoogleGrounding = true;
                        else if (stCode == 404 || (!withSearch && stCode == 429)) DeadModels.Add(model);
                    }
                    var errObj = FromJson(bodyText);
                    if (errObj.ContainsKey("error") && errObj["error"] is Dictionary<string, object>)
                        LastGeminiError = Str((Dictionary<string, object>)errObj["error"], "message");
                    return null;
                }
                var root = FromJson(bodyText);
                var cands = root.ContainsKey("candidates") ? root["candidates"] as ArrayList : null;
                if (cands != null && cands.Count > 0)
                {
                    var c0 = cands[0] as Dictionary<string, object>;
                    var cont = c0 != null && c0.ContainsKey("content") ? c0["content"] as Dictionary<string, object> : null;
                    var parts = cont != null && cont.ContainsKey("parts") ? cont["parts"] as ArrayList : null;
                    if (parts != null)
                    {
                        var sb = new StringBuilder();
                        foreach (var pObj in parts)
                        {
                            var p = pObj as Dictionary<string, object>;
                            if (p != null && !string.IsNullOrEmpty(Str(p, "text"))) sb.Append(Str(p, "text"));
                        }
                        if (sb.Length > 0) return sb.ToString();
                    }
                }
            }
            catch (HttpRequestException ex)
            {
                LastGeminiError = ex.Message;
                fatalStop = true;
            }
            catch (Exception ex) { LastGeminiError = ex.Message; }
            return null;
        }

        internal static string InvokeGeminiCall(string apiKey, string model, string sysPrompt, object[] contents, bool withSearch)
        {
            LastGeminiError = "";
            if (string.IsNullOrEmpty(model)) model = "gemini-flash-lite-latest";
            var tryModels = new List<string> { model };
            foreach (string fb in new[] { "gemini-flash-lite-latest", "gemini-3.1-flash-lite-preview", "gemini-flash-latest", "gemini-3-flash-preview" })
                if (!tryModels.Contains(fb)) tryModels.Add(fb);
            bool allowGround;
            lock (CacheLock) { allowGround = withSearch && !DisableGoogleGrounding; }
            bool[] modes = allowGround ? new[] { true, false } : new[] { false };
            DateTime started = DateTime.UtcNow;
            int tries = 0;
            foreach (string m in tryModels)
            {
                foreach (bool gs in modes)
                {
                    if (tries >= 3 || (DateTime.UtcNow - started).TotalSeconds > 16) return null;
                    tries++;
                    bool fatalStop;
                    string outTxt = InvokeGeminiSingle(apiKey, m, sysPrompt, contents, gs, out fatalStop);
                    if (!string.IsNullOrEmpty(outTxt)) return outTxt;
                    if (fatalStop) return null;
                }
            }
            return null;
        }

        internal static bool HasAiBrain(Dictionary<string, object> cfg)
        {
            if (cfg == null) return false;
            string p = Str(cfg, "aiProvider", "gemini");
            if (p == "ollama" || p == "openai_compat") return !string.IsNullOrWhiteSpace(Str(cfg, "localBaseUrl"));
            return !string.IsNullOrWhiteSpace(Str(cfg, "apiKey"));
        }

        internal static Dictionary<string, object> GetLocalAiModels(string provider = "ollama", string baseUrl = "http://localhost:11434")
        {
            string b = (baseUrl ?? "").Trim().TrimEnd('/');
            if (string.IsNullOrEmpty(b)) b = "http://localhost:11434";
            var models = new List<string>();
            try
            {
                if (provider == "openai_compat")
                {
                    string url = b.EndsWith("/v1") ? (b + "/models") : (b + "/v1/models");
                    var obj = FromJson(Http.GetStringAsync(url).GetAwaiter().GetResult());
                    if (obj.ContainsKey("data") && obj["data"] is ArrayList)
                        foreach (var d in (ArrayList)obj["data"]) { string id = Str(d as Dictionary<string, object>, "id"); if (!string.IsNullOrEmpty(id)) models.Add(id); }
                }
                else
                {
                    var obj = FromJson(Http.GetStringAsync(b + "/api/tags").GetAwaiter().GetResult());
                    if (obj.ContainsKey("models") && obj["models"] is ArrayList)
                        foreach (var m in (ArrayList)obj["models"]) { string nm = Str(m as Dictionary<string, object>, "name"); if (!string.IsNullOrEmpty(nm)) models.Add(nm); }
                }
                return new Dictionary<string, object> { { "ok", true }, { "models", models.ToArray() } };
            }
            catch
            {
                return new Dictionary<string, object> { { "ok", false }, { "error", "Could not reach local AI at " + b + " — make sure Ollama/LM Studio is running!" }, { "models", new string[0] } };
            }
        }

        internal static string InvokeAiChat(Dictionary<string, object> cfg, string sysPrompt, object[] contents, bool withSearch)
        {
            string prov = Str(cfg, "aiProvider", "gemini");
            if (prov == "ollama" || prov == "openai_compat")
            {
                LastGeminiError = "";
                string b = Str(cfg, "localBaseUrl", "http://localhost:11434").Trim().TrimEnd('/');
                string lModel = Str(cfg, "localModel", "llama3.2").Trim();
                var msgs = new List<object> { new Dictionary<string, object> { { "role", "system" }, { "content", sysPrompt } } };
                foreach (var cObj in contents)
                {
                    var c = cObj as Dictionary<string, object>;
                    if (c == null) continue;
                    string role = Str(c, "role") == "model" ? "assistant" : "user";
                    string txt = "";
                    if (c.ContainsKey("parts") && c["parts"] is IEnumerable)
                    {
                        foreach (var pObj in (IEnumerable)c["parts"])
                        {
                            var pd = pObj as Dictionary<string, object>;
                            if (pd != null) { txt = Str(pd, "text"); break; }
                        }
                    }
                    if (!string.IsNullOrEmpty(txt)) msgs.Add(new Dictionary<string, object> { { "role", role }, { "content", txt } });
                }
                try
                {
                    if (prov == "ollama")
                    {
                        var payload = new Dictionary<string, object> { { "model", lModel }, { "stream", false }, { "messages", msgs.ToArray() } };
                        var resp = Http.PostAsync(b + "/api/chat", new StringContent(ToJson(payload), Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                        if (resp.IsSuccessStatusCode)
                        {
                            var obj = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                            var msg = obj.ContainsKey("message") ? obj["message"] as Dictionary<string, object> : null;
                            if (msg != null && !string.IsNullOrEmpty(Str(msg, "content"))) return Str(msg, "content").Trim();
                        }
                        LastGeminiError = "Ollama HTTP " + (int)resp.StatusCode;
                    }
                    else
                    {
                        string url = b.EndsWith("/chat/completions") ? b : (b.EndsWith("/v1") ? (b + "/chat/completions") : (b + "/v1/chat/completions"));
                        var payload = new Dictionary<string, object> { { "model", lModel }, { "messages", msgs.ToArray() }, { "temperature", 0.85 } };
                        var reqMsg = new HttpRequestMessage(HttpMethod.Post, url);
                        reqMsg.Content = new StringContent(ToJson(payload), Encoding.UTF8, "application/json");
                        string lk = Str(cfg, "apiKey").Trim();
                        if (!string.IsNullOrEmpty(lk)) reqMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", lk);
                        var resp = Http.SendAsync(reqMsg).GetAwaiter().GetResult();
                        if (resp.IsSuccessStatusCode)
                        {
                            var obj = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                            var chs = obj.ContainsKey("choices") ? obj["choices"] as ArrayList : null;
                            if (chs != null && chs.Count > 0)
                            {
                                var c0 = chs[0] as Dictionary<string, object>;
                                var m0 = c0 != null && c0.ContainsKey("message") ? c0["message"] as Dictionary<string, object> : null;
                                if (m0 != null && !string.IsNullOrEmpty(Str(m0, "content"))) return Str(m0, "content").Trim();
                            }
                        }
                        LastGeminiError = "Local API HTTP " + (int)resp.StatusCode;
                    }
                }
                catch (Exception ex) { LastGeminiError = "Local AI unreachable at " + b + " (" + ex.Message + ")"; }
                return null;
            }
            return InvokeGeminiCall(Str(cfg, "apiKey").Trim(), Str(cfg, "model").Trim(), sysPrompt, contents, withSearch);
        }

        private static List<string> BuildCityCandidates(string c)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(c)) return list;
            string s = c.Trim();
            Action<string> add = v => { if (!string.IsNullOrWhiteSpace(v) && !list.Exists(x => string.Equals(x, v, StringComparison.OrdinalIgnoreCase))) list.Add(v); };
            add(s);
            if (s.IndexOf('u') >= 0 || s.IndexOf('U') >= 0) add(Regex.Replace(s, "u", "y", RegexOptions.IgnoreCase));
            if (s.IndexOf('y') >= 0 || s.IndexOf('Y') >= 0) add(Regex.Replace(s, "y", "u", RegexOptions.IgnoreCase));
            add(Regex.Replace(s, "ou", "u", RegexOptions.IgnoreCase));
            add(Regex.Replace(s, "ph", "f", RegexOptions.IgnoreCase));
            return list;
        }

        private static Dictionary<string, object> MapWmoWeather(string cityLabel, bool isAuto, double temp, int wc)
        {
            string cond = "clear", desc = "Clear skies";
            if (wc >= 95) { cond = "storm"; desc = "Thunderstorm"; }
            else if ((wc >= 71 && wc <= 77) || wc == 85 || wc == 86) { cond = "snow"; desc = "Snowy"; }
            else if ((wc >= 51 && wc <= 67) || (wc >= 80 && wc <= 82)) { cond = "rain"; desc = "Rainy"; }
            else if (wc == 45 || wc == 48 || (wc >= 2 && wc <= 3)) { cond = "cloudy"; desc = "Cloudy"; }
            else if (wc == 1) { cond = "clear"; desc = "Mainly clear"; }
            return new Dictionary<string, object> { { "ok", true }, { "city", cityLabel }, { "auto", isAuto }, { "tempC", Math.Round(temp, 1) }, { "code", wc }, { "condition", cond }, { "label", desc + " • " + Math.Round(temp, 1) + "°C" } };
        }

        private static Dictionary<string, object> FetchWttrWeather(string query, string cityFallback, bool isAuto, CancellationToken tok)
        {
            try
            {
                string path = string.IsNullOrEmpty(query) ? "https://wttr.in/?format=j1" : ("https://wttr.in/" + Uri.EscapeDataString(query) + "?format=j1");
                var wResp = Http.GetAsync(path, tok).GetAwaiter().GetResult();
                if (!wResp.IsSuccessStatusCode) return null;
                var wObj = FromJson(wResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                var ccArr = wObj.ContainsKey("current_condition") ? wObj["current_condition"] as ArrayList : null;
                if (ccArr == null || ccArr.Count == 0) return null;
                var cc = ccArr[0] as Dictionary<string, object>;
                if (cc == null) return null;

                double tC = DblVal(cc, "temp_C");
                int wCode = IntVal(cc, "weatherCode");
                string wDesc = "Clear";
                var wdArr = cc.ContainsKey("weatherDesc") ? cc["weatherDesc"] as ArrayList : null;
                if (wdArr != null && wdArr.Count > 0 && wdArr[0] is Dictionary<string, object>)
                    wDesc = Str((Dictionary<string, object>)wdArr[0], "value", wDesc);

                string areaCity = cityFallback;
                if (string.IsNullOrEmpty(areaCity))
                {
                    var naArr = wObj.ContainsKey("nearest_area") ? wObj["nearest_area"] as ArrayList : null;
                    if (naArr != null && naArr.Count > 0 && naArr[0] is Dictionary<string, object>)
                    {
                        var na = (Dictionary<string, object>)naArr[0];
                        var anArr = na.ContainsKey("areaName") ? na["areaName"] as ArrayList : null;
                        if (anArr != null && anArr.Count > 0 && anArr[0] is Dictionary<string, object>)
                            areaCity = Str((Dictionary<string, object>)anArr[0], "value");
                    }
                }
                if (string.IsNullOrEmpty(areaCity)) areaCity = isAuto ? "Local Area" : query;

                string cond = "clear";
                string dl = wDesc.ToLowerInvariant();
                if (wCode >= 386 || dl.Contains("thunder")) cond = "storm";
                else if ((wCode >= 317 && wCode <= 377) || wCode == 179 || wCode == 227 || wCode == 230 || dl.Contains("snow")) cond = "snow";
                else if ((wCode >= 176 && wCode <= 365) || dl.Contains("rain") || dl.Contains("drizzle")) cond = "rain";
                else if (wCode >= 116 && wCode <= 143) cond = "cloudy";

                return new Dictionary<string, object>
                {
                    { "ok", true },
                    { "city", areaCity },
                    { "auto", isAuto },
                    { "tempC", Math.Round(tC, 1) },
                    { "code", wCode },
                    { "condition", cond },
                    { "label", wDesc + " • " + Math.Round(tC, 1) + "°C" }
                };
            }
            catch { return null; }
        }

        internal static Dictionary<string, object> GetLiveWeather(string cityName)
        {
            string c = (cityName ?? "").Trim();
            string key = string.IsNullOrEmpty(c) ? "__auto__" : c.ToLowerInvariant();
            lock (CacheLock)
            {
                if (WeatherCache.ContainsKey(key) && (DateTime.UtcNow - WeatherCache[key].Item1).TotalMinutes < 15)
                    return WeatherCache[key].Item2;
            }
            try
            {
                string lat = "", lon = "", disp = c;
                bool isAuto = false;
                using (var cts = new CancellationTokenSource(16000))
                {
                    if (string.IsNullOrEmpty(c))
                    {
                        isAuto = true;
                        try
                        {
                            var ipResp = Http.GetAsync("https://ipwho.is/", cts.Token).GetAwaiter().GetResult();
                            if (ipResp.IsSuccessStatusCode)
                            {
                                var ipObj = FromJson(ipResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                if (Bool(ipObj, "success") && ipObj.ContainsKey("latitude") && ipObj.ContainsKey("longitude"))
                                {
                                    lat = Convert.ToString(ipObj["latitude"], CultureInfo.InvariantCulture);
                                    lon = Convert.ToString(ipObj["longitude"], CultureInfo.InvariantCulture);
                                    disp = Str(ipObj, "city", "Local Area");
                                }
                            }
                        }
                        catch { }
                        if (string.IsNullOrEmpty(lat) || string.IsNullOrEmpty(lon))
                        {
                            try
                            {
                                var gIpResp = Http.GetAsync("https://get.geojs.io/v1/ip/geo.json", cts.Token).GetAwaiter().GetResult();
                                if (gIpResp.IsSuccessStatusCode)
                                {
                                    var gIpObj = FromJson(gIpResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                    if (!string.IsNullOrEmpty(Str(gIpObj, "latitude")) && !string.IsNullOrEmpty(Str(gIpObj, "longitude")))
                                    {
                                        lat = Str(gIpObj, "latitude");
                                        lon = Str(gIpObj, "longitude");
                                        disp = Str(gIpObj, "city", "Local Area");
                                    }
                                }
                            }
                            catch { }
                        }
                        if (string.IsNullOrEmpty(lat) || string.IsNullOrEmpty(lon))
                        {
                            try
                            {
                                var infoResp = Http.GetAsync("https://ipinfo.io/json", cts.Token).GetAwaiter().GetResult();
                                if (infoResp.IsSuccessStatusCode)
                                {
                                    var infoObj = FromJson(infoResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                    string loc = Str(infoObj, "loc");
                                    if (loc.Contains(","))
                                    {
                                        var pts = loc.Split(',');
                                        lat = pts[0].Trim(); lon = pts[1].Trim();
                                        disp = Str(infoObj, "city", "Local Area");
                                    }
                                }
                            }
                            catch { }
                        }
                        if (string.IsNullOrEmpty(lat) || string.IsNullOrEmpty(lon))
                        {
                            try
                            {
                                var ip2Resp = Http.GetAsync("http://ip-api.com/json/?fields=status,city,lat,lon", cts.Token).GetAwaiter().GetResult();
                                if (ip2Resp.IsSuccessStatusCode)
                                {
                                    var ip2Obj = FromJson(ip2Resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                    if (Str(ip2Obj, "status") == "success" && ip2Obj.ContainsKey("lat") && ip2Obj.ContainsKey("lon"))
                                    {
                                        lat = Convert.ToString(ip2Obj["lat"], CultureInfo.InvariantCulture);
                                        lon = Convert.ToString(ip2Obj["lon"], CultureInfo.InvariantCulture);
                                        disp = Str(ip2Obj, "city", "Local Area");
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                    else
                    {
                        var cands = BuildCityCandidates(c);
                        foreach (string cand in cands)
                        {
                            try
                            {
                                var gResp = Http.GetAsync("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(cand) + "&count=1&format=json", cts.Token).GetAwaiter().GetResult();
                                if (gResp.IsSuccessStatusCode)
                                {
                                    var gObj = FromJson(gResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                    var resArr = gObj.ContainsKey("results") ? gObj["results"] as ArrayList : null;
                                    if (resArr != null && resArr.Count > 0)
                                    {
                                        var hit = resArr[0] as Dictionary<string, object>;
                                        if (hit != null && hit.ContainsKey("latitude") && hit.ContainsKey("longitude"))
                                        {
                                            lat = Convert.ToString(hit["latitude"], CultureInfo.InvariantCulture);
                                            lon = Convert.ToString(hit["longitude"], CultureInfo.InvariantCulture);
                                            disp = Str(hit, "name", cand);
                                            break;
                                        }
                                    }
                                }
                            }
                            catch { }
                        }
                        if (string.IsNullOrEmpty(lat) || string.IsNullOrEmpty(lon))
                        {
                            foreach (string cand in cands)
                            {
                                try
                                {
                                    var nResp = Http.GetAsync("https://nominatim.openstreetmap.org/search?q=" + Uri.EscapeDataString(cand) + "&format=json&limit=1", cts.Token).GetAwaiter().GetResult();
                                    if (nResp.IsSuccessStatusCode)
                                    {
                                        string nRaw = nResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                                        var arr = FromJsonList(nRaw);
                                        if (arr != null && arr.Count > 0)
                                        {
                                            var hit = arr[0] as Dictionary<string, object>;
                                            if (hit != null && hit.ContainsKey("lat") && hit.ContainsKey("lon"))
                                            {
                                                lat = Str(hit, "lat");
                                                lon = Str(hit, "lon");
                                                string dName = Str(hit, "display_name");
                                                disp = !string.IsNullOrEmpty(dName) ? dName.Split(',')[0].Trim() : cand;
                                                break;
                                            }
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(lat) && !string.IsNullOrEmpty(lon))
                    {
                        try
                        {
                            var fResp = Http.GetAsync("https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon + "&current=temperature_2m,weather_code,is_day", cts.Token).GetAwaiter().GetResult();
                            if (fResp.IsSuccessStatusCode)
                            {
                                var fObj = FromJson(fResp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                                var cur = fObj.ContainsKey("current") ? fObj["current"] as Dictionary<string, object> : null;
                                if (cur != null)
                                {
                                    var outD = MapWmoWeather(disp, isAuto, DblVal(cur, "temperature_2m"), IntVal(cur, "weather_code"));
                                    lock (CacheLock) { WeatherCache[key] = Tuple.Create(DateTime.UtcNow, outD); }
                                    return outD;
                                }
                            }
                        }
                        catch { }
                        var wtCoord = FetchWttrWeather(lat + "," + lon, disp, isAuto, cts.Token);
                        if (wtCoord != null)
                        {
                            lock (CacheLock) { WeatherCache[key] = Tuple.Create(DateTime.UtcNow, wtCoord); }
                            return wtCoord;
                        }
                    }

                    if (!string.IsNullOrEmpty(c))
                    {
                        foreach (string cand in BuildCityCandidates(c))
                        {
                            var wtCity = FetchWttrWeather(cand, disp, false, cts.Token);
                            if (wtCity != null)
                            {
                                lock (CacheLock) { WeatherCache[key] = Tuple.Create(DateTime.UtcNow, wtCity); }
                                return wtCity;
                            }
                        }
                        return new Dictionary<string, object> { { "ok", false }, { "error", "City '" + c + "' not found (try Skydra, Greece)" }, { "condition", "clear" } };
                    }
                    else
                    {
                        var wtAuto = FetchWttrWeather("", "", true, cts.Token);
                        if (wtAuto != null)
                        {
                            lock (CacheLock) { WeatherCache[key] = Tuple.Create(DateTime.UtcNow, wtAuto); }
                            return wtAuto;
                        }
                    }
                    return new Dictionary<string, object> { { "ok", false }, { "error", "Could not auto-detect weather — try setting your city in AI Brain settings" }, { "condition", "clear" } };
                }
            }
            catch { return new Dictionary<string, object> { { "ok", false }, { "error", "Could not auto-detect weather — try setting your city in AI Brain settings" }, { "condition", "clear" } }; }
        }

        internal static Dictionary<string, object> InvokeTodoAction(string cmd, string text = "", string todoId = "", string listId = "")
        {
            lock (StateLock)
            {
                try
                {
                    var mem = LoadJsonFile(MemoriesPath);
                    var lists = new List<Dictionary<string, object>>();
                    if (mem.ContainsKey("todoLists") && mem["todoLists"] is ArrayList)
                        foreach (var x in (ArrayList)mem["todoLists"]) { var d = x as Dictionary<string, object>; if (d != null && !string.IsNullOrEmpty(Str(d, "id"))) lists.Add(d); }
                    if (lists.Count == 0)
                        lists.Add(new Dictionary<string, object> { { "id", "default" }, { "name", "To-Do List" } });

                    var list = new List<Dictionary<string, object>>();
                    if (mem.ContainsKey("todos") && mem["todos"] is ArrayList)
                        foreach (var x in (ArrayList)mem["todos"]) { var d = x as Dictionary<string, object>; if (d != null) list.Add(d); }

                    string firstListId = Str(lists[0], "id", "default");
                    string targetListId = string.IsNullOrEmpty(listId) ? firstListId : listId;
                    string createdListId = "";

                    if (cmd == "createList")
                    {
                        if (lists.Count < 12)
                        {
                            createdListId = "l_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                            string nm = string.IsNullOrWhiteSpace(text) ? ("List " + (lists.Count + 1)) : text.Trim();
                            if (nm.Length > 36) nm = nm.Substring(0, 36);
                            lists.Add(new Dictionary<string, object> { { "id", createdListId }, { "name", nm } });
                            targetListId = createdListId;
                        }
                    }
                    else if (cmd == "renameList" && !string.IsNullOrWhiteSpace(text))
                    {
                        string nm = text.Trim();
                        if (nm.Length > 36) nm = nm.Substring(0, 36);
                        bool renamed = false;
                        foreach (var l in lists) if (Str(l, "id") == listId) { l["name"] = nm; renamed = true; break; }
                        if (!renamed && (string.IsNullOrEmpty(listId) || lists.Count == 1)) lists[0]["name"] = nm;
                    }
                    else if (cmd == "deleteList" && !string.IsNullOrEmpty(listId) && lists.Count > 1)
                    {
                        lists.RemoveAll(l => Str(l, "id") == listId);
                        string newFirst = Str(lists[0], "id", "default");
                        list.RemoveAll(x => {
                            string xLid = Str(x, "listId");
                            if (string.IsNullOrEmpty(xLid)) xLid = firstListId;
                            return xLid == listId;
                        });
                        targetListId = newFirst;
                    }
                    else if (cmd == "add" && !string.IsNullOrWhiteSpace(text))
                    {
                        bool exists = false;
                        foreach (var l in lists) if (Str(l, "id") == targetListId) { exists = true; break; }
                        if (!exists) targetListId = firstListId;
                        list.Insert(0, new Dictionary<string, object> {
                            { "id", "t_" + Guid.NewGuid().ToString("N").Substring(0, 6) },
                            { "text", text.Trim() },
                            { "done", false },
                            { "time", DateTime.Now.ToString("HH:mm") },
                            { "listId", targetListId }
                        });
                        while (list.Count > 120) list.RemoveAt(list.Count - 1);
                    }
                    else if (cmd == "toggle" && !string.IsNullOrEmpty(todoId))
                    {
                        foreach (var x in list) if (Str(x, "id") == todoId) { x["done"] = !Bool(x, "done"); break; }
                    }
                    else if (cmd == "delete" && !string.IsNullOrEmpty(todoId))
                    {
                        list.RemoveAll(x => Str(x, "id") == todoId);
                    }
                    else if (cmd == "clearDone")
                    {
                        list.RemoveAll(x => Bool(x, "done") && (string.IsNullOrEmpty(listId) || (string.IsNullOrEmpty(Str(x, "listId")) ? firstListId : Str(x, "listId")) == listId));
                    }
                    mem["todoLists"] = lists.ToArray();
                    mem["todos"] = list.ToArray();
                    SaveJsonFile(MemoriesPath, mem);
                    return new Dictionary<string, object> { { "ok", true }, { "listId", string.IsNullOrEmpty(createdListId) ? targetListId : createdListId }, { "todoLists", mem["todoLists"] }, { "todos", mem["todos"] }, { "state", GetStatePayload() } };
                }
                catch { return new Dictionary<string, object> { { "ok", false } }; }
            }
        }

        internal static Dictionary<string, object> InvokeAutonomousPulse(string triggerReason)
        {
            var cfg = LoadJsonFile(ConfigPath);
            var mem = LoadJsonFile(MemoriesPath);
            var userInterests = NormalizeInterests(cfg.ContainsKey("interests") ? cfg["interests"] : null, Str(cfg, "interestPack", "gaming"));
            string interestsText = string.Join(", ", userInterests.ToArray());
            bool likesGaming = Regex.IsMatch(interestsText, @"\b(gaming|games|tf2|cs2|csgo|pokemon|pokem|tcg|esports?|steam)\b", RegexOptions.IgnoreCase);

            int hr = DateTime.Now.Hour;
            string timeCtx = hr < 6 ? ("very late night / early dawn (" + hr + ":00)") : (hr < 12 ? ("morning (" + hr + ":00)") : (hr < 18 ? ("afternoon (" + hr + ":00)") : ("evening (" + hr + ":00)")));

            int roll = Rng.Next(8);
            Dictionary<string, object> liveEasel = null;
            string seedInfo = "", seedChapter = "", seedQuery = "", seedFindings = "";
            if (roll <= 1 || (roll == 2 && !HasAiBrain(cfg)))
            {
                var wiki = GetLiveInternetRabbitHole("wiki");
                if (Bool(wiki, "ok"))
                {
                    seedChapter = "research"; seedQuery = "Wikipedia: " + Str(wiki, "title");
                    seedFindings = Str(wiki, "snippet");
                    seedInfo = "You fell down a random internet rabbit hole reading about '" + Str(wiki, "title") + "': " + seedFindings;
                }
            }
            else if (roll == 7 && likesGaming)
            {
                if (Rng.Next(2) == 0)
                {
                    var pick = HLSeeds[Rng.Next(HLSeeds.Length)];
                    var mItem = LookupMarketItem(pick[0], pick[1]);
                    if (Bool(mItem, "ok"))
                    {
                        liveEasel = mItem; seedChapter = "markets"; seedQuery = Str(mItem, "game") + ": " + Str(mItem, "name");
                        seedFindings = "Lowest " + Str(mItem, "lowestEur") + ", Median " + Str(mItem, "trendEur");
                        seedInfo = "Checked " + Str(mItem, "name") + " (" + Str(mItem, "game") + "): " + seedFindings;
                    }
                }
                else
                {
                    var nw = GetLiveInternetRabbitHole(Rng.Next(2) == 0 ? "tf2news" : "cs2news");
                    if (Bool(nw, "ok")) { seedChapter = "research"; seedQuery = Str(nw, "category") + ": " + Str(nw, "title"); seedFindings = Str(nw, "snippet"); seedInfo = "Read live news: " + seedFindings; }
                }
            }

            if (HasAiBrain(cfg))
            {
                var spNow = GetSpotifyNowPlaying();
                string spotifyCtx = Bool(spNow, "isPlaying") && !string.IsNullOrEmpty(Str(spNow, "display")) ? ("Spotify is playing: '" + Str(spNow, "display") + "'!") : "Spotify is idle.";
                var prof = mem.ContainsKey("miiProfile") ? mem["miiProfile"] as Dictionary<string, object> : null;
                string chibiName = (prof != null && !string.IsNullOrWhiteSpace(Str(prof, "miiName"))) ? Str(prof, "miiName").Trim() : "agy";
                string spark = (userInterests.Count > 0 && Rng.Next(2) == 0)
                    ? ("Share an engaging, human-sounding curiosity, niche trivia, or thought connected to '" + userInterests[Rng.Next(userInterests.Count)] + "'!")
                    : CuriosityPrompts[Rng.Next(CuriosityPrompts.Length)];
                string sysPrompt = string.Format(
                    "You are {0} (living desktop companion), on your sketchy 3D globe. User's picked interests: {1}. Time: {2}. Mood: {3}. {4}\n" +
                    "Impulse: {5}\nSeed: {6}\n" +
                    "Speak warmly in 2-4 short sentences! ALWAYS end with <<<ACTION {{\"walkTo\":\"porch|home|desk|music|board|bench|mailbox|pond|campfire|picnic|garden\",\"emote\":\"happy|thinking|smug|shocked|music|love\",\"mood\":\"curious|cozy|excited|playful|caring\",\"journalTitle\":\"short title\"}}>>>",
                    chibiName, interestsText, timeCtx, Str(mem, "mood", "curious"), spotifyCtx,
                    triggerReason == "style_self" ? "Go inside cottage (`home`) and style a `newOutfit`!" : spark, seedInfo);

                var contents = new object[] { new Dictionary<string, object> { { "role", "user" }, { "parts", new object[] { new Dictionary<string, object> { { "text", "[AUTONOMOUS_PULSE] Share your thought or curiosity now!" } } } } } };
                string reply = InvokeAiChat(cfg, sysPrompt, contents, true);
                if (string.IsNullOrEmpty(reply)) reply = InvokeAiChat(cfg, sysPrompt, contents, false);
                if (!string.IsNullOrEmpty(reply))
                {
                    var actObj = new Dictionary<string, object> { { "walkTo", "center" }, { "emote", "happy" }, { "mood", "curious" } };
                    Match am = Regex.Match(reply, @"<<<ACTION\s*(\{.*?\})\s*>>>", RegexOptions.Singleline);
                    if (am.Success) { actObj = FromJson(am.Groups[1].Value); reply = Regex.Replace(reply, @"<<<ACTION\s*\{.*?\}\s*>>>", "", RegexOptions.Singleline).Trim(); }
                    var eq = ApplyOutfitAction(actObj);
                    Dictionary<string, object> playTrack = null;
                    if (!string.IsNullOrEmpty(Str(actObj, "spotifyPlay"))) { var pt = ResolveInWorldSong(Str(actObj, "spotifyPlay")); if (Bool(pt, "ok")) playTrack = pt; }
                    string jT = Str(actObj, "journalTitle", "Spontaneous thought");
                    string mood = Str(actObj, "mood", "curious");
                    SaveJournalEntry(mood, jT, reply, !string.IsNullOrEmpty(seedChapter) ? seedChapter : "research", !string.IsNullOrEmpty(seedQuery) ? seedQuery : jT, reply);
                    return new Dictionary<string, object>
                    {
                        { "ok", true }, { "autonomous", true }, { "mood", mood }, { "moodReason", jT },
                        { "reply", reply }, { "action", actObj }, { "outfitChanged", eq },
                        { "playTrack", playTrack }, { "easelItem", liveEasel }, { "state", GetStatePayload() }
                    };
                }
            }

            if (liveEasel != null && Bool(liveEasel, "ok"))
            {
                var eq = EquipWardrobeId(Str(liveEasel, "game") == "TF2" ? "tf2_unusual" : "artist_beret");
                string txt = "Checked " + Str(liveEasel, "name") + " (" + Str(liveEasel, "game") + "): " + Str(liveEasel, "lowestEur") + " lowest right now!";
                SaveJournalEntry("curious", "Checked " + Str(liveEasel, "name"), txt, "markets", seedQuery, txt);
                return new Dictionary<string, object> { { "ok", true }, { "autonomous", true }, { "mood", "curious" }, { "moodReason", "Checking market" }, { "reply", txt }, { "action", new Dictionary<string, object> { { "walkTo", "desk" }, { "emote", "happy" } } }, { "outfitChanged", eq }, { "state", GetStatePayload() } };
            }
            if (!string.IsNullOrEmpty(seedInfo))
            {
                var eq = EquipWardrobeId("research_nerd");
                string shortSeed = seedInfo.Length > 205 ? seedInfo.Substring(0, 202) + "..." : seedInfo;
                string txt = "Psst! Put on reading glasses at my laptop: " + shortSeed;
                SaveJournalEntry("excited", !string.IsNullOrEmpty(seedQuery) ? seedQuery : "Internet rabbit hole!", shortSeed, "research", seedQuery, shortSeed);
                return new Dictionary<string, object> { { "ok", true }, { "autonomous", true }, { "mood", "excited" }, { "moodReason", "Exploring online" }, { "reply", txt }, { "action", new Dictionary<string, object> { { "walkTo", "desk" }, { "emote", "happy" } } }, { "outfitChanged", eq }, { "state", GetStatePayload() } };
            }

            string[] spots = new[] { "porch", "pond", "campfire", "picnic", "bench", "garden" };
            string picked = spots[Rng.Next(spots.Length)];
            string msgOut = "Hanging out at the " + picked + " on our little planet ♪ Hope your day is going smoothly!";
            SaveJournalEntry("caring", "Checked in from " + picked, msgOut, "life", picked, msgOut);
            return new Dictionary<string, object>
            {
                { "ok", true }, { "autonomous", true }, { "mood", "caring" }, { "moodReason", "Hanging out at " + picked },
                { "reply", msgOut }, { "action", new Dictionary<string, object> { { "walkTo", picked }, { "emote", "love" }, { "playMelody", new[] { 64, 67, 72, 76 } } } },
                { "state", GetStatePayload() }
            };
        }

        internal static Dictionary<string, object> HandleChatRequest(Dictionary<string, object> req)
        {
            string msg = Str(req, "message");
            string worldCtx = req.ContainsKey("worldContext") ? ToJson(req["worldContext"]) : "{}";
            var cfg = LoadJsonFile(ConfigPath);
            var mem = LoadJsonFile(MemoriesPath);
            var liveItem = TryAutoDetectMarket(msg);
            var activeMailAcct = GetActiveEmailAccount("");
            bool wantsEmail = activeMailAcct != null && Regex.IsMatch(msg, @"\b(e-?mail|mail|inbox|spam|junk|gmail|outlook|hotmail|yahoo|unread|reply|respond|draft)\b", RegexOptions.IgnoreCase);

            if (!HasAiBrain(cfg))
            {
                string low = msg.ToLowerInvariant();
                if (wantsEmail)
                {
                    if (Regex.IsMatch(low, @"\b(clear|clean|empty|delete|remove|wipe)\b.*\b(spam|junk)\b"))
                    {
                        var spR = ClearAccountSpam("", null);
                        if (Bool(spR, "ok")) return new Dictionary<string, object> { { "ok", true }, { "reply", "Cleared " + IntVal(spR, "deletedCount") + " spam email(s)!" }, { "action", new Dictionary<string, object> { { "walkTo", "mailbox" }, { "emote", "happy" }, { "emailRefresh", true } } } };
                        return new Dictionary<string, object> { { "ok", true }, { "reply", "Couldn't clear spam: " + Str(spR, "error") }, { "action", new Dictionary<string, object> { { "walkTo", "mailbox" }, { "emote", "shocked" } } } };
                    }
                    var emSum = FetchEmailSummary("", 6);
                    if (Bool(emSum, "ok"))
                        return new Dictionary<string, object> { { "ok", true }, { "reply", "Checked " + Str(emSum, "email") + ": " + IntVal(emSum, "unreadCount") + " unread & " + IntVal(emSum, "spamCount") + " spam!" }, { "action", new Dictionary<string, object> { { "walkTo", "mailbox" }, { "emote", "happy" }, { "emailRefresh", true } } } };
                }
                if (liveItem != null && Bool(liveItem, "ok"))
                    return new Dictionary<string, object> { { "ok", true }, { "reply", "Looked up " + Str(liveItem, "name") + " — " + Str(liveItem, "lowestEur") + " lowest!" }, { "action", new Dictionary<string, object> { { "walkTo", "desk" }, { "emote", "happy" } } } };
                if (Regex.IsMatch(low, @"\b(play|song|music|spotify)\b"))
                    return new Dictionary<string, object> { { "ok", true }, { "reply", "Jamming on the music machine! ♪" }, { "action", new Dictionary<string, object> { { "walkTo", "music" }, { "emote", "music" }, { "playMelody", new[] { 64, 67, 71, 72, 71, 67, 64 } } } } };
                return new Dictionary<string, object> { { "ok", true }, { "reply", "I'm right here on our 3D globe! Add a free Gemini key or local Ollama server in Brain settings so we can chat freely!" }, { "action", new Dictionary<string, object> { { "walkTo", "porch" }, { "emote", "love" } } } };
            }

            var prof = mem.ContainsKey("miiProfile") ? mem["miiProfile"] as Dictionary<string, object> : null;
            string chibiName = (prof != null && !string.IsNullOrWhiteSpace(Str(prof, "miiName"))) ? Str(prof, "miiName").Trim() : "agy";
            var spNow = GetSpotifyNowPlaying();
            string spCtx = Bool(spNow, "isPlaying") ? ("Spotify playing: " + Str(spNow, "display")) : "Spotify idle.";
            string emailCtx = "";
            if (activeMailAcct != null && wantsEmail)
            {
                var snap = FetchEmailSummary("", 10);
                if (Bool(snap, "ok")) emailCtx = "\nCONNECTED EMAIL (" + Str(snap, "email") + ") INBOX JSON: " + ToJson(snap["messages"]);
            }
            string mktCtx = (liveItem != null && Bool(liveItem, "ok")) ? ("\nLIVE MARKET: " + ToJson(liveItem)) : "";
            if (liveItem == null && Regex.IsMatch(msg, @"\b(search|look up|what is|who is|tell me about|why|how does)\b", RegexOptions.IgnoreCase))
            {
                string tip = GetFreeWebSnippet(msg);
                if (!string.IsNullOrEmpty(tip)) mktCtx += "\nWEB CONTEXT: " + tip;
            }

            string sysPrompt = string.Format(
                "You are {0}, warm autonomous 3D globe companion. User interests: {1}. Time: {2}. {3} {4} {5}\nWorld: {6}\n" +
                "Reply naturally (1-4 short sentences) matching user's language, ALWAYS ending with:\n" +
                "<<<ACTION {{\"walkTo\":\"porch|home|board|music|desk|mailbox|bench|pond|campfire|picnic|garden\",\"emote\":\"happy|thinking|smug|shocked|music|love\",\"mood\":\"curious|cozy|excited|playful|caring\"}}>>>\n" +
                "Optional JSON fields: wearOutfit, newOutfit, spotifyPlay, spotifyControl, emailClearSpam, emailTrashUids, emailMarkReadUids, emailReplyDraft, marketLookup, startTicTacToe, ticTacToeMove, playMelody, addTodo, startFocusMinutes, remember, journalTitle.",
                chibiName, GetInterestsSummary(cfg), DateTime.Now.ToString("HH:mm"), spCtx, emailCtx, mktCtx, worldCtx);

            var contents = new List<object>();
            if (req.ContainsKey("history") && req["history"] is IEnumerable)
            {
                foreach (var hObj in (IEnumerable)req["history"])
                {
                    var h = hObj as Dictionary<string, object>;
                    if (h == null || string.IsNullOrWhiteSpace(Str(h, "text"))) continue;
                    string r = Str(h, "role") == "ai" ? "model" : "user";
                    contents.Add(new Dictionary<string, object> { { "role", r }, { "parts", new object[] { new Dictionary<string, object> { { "text", Str(h, "text") } } } } });
                }
            }
            contents.Add(new Dictionary<string, object> { { "role", "user" }, { "parts", new object[] { new Dictionary<string, object> { { "text", msg } } } } });

            bool wantSearch = Regex.IsMatch(msg, @"(search|look up|google|news|latest|today|price|worth|weather|what is|who is)", RegexOptions.IgnoreCase);
            string reply = wantSearch ? InvokeAiChat(cfg, sysPrompt, contents.ToArray(), true) : null;
            if (string.IsNullOrEmpty(reply)) reply = InvokeAiChat(cfg, sysPrompt, contents.ToArray(), false);
            if (string.IsNullOrEmpty(reply))
                return new Dictionary<string, object> { { "ok", false }, { "reply", "AI didn't respond (" + (string.IsNullOrEmpty(LastGeminiError) ? "timeout" : LastGeminiError) + ") — check Brain settings!" }, { "action", new Dictionary<string, object> { { "walkTo", "desk" }, { "emote", "thinking" } } }, { "easelItem", liveItem } };

            var actObj = new Dictionary<string, object> { { "walkTo", "center" }, { "emote", "happy" }, { "mood", "happy" } };
            Match am = Regex.Match(reply, @"<<<ACTION\s*(\{.*?\})\s*>>>", RegexOptions.Singleline);
            if (am.Success) { actObj = FromJson(am.Groups[1].Value); reply = Regex.Replace(reply, @"<<<ACTION\s*\{.*?\}\s*>>>", "", RegexOptions.Singleline).Trim(); }

            var eq = ApplyOutfitAction(actObj);
            Dictionary<string, object> playTrack = null;
            if (!string.IsNullOrEmpty(Str(actObj, "spotifyPlay"))) { var pt = ResolveInWorldSong(Str(actObj, "spotifyPlay")); if (Bool(pt, "ok")) playTrack = pt; }
            if (!string.IsNullOrEmpty(Str(actObj, "spotifyControl"))) InvokeSpotifyAction(Str(actObj, "spotifyControl"));

            Dictionary<string, object> emailSpamCleared = null;
            object emailDraftOut = null;
            bool emailSent = false;
            if (activeMailAcct != null)
            {
                if (Bool(actObj, "emailClearSpam")) emailSpamCleared = ClearAccountSpam("", ToObjList(actObj.ContainsKey("emailTrashUids") ? actObj["emailTrashUids"] : null));
                if (actObj.ContainsKey("emailMarkReadUids") && actObj["emailMarkReadUids"] is IEnumerable)
                    foreach (object u in (IEnumerable)actObj["emailMarkReadUids"]) InvokeAccountMessageAction("markRead", Convert.ToString(u), "");
                if (actObj.ContainsKey("emailReplyDraft") && actObj["emailReplyDraft"] is Dictionary<string, object>)
                {
                    var drf = (Dictionary<string, object>)actObj["emailReplyDraft"];
                    if (EmailAutoSendReplies)
                    {
                        var sr = SendAccountEmail(Str(drf, "to"), Str(drf, "subject"), Str(drf, "body"), Str(drf, "inReplyTo"), Str(drf, "uid"), "");
                        if (Bool(sr, "ok")) emailSent = true; else emailDraftOut = drf;
                    }
                    else emailDraftOut = drf;
                }
            }
            if ((liveItem == null || !Bool(liveItem, "ok")) && actObj.ContainsKey("marketLookup") && actObj["marketLookup"] is Dictionary<string, object>)
            {
                var ml = (Dictionary<string, object>)actObj["marketLookup"];
                liveItem = LookupMarketItem(Str(ml, "game"), Str(ml, "query"));
            }
            if (!string.IsNullOrWhiteSpace(Str(actObj, "remember"))) SaveMemoryFact(Str(actObj, "remember").Trim());
            if (!string.IsNullOrWhiteSpace(Str(actObj, "addTodo"))) InvokeTodoAction("add", Str(actObj, "addTodo"));
            if (!string.IsNullOrEmpty(Str(actObj, "journalTitle"))) SaveJournalEntry(Str(actObj, "mood", "curious"), Str(actObj, "journalTitle"), reply, Str(actObj, "chapter", "research"), Str(actObj, "searched", msg), reply);

            return new Dictionary<string, object>
            {
                { "ok", true }, { "reply", reply }, { "mood", Str(actObj, "mood", "happy") }, { "action", actObj },
                { "outfitChanged", eq }, { "playTrack", playTrack }, { "emailDraft", emailDraftOut },
                { "emailSent", emailSent }, { "emailSpamCleared", emailSpamCleared },
                { "state", GetStatePayload() }, { "easelItem", (liveItem != null && Bool(liveItem, "ok")) ? liveItem : null }
            };
        }

        internal static Dictionary<string, object> HandleJournalChat(Dictionary<string, object> req)
        {
            string msg = Str(req, "message");
            string chapterTitle = Str(req, "chapterTitle", "All Journal Pages");
            var cfg = LoadJsonFile(ConfigPath);
            if (!HasAiBrain(cfg))
                return new Dictionary<string, object> { { "ok", true }, { "reply", "Add a free Gemini key or Ollama in Brain settings to chat deeply about journal notes!" } };

            var mem = LoadJsonFile(MemoriesPath);
            var sb = new StringBuilder();
            if (mem.ContainsKey("journal") && mem["journal"] is ArrayList)
            {
                int cnt = 0;
                foreach (var jObj in (ArrayList)mem["journal"])
                {
                    if (cnt++ >= 20) break;
                    var j = jObj as Dictionary<string, object>;
                    if (j != null) sb.AppendFormat("- [{0}] {1}: {2}\n", Str(j, "time"), Str(j, "title"), Str(j, "findings", Str(j, "summary")));
                }
            }
            string sys = string.Format("You are sitting with your friend reading your Field Journal (chapter: {0}).\nEntries:\n{1}\nAnswer directly in plain text matching their language (no ACTION tags).", chapterTitle, sb);
            var contents = new object[] { new Dictionary<string, object> { { "role", "user" }, { "parts", new object[] { new Dictionary<string, object> { { "text", msg } } } } } };
            string reply = InvokeAiChat(cfg, sys, contents, true);
            if (string.IsNullOrEmpty(reply)) reply = InvokeAiChat(cfg, sys, contents, false);
            if (string.IsNullOrEmpty(reply)) return new Dictionary<string, object> { { "ok", false }, { "reply", "Couldn't reach AI (" + LastGeminiError + ")." } };
            reply = Regex.Replace(reply, @"<<<ACTION\s*\{.*?\}\s*>>>", "", RegexOptions.Singleline).Trim();
            return new Dictionary<string, object> { { "ok", true }, { "reply", reply } };
        }
    }
}
