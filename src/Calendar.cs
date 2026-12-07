using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AntigravityWorld
{
    internal static partial class App
    {
        private static string UnescapeIcsText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\\r\\n", " ").Replace("\\n", " ").Replace("\\N", " ");
            s = s.Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        private static bool TryParseIcsDateTime(string keyPart, string rawVal, out DateTime localDt, out bool isAllDay)
        {
            localDt = DateTime.MinValue;
            isAllDay = false;
            if (string.IsNullOrWhiteSpace(rawVal)) return false;
            string v = rawVal.Trim();
            bool hasDateParam = keyPart.IndexOf("VALUE=DATE", StringComparison.OrdinalIgnoreCase) >= 0
                && keyPart.IndexOf("VALUE=DATE-TIME", StringComparison.OrdinalIgnoreCase) < 0;

            if (hasDateParam || Regex.IsMatch(v, @"^\d{8}$"))
            {
                DateTime dOnly;
                if (DateTime.TryParseExact(v.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dOnly))
                {
                    isAllDay = true;
                    localDt = new DateTime(dOnly.Year, dOnly.Month, dOnly.Day, 0, 0, 0, DateTimeKind.Local);
                    return true;
                }
                return false;
            }

            bool isUtc = v.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
            string core = v.TrimEnd('Z', 'z');
            string[] fmts = new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm" };
            DateTime parsed;
            if (!DateTime.TryParseExact(core, fmts, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return false;

            if (isUtc)
            {
                localDt = DateTime.SpecifyKind(parsed, DateTimeKind.Utc).ToLocalTime();
                return true;
            }

            Match tzM = Regex.Match(keyPart, @"TZID=([^;:]+)", RegexOptions.IgnoreCase);
            if (tzM.Success)
            {
                string tzId = tzM.Groups[1].Value.Trim().Trim('"');
                try
                {
                    var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
                    localDt = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified), tz, TimeZoneInfo.Local);
                    return true;
                }
                catch { }
            }

            localDt = DateTime.SpecifyKind(parsed, DateTimeKind.Local);
            return true;
        }

        private static int DayCodeToDow(string code)
        {
            switch ((code ?? "").ToUpperInvariant())
            {
                case "SU": return 0;
                case "MO": return 1;
                case "TU": return 2;
                case "WE": return 3;
                case "TH": return 4;
                case "FR": return 5;
                case "SA": return 6;
                default: return -1;
            }
        }

        private static List<DateTime> ExpandSimpleRRule(DateTime dtStart, string rrule, DateTime rangeStart, DateTime rangeEnd)
        {
            var outDates = new List<DateTime>();
            if (string.IsNullOrWhiteSpace(rrule)) { outDates.Add(dtStart); return outDates; }

            string freq = "";
            int interval = 1;
            int count = 0;
            DateTime until = rangeEnd;
            var byDays = new List<int>();

            foreach (string part in rrule.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq).Trim().ToUpperInvariant();
                string v = part.Substring(eq + 1).Trim();
                if (k == "FREQ") freq = v.ToUpperInvariant();
                else if (k == "INTERVAL") { int iv; if (int.TryParse(v, out iv) && iv > 0) interval = iv; }
                else if (k == "COUNT") { int cv; if (int.TryParse(v, out cv) && cv > 0) count = cv; }
                else if (k == "UNTIL")
                {
                    DateTime uDt; bool ad;
                    if (TryParseIcsDateTime("", v, out uDt, out ad)) until = uDt < rangeEnd ? uDt : rangeEnd;
                }
                else if (k == "BYDAY")
                {
                    foreach (string dc in v.Split(','))
                    {
                        string tail = dc.Trim();
                        if (tail.Length >= 2)
                        {
                            int d = DayCodeToDow(tail.Substring(tail.Length - 2));
                            if (d >= 0) byDays.Add(d);
                        }
                    }
                }
            }

            if (string.IsNullOrEmpty(freq)) { outDates.Add(dtStart); return outDates; }
            DateTime hardEnd = until < rangeEnd ? until : rangeEnd;
            int generated = 0;

            if (freq == "DAILY")
            {
                DateTime cur = dtStart;
                if (cur < rangeStart && count == 0)
                {
                    int daysDiff = (int)Math.Floor((rangeStart - cur).TotalDays);
                    int steps = (daysDiff / interval) * interval;
                    cur = cur.AddDays(steps);
                }
                for (int guard = 0; guard < 1200 && cur <= hardEnd; guard++)
                {
                    if (count > 0 && generated >= count) break;
                    generated++;
                    if (cur >= rangeStart) outDates.Add(cur);
                    cur = cur.AddDays(interval);
                }
            }
            else if (freq == "WEEKLY")
            {
                if (byDays.Count == 0) byDays.Add((int)dtStart.DayOfWeek);
                DateTime weekBase = dtStart.AddDays(-(int)dtStart.DayOfWeek);
                for (int w = 0; w < 600; w++)
                {
                    DateTime wStart = weekBase.AddDays(w * 7 * interval);
                    if (wStart > hardEnd.AddDays(7)) break;
                    for (int dOff = 0; dOff < 7; dOff++)
                    {
                        DateTime cand = wStart.AddDays(dOff).Date + dtStart.TimeOfDay;
                        if (cand < dtStart || cand > hardEnd) continue;
                        if (!byDays.Contains((int)cand.DayOfWeek)) continue;
                        if (count > 0 && generated >= count) return outDates;
                        generated++;
                        if (cand >= rangeStart) outDates.Add(cand);
                        if (outDates.Count >= 40) return outDates;
                    }
                }
            }
            else if (freq == "MONTHLY")
            {
                DateTime cur = dtStart;
                for (int i = 0; i < 600 && cur <= hardEnd; i++)
                {
                    if (count > 0 && generated >= count) break;
                    generated++;
                    if (cur >= rangeStart) outDates.Add(cur);
                    cur = cur.AddMonths(interval);
                }
            }
            else if (freq == "YEARLY")
            {
                DateTime cur = dtStart;
                for (int i = 0; i < 120 && cur <= hardEnd; i++)
                {
                    if (count > 0 && generated >= count) break;
                    generated++;
                    if (cur >= rangeStart) outDates.Add(cur);
                    cur = cur.AddYears(interval);
                }
            }
            else
            {
                outDates.Add(dtStart);
            }
            return outDates;
        }

        internal static List<Dictionary<string, object>> ParseIcsEvents(string icsText, DateTime rangeStart, DateTime rangeEnd)
        {
            var events = new List<Dictionary<string, object>>();
            if (string.IsNullOrWhiteSpace(icsText)) return events;

            string unfolded = Regex.Replace(icsText, @"\r?\n[ \t]", "");
            string[] lines = unfolded.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            bool inEvent = false;
            string uid = "", summary = "", location = "", desc = "", dtStartKey = "", dtStartVal = "", dtEndKey = "", dtEndVal = "", rrule = "";

            Action flushEvent = () =>
            {
                if (string.IsNullOrEmpty(dtStartVal)) return;
                DateTime stLocal;
                bool allDay;
                if (!TryParseIcsDateTime(dtStartKey, dtStartVal, out stLocal, out allDay)) return;

                TimeSpan dur = TimeSpan.Zero;
                DateTime enLocal; bool enAllDay;
                if (!string.IsNullOrEmpty(dtEndVal) && TryParseIcsDateTime(dtEndKey, dtEndVal, out enLocal, out enAllDay) && enLocal > stLocal)
                    dur = enLocal - stLocal;

                string cleanTitle = string.IsNullOrEmpty(summary) ? "(Untitled Event)" : summary;
                string cleanLoc = location ?? "";
                string cleanDesc = desc ?? "";
                if (cleanDesc.Length > 240) cleanDesc = cleanDesc.Substring(0, 237) + "...";

                List<DateTime> occs = string.IsNullOrEmpty(rrule)
                    ? new List<DateTime> { stLocal }
                    : ExpandSimpleRRule(stLocal, rrule, rangeStart, rangeEnd);

                foreach (DateTime occ in occs)
                {
                    if (occ < rangeStart || occ > rangeEnd) continue;
                    string endT = "";
                    if (!allDay && dur > TimeSpan.Zero && dur.TotalHours < 24)
                        endT = occ.Add(dur).ToString("HH:mm");

                    string evId = "g_" + Math.Abs((uid + "|" + occ.ToString("yyyyMMddHHmm") + "|" + cleanTitle).GetHashCode()).ToString();
                    events.Add(new Dictionary<string, object>
                    {
                        { "id", evId },
                        { "title", cleanTitle },
                        { "date", occ.ToString("yyyy-MM-dd") },
                        { "time", allDay ? "" : occ.ToString("HH:mm") },
                        { "endTime", endT },
                        { "allDay", allDay },
                        { "location", cleanLoc },
                        { "notes", cleanDesc },
                        { "remindMin", allDay ? 0 : 10 },
                        { "source", "google" }
                    });
                }
            };

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    inEvent = true;
                    uid = summary = location = desc = dtStartKey = dtStartVal = dtEndKey = dtEndVal = rrule = "";
                    continue;
                }
                if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    if (inEvent) flushEvent();
                    inEvent = false;
                    continue;
                }
                if (!inEvent) continue;

                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string keyPart = line.Substring(0, colon);
                string valPart = line.Substring(colon + 1);
                string prop = keyPart.Split(';')[0].ToUpperInvariant();

                if (prop == "UID") uid = valPart.Trim();
                else if (prop == "SUMMARY") summary = UnescapeIcsText(valPart);
                else if (prop == "LOCATION") location = UnescapeIcsText(valPart);
                else if (prop == "DESCRIPTION") desc = UnescapeIcsText(valPart);
                else if (prop == "DTSTART") { dtStartKey = keyPart; dtStartVal = valPart.Trim(); }
                else if (prop == "DTEND") { dtEndKey = keyPart; dtEndVal = valPart.Trim(); }
                else if (prop == "RRULE") rrule = valPart.Trim();
            }

            events.Sort((a, b) =>
            {
                int dc = string.Compare(Str(a, "date"), Str(b, "date"), StringComparison.Ordinal);
                if (dc != 0) return dc;
                return string.Compare(Str(a, "time"), Str(b, "time"), StringComparison.Ordinal);
            });
            if (events.Count > 220) events.RemoveRange(220, events.Count - 220);
            return events;
        }

        internal static Dictionary<string, object> SyncGoogleIcalUrl(string url)
        {
            string u = (url ?? "").Trim();
            if (u.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u.Substring(9);
            if (!u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Enter a valid https:// or webcal:// iCal (.ics) link from Google Calendar." } };

            try
            {
                using (var cts = new CancellationTokenSource(10000))
                {
                    var resp = Http.GetAsync(u, cts.Token).GetAwaiter().GetResult();
                    if (!resp.IsSuccessStatusCode)
                        return new Dictionary<string, object> { { "ok", false }, { "error", "Calendar feed returned HTTP " + (int)resp.StatusCode + ". Make sure you copied the Secret iCal address (.ics)." } };

                    string icsText = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (string.IsNullOrEmpty(icsText) || icsText.IndexOf("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase) < 0)
                        return new Dictionary<string, object> { { "ok", false }, { "error", "URL did not return a valid iCalendar (.ics) feed." } };

                    var parsed = ParseIcsEvents(icsText, DateTime.Today.AddDays(-7), DateTime.Today.AddDays(180));
                    string syncIso = DateTime.UtcNow.ToString("o");
                    lock (StateLock)
                    {
                        var mem = LoadJsonFile(MemoriesPath);
                        mem["calendarGoogleEvents"] = parsed.ToArray();
                        mem["calendarLastSyncUtc"] = syncIso;
                        SaveJsonFile(MemoriesPath, mem);
                    }
                    return new Dictionary<string, object> { { "ok", true }, { "syncedCount", parsed.Count }, { "lastSyncUtc", syncIso } };
                }
            }
            catch (Exception ex)
            {
                return new Dictionary<string, object> { { "ok", false }, { "error", "Could not sync calendar: " + ex.Message } };
            }
        }

        internal static Dictionary<string, object> InvokeCalendarAction(string cmd, Dictionary<string, object> req)
        {
            if (cmd == "setIcalUrl")
            {
                string rawUrl = Str(req, "url").Trim();
                if (rawUrl.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) rawUrl = "https://" + rawUrl.Substring(9);
                if (string.IsNullOrEmpty(rawUrl))
                {
                    lock (StateLock)
                    {
                        var cfg = LoadJsonFile(ConfigPath);
                        cfg.Remove("calendarIcalUrl");
                        SaveJsonFile(ConfigPath, cfg);
                        var mem = LoadJsonFile(MemoriesPath);
                        mem["calendarGoogleEvents"] = new object[0];
                        mem.Remove("calendarLastSyncUtc");
                        SaveJsonFile(MemoriesPath, mem);
                    }
                    return new Dictionary<string, object> { { "ok", true }, { "cleared", true }, { "syncedCount", 0 }, { "state", GetStatePayload() } };
                }

                if (!rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    return new Dictionary<string, object> { { "ok", false }, { "error", "Use an https:// or webcal:// iCal (.ics) address from Google Calendar Settings." }, { "state", GetStatePayload() } };

                lock (StateLock)
                {
                    var cfg = LoadJsonFile(ConfigPath);
                    cfg["calendarIcalUrl"] = rawUrl;
                    SaveJsonFile(ConfigPath, cfg);
                }
                var syncRes = SyncGoogleIcalUrl(rawUrl);
                syncRes["state"] = GetStatePayload();
                return syncRes;
            }

            if (cmd == "sync")
            {
                string url = "";
                lock (StateLock) { url = Str(LoadJsonFile(ConfigPath), "calendarIcalUrl").Trim(); }
                if (string.IsNullOrEmpty(url))
                    return new Dictionary<string, object> { { "ok", false }, { "error", "No Google Calendar iCal URL saved yet." }, { "state", GetStatePayload() } };
                var syncRes = SyncGoogleIcalUrl(url);
                syncRes["state"] = GetStatePayload();
                return syncRes;
            }

            lock (StateLock)
            {
                var mem = LoadJsonFile(MemoriesPath);
                var evList = new List<Dictionary<string, object>>();
                if (mem.ContainsKey("calendarEvents") && mem["calendarEvents"] is ArrayList)
                    foreach (var x in (ArrayList)mem["calendarEvents"]) { var d = x as Dictionary<string, object>; if (d != null && !string.IsNullOrEmpty(Str(d, "id"))) evList.Add(d); }

                string createdId = "";
                if (cmd == "add")
                {
                    string title = Str(req, "title").Trim();
                    string date = Str(req, "date").Trim();
                    string time = Str(req, "time").Trim();
                    string endTime = Str(req, "endTime").Trim();
                    bool allDay = Bool(req, "allDay") || string.IsNullOrEmpty(time);
                    int remindMin = IntVal(req, "remindMin", 10);
                    if (remindMin < 0) remindMin = 0;
                    if (remindMin > 120) remindMin = 120;
                    string notes = Str(req, "notes").Trim();
                    if (string.IsNullOrEmpty(title) || !Regex.IsMatch(date, @"^\d{4}-\d{2}-\d{2}$"))
                        return new Dictionary<string, object> { { "ok", false }, { "error", "Event title and YYYY-MM-DD date are required." }, { "state", GetStatePayload() } };

                    createdId = "ev_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    evList.Add(new Dictionary<string, object>
                    {
                        { "id", createdId },
                        { "title", title.Length > 80 ? title.Substring(0, 80) : title },
                        { "date", date },
                        { "time", allDay ? "" : time },
                        { "endTime", allDay ? "" : endTime },
                        { "allDay", allDay },
                        { "remindMin", remindMin },
                        { "notes", notes.Length > 240 ? notes.Substring(0, 240) : notes },
                        { "source", "local" }
                    });
                    evList.Sort((a, b) =>
                    {
                        int dc = string.Compare(Str(a, "date"), Str(b, "date"), StringComparison.Ordinal);
                        if (dc != 0) return dc;
                        return string.Compare(Str(a, "time"), Str(b, "time"), StringComparison.Ordinal);
                    });
                    if (evList.Count > 300) evList.RemoveRange(0, evList.Count - 300);
                }
                else if (cmd == "delete")
                {
                    string id = Str(req, "id");
                    evList.RemoveAll(x => Str(x, "id") == id);
                }

                mem["calendarEvents"] = evList.ToArray();
                SaveJsonFile(MemoriesPath, mem);
                return new Dictionary<string, object> { { "ok", true }, { "eventId", createdId }, { "state", GetStatePayload() } };
            }
        }
    }
}
