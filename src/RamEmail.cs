using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AntigravityWorld
{
    internal static partial class App
    {
        private static readonly List<Dictionary<string, object>> EmailAccounts = new List<Dictionary<string, object>>();
        internal static string ActiveEmail = "";
        internal static bool EmailAutoSendReplies = false;
        internal static bool EmailRememberSession = true;
        private static Dictionary<string, string> OutlookPendingOAuth = null;

        private static string GetEmailVaultPath() { return Path.Combine(DataDir ?? ".", "mail_vault.bin"); }

        internal static void SaveEmailVault()
        {
            try
            {
                string vp = GetEmailVaultPath();
                if (!EmailRememberSession || EmailAccounts.Count == 0)
                {
                    if (File.Exists(vp)) File.Delete(vp);
                    return;
                }
                var payload = new Dictionary<string, object>
                {
                    { "activeEmail", ActiveEmail },
                    { "autoSend", EmailAutoSendReplies },
                    { "accounts", EmailAccounts.ToArray() }
                };
                byte[] enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(ToJson(payload)), null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(vp, enc);
            }
            catch { }
        }

        internal static void LoadEmailVault()
        {
            try
            {
                string vp = GetEmailVaultPath();
                if (!File.Exists(vp)) return;
                byte[] dec = ProtectedData.Unprotect(File.ReadAllBytes(vp), null, DataProtectionScope.CurrentUser);
                var obj = FromJson(Encoding.UTF8.GetString(dec));
                EmailAccounts.Clear();
                if (obj.ContainsKey("accounts") && obj["accounts"] is ArrayList)
                    foreach (var x in (ArrayList)obj["accounts"]) { var d = x as Dictionary<string, object>; if (d != null) EmailAccounts.Add(d); }
                ActiveEmail = Str(obj, "activeEmail");
                EmailAutoSendReplies = Bool(obj, "autoSend");
                EmailRememberSession = true;
            }
            catch { }
        }

        private static string ProtectSecretString(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            try
            {
                byte[] enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
                return "dpapi:" + Convert.ToBase64String(enc);
            }
            catch { return ""; }
        }

        private static string UnprotectSecretString(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return "";
            if (!stored.StartsWith("dpapi:")) return stored;
            try
            {
                byte[] dec = ProtectedData.Unprotect(Convert.FromBase64String(stored.Substring(6)), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dec);
            }
            catch { return ""; }
        }

        private static List<object> GetPublicEmailList()
        {
            var list = new List<object>();
            foreach (var ea in EmailAccounts)
            {
                list.Add(new Dictionary<string, object>
                {
                    { "email", Str(ea, "email") },
                    { "provider", Str(ea, "provider") },
                    { "authType", Str(ea, "authType", "password") }
                });
            }
            if (string.IsNullOrEmpty(ActiveEmail) && EmailAccounts.Count > 0)
                ActiveEmail = Str(EmailAccounts[0], "email");
            return list;
        }

        private static void SetRamEmailAccount(Dictionary<string, object> acct)
        {
            string low = Str(acct, "email").Trim().ToLowerInvariant();
            EmailAccounts.RemoveAll(x => Str(x, "email").Trim().ToLowerInvariant() == low);
            EmailAccounts.Add(acct);
            ActiveEmail = Str(acct, "email");
            SaveEmailVault();
        }

        private static Dictionary<string, object> GetActiveEmailAccount(string wantedEmail)
        {
            if (EmailAccounts.Count == 0) return null;
            string target = (!string.IsNullOrEmpty(wantedEmail) ? wantedEmail : ActiveEmail ?? "").Trim().ToLowerInvariant();
            foreach (var ea in EmailAccounts)
                if (!string.IsNullOrEmpty(target) && Str(ea, "email").Trim().ToLowerInvariant() == target) return ea;
            return EmailAccounts[0];
        }

        private static Dictionary<string, object> GetEmailProviderPreset(string provider, string email)
        {
            string p = (provider ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(p))
            {
                Match dm = Regex.Match(email, @"@([^@]+)$");
                string dom = dm.Success ? dm.Groups[1].Value.ToLowerInvariant() : "";
                if (dom.Contains("gmail") || dom.Contains("googlemail")) p = "gmail";
                else if (dom.Contains("yahoo") || dom.Contains("ymail")) p = "yahoo";
                else if (dom.Contains("outlook") || dom.Contains("hotmail") || dom.Contains("live") || dom.Contains("msn")) p = "outlook";
            }
            if (p == "gmail") return new Dictionary<string, object> { { "provider", "gmail" }, { "imapHost", "imap.gmail.com" }, { "imapPort", 993 }, { "smtpHost", "smtp.gmail.com" }, { "smtpPort", 587 } };
            if (p == "yahoo") return new Dictionary<string, object> { { "provider", "yahoo" }, { "imapHost", "imap.mail.yahoo.com" }, { "imapPort", 993 }, { "smtpHost", "smtp.mail.yahoo.com" }, { "smtpPort", 587 } };
            if (p == "outlook") return new Dictionary<string, object> { { "provider", "outlook" }, { "imapHost", "outlook.office365.com" }, { "imapPort", 993 }, { "smtpHost", "smtp.office365.com" }, { "smtpPort", 587 } };
            return new Dictionary<string, object> { { "provider", "custom" }, { "imapHost", "" }, { "imapPort", 993 }, { "smtpHost", "" }, { "smtpPort", 587 } };
        }

        private static string DecodeMimeHeader(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string unfolded = Regex.Replace(s, @"\r?\n[ \t]+", " ");
            string res = Regex.Replace(unfolded, @"=\?([^?]+)\?([BQbq])\?([^?]*)\?=", m =>
            {
                try
                {
                    Encoding enc = Encoding.GetEncoding(m.Groups[1].Value);
                    string mode = m.Groups[2].Value.ToUpperInvariant();
                    string val = m.Groups[3].Value;
                    if (mode == "B") return enc.GetString(Convert.FromBase64String(val));
                    string q = val.Replace('_', ' ');
                    var bytes = new List<byte>();
                    for (int i = 0; i < q.Length; i++)
                    {
                        if (q[i] == '=' && i + 2 < q.Length && Regex.IsMatch(q.Substring(i + 1, 2), "^[0-9A-Fa-f]{2}$"))
                        {
                            bytes.Add(Convert.ToByte(q.Substring(i + 1, 2), 16));
                            i += 2;
                        }
                        else bytes.AddRange(Encoding.ASCII.GetBytes(new[] { q[i] }));
                    }
                    return enc.GetString(bytes.ToArray());
                }
                catch { return m.Value; }
            });
            return Regex.Replace(res, @"\s+", " ").Trim();
        }

        private static string CleanEmailSnippet(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string txt = Regex.Replace(raw, @"=\r?\n", "");
            Match mm = Regex.Match(txt, @"^--[^\r\n]+\r?\n.*?\r?\n\r?\n(.*)$", RegexOptions.Singleline);
            if (mm.Success) txt = mm.Groups[1].Value;
            txt = Regex.Replace(txt, @"=[0-9A-Fa-f]{2}", m => { try { return ((char)Convert.ToByte(m.Value.Substring(1), 16)).ToString(); } catch { return ""; } });
            txt = Regex.Replace(txt, @"<(script|style)[^>]*>.*?</\1>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            txt = Regex.Replace(txt, @"<[^>]+>", " ");
            txt = WebUtility.HtmlDecode(txt);
            txt = Regex.Replace(txt, @"\s+", " ").Trim();
            return txt.Length > 240 ? (txt.Substring(0, 237) + "...") : txt;
        }

        private static bool TestSuspiciousSpam(string from, string subject, string snippet)
        {
            string blob = (from + " " + subject + " " + snippet).ToLowerInvariant();
            return Regex.IsMatch(blob, @"\b(unsubscribe|lottery|winner|bitcoin giveaway|urgent account suspended|verify your wallet|hot singles|casino bonus|free iphone|claim your prize|wire transfer|crypto airdrop)\b");
        }

        private class ImapSession
        {
            public TcpClient Tcp;
            public SslStream Ssl;
            public List<byte> Buf = new List<byte>();
            public int Tag = 0;
        }

        private class ImapFetch
        {
            public string Uid = "";
            public string Flags = "";
            public string Header = "";
            public string Text = "";
        }

        private static string ReadImapLine(SslStream ssl, List<byte> buf)
        {
            byte[] tmp = new byte[4096];
            while (true)
            {
                for (int i = 0; i < buf.Count - 1; i++)
                {
                    if (buf[i] == 13 && buf[i + 1] == 10)
                    {
                        byte[] lineB = buf.GetRange(0, i).ToArray();
                        buf.RemoveRange(0, i + 2);
                        return Encoding.UTF8.GetString(lineB);
                    }
                }
                int n = ssl.Read(tmp, 0, tmp.Length);
                if (n <= 0) throw new Exception("IMAP connection closed.");
                for (int j = 0; j < n; j++) buf.Add(tmp[j]);
            }
        }

        private static string ReadImapLiteral(SslStream ssl, List<byte> buf, int count)
        {
            byte[] tmp = new byte[4096];
            while (buf.Count < count)
            {
                int n = ssl.Read(tmp, 0, tmp.Length);
                if (n <= 0) break;
                for (int j = 0; j < n; j++) buf.Add(tmp[j]);
            }
            int take = Math.Min(count, buf.Count);
            byte[] slice = buf.GetRange(0, take).ToArray();
            buf.RemoveRange(0, take);
            return Encoding.UTF8.GetString(slice);
        }

        private static string QuoteImap(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

        private static string NormalizeAppPassword(string pw, string provider)
        {
            string raw = pw ?? "";
            string p = (provider ?? "").Trim().ToLowerInvariant();
            if (p == "gmail" || p == "yahoo" || p == "outlook" || Regex.IsMatch(raw.Trim(), @"^([A-Za-z0-9]{4}\s+){3}[A-Za-z0-9]{4}$"))
                return Regex.Replace(raw, @"\s+", "");
            return raw;
        }

        private static ImapSession OpenImapSession(string host, int port, string email, string password)
        {
            var tcp = new TcpClient { ReceiveTimeout = 16000, SendTimeout = 16000 };
            var iar = tcp.BeginConnect(host, port, null, null);
            if (!iar.AsyncWaitHandle.WaitOne(12000, false)) { tcp.Close(); throw new Exception("Timed out connecting to " + host + ":" + port); }
            tcp.EndConnect(iar);
            var ssl = new SslStream(tcp.GetStream(), false) { ReadTimeout = 16000, WriteTimeout = 16000 };
            try { ssl.AuthenticateAsClient(host, null, System.Security.Authentication.SslProtocols.Tls12, false); }
            catch { ssl.AuthenticateAsClient(host); }
            var sess = new ImapSession { Tcp = tcp, Ssl = ssl };
            ReadImapLine(ssl, sess.Buf);
            var lr = InvokeImapCmd(sess, "LOGIN " + QuoteImap(email) + " " + QuoteImap(password));
            if (!lr.Ok) { CloseImapSession(sess); throw new Exception("Authentication failed (double-check your 16-letter App Password): " + lr.StatusLine); }
            return sess;
        }

        private class ImapResult
        {
            public bool Ok;
            public string StatusLine;
            public List<string> Lines = new List<string>();
            public List<ImapFetch> Fetches = new List<ImapFetch>();
        }

        private static ImapResult InvokeImapCmd(ImapSession sess, string cmd)
        {
            sess.Tag++;
            string t = string.Format("A{0:D3}", sess.Tag);
            byte[] raw = Encoding.UTF8.GetBytes(t + " " + cmd + "\r\n");
            sess.Ssl.Write(raw, 0, raw.Length);
            sess.Ssl.Flush();

            var res = new ImapResult();
            ImapFetch cur = null;
            while (true)
            {
                string ln = ReadImapLine(sess.Ssl, sess.Buf);
                res.Lines.Add(ln);
                if (Regex.IsMatch(ln, @"^\*\s+\d+\s+FETCH\s*\("))
                {
                    cur = new ImapFetch();
                    Match um = Regex.Match(ln, @"UID\s+(\d+)"); if (um.Success) cur.Uid = um.Groups[1].Value;
                    Match fm = Regex.Match(ln, @"FLAGS\s*\(([^)]*)\)"); if (fm.Success) cur.Flags = fm.Groups[1].Value;
                    res.Fetches.Add(cur);
                }
                else if (cur != null)
                {
                    if (string.IsNullOrEmpty(cur.Uid)) { Match um = Regex.Match(ln, @"UID\s+(\d+)"); if (um.Success) cur.Uid = um.Groups[1].Value; }
                    if (string.IsNullOrEmpty(cur.Flags)) { Match fm = Regex.Match(ln, @"FLAGS\s*\(([^)]*)\)"); if (fm.Success) cur.Flags = fm.Groups[1].Value; }
                }
                while (Regex.IsMatch(ln, @"\{(\d+)\}$"))
                {
                    int litLen = int.Parse(Regex.Match(ln, @"\{(\d+)\}$").Groups[1].Value);
                    string litStr = ReadImapLiteral(sess.Ssl, sess.Buf, litLen);
                    if (cur != null)
                    {
                        if (ln.Contains("BODY[HEADER")) cur.Header += litStr;
                        else if (ln.Contains("BODY[TEXT")) cur.Text += litStr;
                    }
                    ln = ReadImapLine(sess.Ssl, sess.Buf);
                    res.Lines.Add(ln);
                }
                Match sm = Regex.Match(ln, "^" + t + @"\s+(OK|NO|BAD)\b(.*)$");
                if (sm.Success) { res.Ok = sm.Groups[1].Value == "OK"; res.StatusLine = ln; break; }
            }
            return res;
        }

        private static void CloseImapSession(ImapSession sess)
        {
            if (sess == null) return;
            try { InvokeImapCmd(sess, "LOGOUT"); } catch { }
            try { sess.Ssl.Close(); } catch { }
            try { sess.Tcp.Close(); } catch { }
        }

        private static Tuple<string, string> FindImapSpecialFolders(ImapSession sess)
        {
            var lr = InvokeImapCmd(sess, "LIST \"\" \"*\"");
            string spam = "", trash = "";
            foreach (string l in lr.Lines)
            {
                Match m = Regex.Match(l, @"^\*\s+LIST\s+\(([^)]*)\)\s+(?:""[^""]+""|NIL)\s+(.+)$");
                if (!m.Success) continue;
                string attrs = m.Groups[1].Value, nameRaw = m.Groups[2].Value.Trim(), nameClean = nameRaw.Trim('"');
                if (string.IsNullOrEmpty(spam) && (attrs.Contains("\\Junk") || Regex.IsMatch(nameClean, @"^(\[gmail\]/spam|spam|junk|bulk( mail)?)$", RegexOptions.IgnoreCase))) spam = nameRaw;
                if (string.IsNullOrEmpty(trash) && (attrs.Contains("\\Trash") || Regex.IsMatch(nameClean, @"^(\[gmail\]/trash|trash|deleted( items| messages)?)$", RegexOptions.IgnoreCase))) trash = nameRaw;
            }
            return Tuple.Create(spam, trash);
        }

        private static Dictionary<string, object> InvokeGraphJson(string token, string method, string url, object bodyObj = null)
        {
            var reqMsg = new HttpRequestMessage(new HttpMethod(method), url);
            reqMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (bodyObj != null) reqMsg.Content = new StringContent(ToJson(bodyObj), Encoding.UTF8, "application/json");
            var resp = Http.SendAsync(reqMsg).GetAwaiter().GetResult();
            string raw = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return new Dictionary<string, object> { { "ok", resp.IsSuccessStatusCode }, { "code", (int)resp.StatusCode }, { "data", FromJson(raw) }, { "raw", raw } };
        }

        private static string GetOutlookAccessToken(Dictionary<string, object> acct)
        {
            try
            {
                string cid = Str(acct, "oauthClientId");
                string refTok = UnprotectSecretString(Str(acct, "encRefresh"));
                if (string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(refTok)) return "";
                string acc = UnprotectSecretString(Str(acct, "encAccess"));
                DateTime exp;
                if (!string.IsNullOrEmpty(acc) && DateTime.TryParse(Str(acct, "expiresUtc"), out exp) && DateTime.UtcNow < exp.ToUniversalTime())
                    return acc;
                string form = "client_id=" + Uri.EscapeDataString(cid) + "&grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refTok) + "&scope=" + Uri.EscapeDataString("offline_access User.Read Mail.ReadWrite Mail.Send");
                var resp = Http.PostAsync("https://login.microsoftonline.com/common/oauth2/v2.0/token", new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded")).GetAwaiter().GetResult();
                if (!resp.IsSuccessStatusCode) return "";
                var tok = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                acc = Str(tok, "access_token");
                acct["encAccess"] = ProtectSecretString(acc);
                if (!string.IsNullOrEmpty(Str(tok, "refresh_token"))) acct["encRefresh"] = ProtectSecretString(Str(tok, "refresh_token"));
                acct["expiresUtc"] = DateTime.UtcNow.AddSeconds(IntVal(tok, "expires_in", 3600) - 60).ToString("o");
                return acc;
            }
            catch { return ""; }
        }

        private static Dictionary<string, object> FetchEmailSummary(string wantedEmail = "", int limit = 12, ImapSession reuseSess = null)
        {
            var acct = GetActiveEmailAccount(wantedEmail);
            if (acct == null) return new Dictionary<string, object> { { "ok", false }, { "error", "No email account connected yet." } };
            if (Str(acct, "authType") == "oauth" && Str(acct, "provider") == "outlook")
            {
                string tok = GetOutlookAccessToken(acct);
                if (string.IsNullOrEmpty(tok)) return new Dictionary<string, object> { { "ok", false }, { "error", "Outlook token expired — re-link Outlook." } };
                var r = InvokeGraphJson(tok, "GET", "https://graph.microsoft.com/v1.0/me/mailFolders/inbox/messages?$top=" + limit + "&$orderby=receivedDateTime desc&$select=id,subject,from,isRead,receivedDateTime,bodyPreview,internetMessageId");
                if (!Bool(r, "ok")) return new Dictionary<string, object> { { "ok", false }, { "error", "Outlook Graph API error (" + IntVal(r, "code") + ")" } };
                var jr = InvokeGraphJson(tok, "GET", "https://graph.microsoft.com/v1.0/me/mailFolders/junkemail?$select=totalItemCount");
                var jdata = jr.ContainsKey("data") ? jr["data"] as Dictionary<string, object> : null;
                int spamCount = jdata != null ? IntVal(jdata, "totalItemCount") : 0;
                var msgs = new List<object>();
                int unreadCount = 0;
                var data = r.ContainsKey("data") ? r["data"] as Dictionary<string, object> : null;
                if (data != null && data.ContainsKey("value") && data["value"] is ArrayList)
                {
                    foreach (var mObj in (ArrayList)data["value"])
                    {
                        var m = mObj as Dictionary<string, object>;
                        if (m == null) continue;
                        var fd = m.ContainsKey("from") ? m["from"] as Dictionary<string, object> : null;
                        var ea = fd != null && fd.ContainsKey("emailAddress") ? fd["emailAddress"] as Dictionary<string, object> : null;
                        string fromAddr = ea != null ? Str(ea, "address") : "", fromNm = ea != null ? Str(ea, "name") : "";
                        string fromDisp = (!string.IsNullOrEmpty(fromNm) && !string.IsNullOrEmpty(fromAddr) && fromNm != fromAddr) ? (fromNm + " <" + fromAddr + ">") : (!string.IsNullOrEmpty(fromAddr) ? fromAddr : fromNm);
                        bool unr = !Bool(m, "isRead");
                        if (unr) unreadCount++;
                        string subj = Str(m, "subject", "(no subject)");
                        string snip = Str(m, "bodyPreview");
                        msgs.Add(new Dictionary<string, object>
                        {
                            { "uid", Str(m, "id") }, { "from", fromDisp }, { "fromEmail", fromAddr },
                            { "subject", subj }, { "date", Str(m, "receivedDateTime") }, { "unread", unr },
                            { "snippet", snip }, { "messageId", Str(m, "internetMessageId") },
                            { "suspectedSpam", TestSuspiciousSpam(fromDisp, subj, snip) }
                        });
                    }
                }
                return new Dictionary<string, object> { { "ok", true }, { "email", Str(acct, "email") }, { "provider", "outlook" }, { "spamCount", spamCount }, { "spamFolder", "Junk Email" }, { "unreadCount", unreadCount }, { "messages", msgs.ToArray() } };
            }

            string pass = UnprotectSecretString(Str(acct, "encPass"));
            if (string.IsNullOrEmpty(pass)) return new Dictionary<string, object> { { "ok", false }, { "error", "Password unavailable." } };
            ImapSession sess = reuseSess;
            try
            {
                if (sess == null)
                    sess = OpenImapSession(Str(acct, "imapHost"), IntVal(acct, "imapPort", 993), Str(acct, "email"), pass);
                var folders = FindImapSpecialFolders(sess);
                var selRes = InvokeImapCmd(sess, "SELECT INBOX");
                if (!selRes.Ok) throw new Exception("Could not open INBOX");

                int existsCount = 0;
                foreach (string l in selRes.Lines)
                {
                    Match emEx = Regex.Match(l, @"^\*\s+(\d+)\s+EXISTS\b", RegexOptions.IgnoreCase);
                    if (emEx.Success) existsCount = int.Parse(emEx.Groups[1].Value);
                }

                var msgs = new List<object>();
                int unreadCount = 0;
                if (existsCount > 0)
                {
                    int startSeq = Math.Max(1, existsCount - limit + 1);
                    var fRes = InvokeImapCmd(sess, "FETCH " + startSeq + ":" + existsCount + " (UID FLAGS BODY.PEEK[HEADER.FIELDS (FROM SUBJECT DATE MESSAGE-ID)] BODY.PEEK[TEXT]<0.1200>)");
                    fRes.Fetches.Reverse();
                    foreach (var f in fRes.Fetches)
                    {
                        string hdr = f.Header ?? "";
                        Match fm = Regex.Match(hdr, @"(?im)^From:\s*(.+?)(?=\r?\n[^\s]|\z)", RegexOptions.Singleline);
                        Match sm = Regex.Match(hdr, @"(?im)^Subject:\s*(.+?)(?=\r?\n[^\s]|\z)", RegexOptions.Singleline);
                        Match dm = Regex.Match(hdr, @"(?im)^Date:\s*(.+?)(?=\r?\n[^\s]|\z)", RegexOptions.Singleline);
                        Match mm = Regex.Match(hdr, @"(?im)^Message-ID:\s*(.+?)(?=\r?\n[^\s]|\z)", RegexOptions.Singleline);
                        string fromDec = DecodeMimeHeader(fm.Success ? fm.Groups[1].Value : "");
                        string subjDec = DecodeMimeHeader(sm.Success ? sm.Groups[1].Value : "");
                        if (string.IsNullOrEmpty(subjDec)) subjDec = "(no subject)";
                        Match am = Regex.Match(fromDec, @"<([^>]+)>");
                        string fromEmail = am.Success ? am.Groups[1].Value.Trim() : fromDec;
                        bool unr = !f.Flags.Contains("\\Seen");
                        if (unr) unreadCount++;
                        string snip = CleanEmailSnippet(f.Text);
                        msgs.Add(new Dictionary<string, object>
                        {
                            { "uid", f.Uid }, { "from", fromDec }, { "fromEmail", fromEmail },
                            { "subject", subjDec }, { "date", (dm.Success ? dm.Groups[1].Value : "").Trim() },
                            { "unread", unr }, { "snippet", snip }, { "messageId", (mm.Success ? mm.Groups[1].Value : "").Trim() },
                            { "suspectedSpam", TestSuspiciousSpam(fromDec, subjDec, snip) }
                        });
                    }
                }
                int spamCount = 0;
                if (!string.IsNullOrEmpty(folders.Item1))
                {
                    try
                    {
                        var spStat = InvokeImapCmd(sess, "STATUS " + folders.Item1 + " (MESSAGES)");
                        foreach (string l in spStat.Lines)
                        {
                            Match m = Regex.Match(l, @"MESSAGES\s+(\d+)", RegexOptions.IgnoreCase);
                            if (m.Success) { spamCount = int.Parse(m.Groups[1].Value); break; }
                        }
                    }
                    catch { }
                }
                return new Dictionary<string, object> { { "ok", true }, { "email", Str(acct, "email") }, { "provider", Str(acct, "provider") }, { "spamCount", spamCount }, { "spamFolder", folders.Item1.Trim('"') }, { "unreadCount", unreadCount }, { "messages", msgs.ToArray() } };
            }
            catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            finally { CloseImapSession(sess); }
        }

        internal static Dictionary<string, object> ClearAccountSpam(string wantedEmail, List<object> extraInboxUids)
        {
            var acct = GetActiveEmailAccount(wantedEmail);
            if (acct == null) return new Dictionary<string, object> { { "ok", false }, { "error", "No email account connected." } };
            if (Str(acct, "authType") == "oauth" && Str(acct, "provider") == "outlook")
            {
                string tok = GetOutlookAccessToken(acct);
                if (string.IsNullOrEmpty(tok)) return new Dictionary<string, object> { { "ok", false }, { "error", "Outlook token expired." } };
                var r = InvokeGraphJson(tok, "GET", "https://graph.microsoft.com/v1.0/me/mailFolders/junkemail/messages?$top=50&$select=id");
                int cleared = 0;
                var data = r.ContainsKey("data") ? r["data"] as Dictionary<string, object> : null;
                if (Bool(r, "ok") && data != null && data.ContainsKey("value") && data["value"] is ArrayList)
                    foreach (var m in (ArrayList)data["value"])
                        if (Bool(InvokeGraphJson(tok, "DELETE", "https://graph.microsoft.com/v1.0/me/messages/" + Uri.EscapeDataString(Str((Dictionary<string, object>)m, "id"))), "ok")) cleared++;
                return new Dictionary<string, object> { { "ok", true }, { "deletedCount", cleared }, { "folder", "Junk Email" } };
            }

            string pass = UnprotectSecretString(Str(acct, "encPass"));
            if (string.IsNullOrEmpty(pass)) return new Dictionary<string, object> { { "ok", false }, { "error", "Password unavailable." } };
            ImapSession sess = null;
            try
            {
                sess = OpenImapSession(Str(acct, "imapHost"), IntVal(acct, "imapPort", 993), Str(acct, "email"), pass);
                var folders = FindImapSpecialFolders(sess);
                int deleted = 0;
                if (!string.IsNullOrEmpty(folders.Item1) && InvokeImapCmd(sess, "SELECT " + folders.Item1).Ok)
                {
                    var spS = InvokeImapCmd(sess, "UID SEARCH ALL");
                    int spIds = 0;
                    foreach (string l in spS.Lines)
                    {
                        Match m = Regex.Match(l, @"^\*\s+SEARCH\s+(.+)$");
                        if (m.Success) { foreach (string tk in Regex.Split(m.Groups[1].Value.Trim(), @"\s+")) if (Regex.IsMatch(tk, @"^\d+$")) spIds++; break; }
                    }
                    if (spIds > 0)
                    {
                        InvokeImapCmd(sess, @"UID STORE 1:* +FLAGS.SILENT (\Deleted)");
                        InvokeImapCmd(sess, "EXPUNGE");
                        deleted += spIds;
                    }
                }
                return new Dictionary<string, object> { { "ok", true }, { "deletedCount", deleted }, { "folder", !string.IsNullOrEmpty(folders.Item1) ? folders.Item1.Trim('"') : "Spam" } };
            }
            catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            finally { CloseImapSession(sess); }
        }

        internal static Dictionary<string, object> InvokeAccountMessageAction(string cmd, string uid, string wantedEmail)
        {
            if (string.IsNullOrEmpty(uid)) return new Dictionary<string, object> { { "ok", false }, { "error", "Missing message id." } };
            var acct = GetActiveEmailAccount(wantedEmail);
            if (acct == null) return new Dictionary<string, object> { { "ok", false }, { "error", "No email account connected." } };
            if (Str(acct, "authType") == "oauth" && Str(acct, "provider") == "outlook")
            {
                string tok = GetOutlookAccessToken(acct);
                if (string.IsNullOrEmpty(tok)) return new Dictionary<string, object> { { "ok", false }, { "error", "Outlook token expired." } };
                string eid = Uri.EscapeDataString(uid);
                if (cmd == "markRead") return new Dictionary<string, object> { { "ok", Bool(InvokeGraphJson(tok, "PATCH", "https://graph.microsoft.com/v1.0/me/messages/" + eid, new Dictionary<string, object> { { "isRead", true } }), "ok") } };
                if (cmd == "trash") return new Dictionary<string, object> { { "ok", Bool(InvokeGraphJson(tok, "POST", "https://graph.microsoft.com/v1.0/me/messages/" + eid + "/move", new Dictionary<string, object> { { "destinationId", "deleteditems" } }), "ok") } };
                if (cmd == "markSpam") return new Dictionary<string, object> { { "ok", Bool(InvokeGraphJson(tok, "POST", "https://graph.microsoft.com/v1.0/me/messages/" + eid + "/move", new Dictionary<string, object> { { "destinationId", "junkemail" } }), "ok") } };
                return new Dictionary<string, object> { { "ok", false } };
            }
            if (!Regex.IsMatch(uid, @"^\d+$")) return new Dictionary<string, object> { { "ok", false }, { "error", "Invalid IMAP UID." } };
            string pass = UnprotectSecretString(Str(acct, "encPass"));
            ImapSession sess = null;
            try
            {
                sess = OpenImapSession(Str(acct, "imapHost"), IntVal(acct, "imapPort", 993), Str(acct, "email"), pass);
                var folders = FindImapSpecialFolders(sess);
                InvokeImapCmd(sess, "SELECT INBOX");
                if (cmd == "markRead") return new Dictionary<string, object> { { "ok", InvokeImapCmd(sess, @"UID STORE " + uid + @" +FLAGS.SILENT (\Seen)").Ok } };
                if (cmd == "trash" || cmd == "markSpam")
                {
                    string dest = cmd == "trash" ? folders.Item2 : folders.Item1;
                    if (!string.IsNullOrEmpty(dest)) InvokeImapCmd(sess, "UID COPY " + uid + " " + dest);
                    var ok = InvokeImapCmd(sess, @"UID STORE " + uid + @" +FLAGS.SILENT (\Deleted)").Ok;
                    InvokeImapCmd(sess, "EXPUNGE");
                    return new Dictionary<string, object> { { "ok", ok } };
                }
                return new Dictionary<string, object> { { "ok", false } };
            }
            catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            finally { CloseImapSession(sess); }
        }

        internal static Dictionary<string, object> SendAccountEmail(string to, string subject, string bodyText, string inReplyTo, string uid, string wantedEmail)
        {
            string toClean = (to ?? "").Trim();
            if (!toClean.Contains("@")) return new Dictionary<string, object> { { "ok", false }, { "error", "Invalid recipient email address." } };
            var acct = GetActiveEmailAccount(wantedEmail);
            if (acct == null) return new Dictionary<string, object> { { "ok", false }, { "error", "No email account connected." } };
            if (Str(acct, "authType") == "oauth" && Str(acct, "provider") == "outlook")
            {
                string tok = GetOutlookAccessToken(acct);
                if (string.IsNullOrEmpty(tok)) return new Dictionary<string, object> { { "ok", false }, { "error", "Outlook token expired." } };
                if (!string.IsNullOrEmpty(uid))
                {
                    var r = InvokeGraphJson(tok, "POST", "https://graph.microsoft.com/v1.0/me/messages/" + Uri.EscapeDataString(uid) + "/reply", new Dictionary<string, object> { { "comment", bodyText } });
                    return new Dictionary<string, object> { { "ok", Bool(r, "ok") } };
                }
                var pl = new Dictionary<string, object> { { "message", new Dictionary<string, object> { { "subject", subject }, { "body", new Dictionary<string, object> { { "contentType", "Text" }, { "content", bodyText } } }, { "toRecipients", new[] { new Dictionary<string, object> { { "emailAddress", new Dictionary<string, object> { { "address", toClean } } } } } } } } };
                return new Dictionary<string, object> { { "ok", Bool(InvokeGraphJson(tok, "POST", "https://graph.microsoft.com/v1.0/me/sendMail", pl), "ok") } };
            }
            string pass = UnprotectSecretString(Str(acct, "encPass"));
            try
            {
                string fromEmail = Str(acct, "email");
                using (var smtp = new SmtpClient(Str(acct, "smtpHost"), IntVal(acct, "smtpPort", 587)) { EnableSsl = true, Timeout = 16000, Credentials = new NetworkCredential(fromEmail, pass) })
                using (var mm = new MailMessage(fromEmail, toClean, string.IsNullOrEmpty(subject) ? "(no subject)" : subject, bodyText) { IsBodyHtml = false })
                {
                    if (!string.IsNullOrEmpty(inReplyTo)) { mm.Headers.Add("In-Reply-To", inReplyTo); mm.Headers.Add("References", inReplyTo); }
                    smtp.Send(mm);
                }
                return new Dictionary<string, object> { { "ok", true } };
            }
            catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
        }

        internal static bool HandleEmailRoutes(NetworkStream stream, string path, Dictionary<string, string> q, string body)
        {
            if (path == "/api/email/connect")
            {
                var reqObj = FromJson(body);
                if (reqObj.ContainsKey("remember") && reqObj["remember"] != null) EmailRememberSession = Bool(reqObj, "remember", true);
                string em = Str(reqObj, "email").Trim(), pw = Str(reqObj, "password"), prv = Str(reqObj, "provider").Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(em) || string.IsNullOrEmpty(pw)) { SendJson(stream, new Dictionary<string, object> { { "ok", false }, { "error", "Enter both email and App Password!" } }); return true; }
                var pre = GetEmailProviderPreset(prv, em);
                pw = NormalizeAppPassword(pw, Str(pre, "provider"));
                string ih = !string.IsNullOrEmpty(Str(reqObj, "imapHost")) ? Str(reqObj, "imapHost").Trim() : Str(pre, "imapHost");
                int ip = IntVal(reqObj, "imapPort") > 0 ? IntVal(reqObj, "imapPort") : IntVal(pre, "imapPort", 993);
                string sh = !string.IsNullOrEmpty(Str(reqObj, "smtpHost")) ? Str(reqObj, "smtpHost").Trim() : Str(pre, "smtpHost");
                int sp = IntVal(reqObj, "smtpPort") > 0 ? IntVal(reqObj, "smtpPort") : IntVal(pre, "smtpPort", 587);
                if (string.IsNullOrEmpty(ih) || string.IsNullOrEmpty(sh)) { SendJson(stream, new Dictionary<string, object> { { "ok", false }, { "error", "Enter IMAP and SMTP hostnames." } }); return true; }
                ImapSession test = null;
                try
                {
                    test = OpenImapSession(ih, ip, em, pw);
                    SetRamEmailAccount(new Dictionary<string, object> { { "email", em }, { "provider", Str(pre, "provider") }, { "authType", "password" }, { "imapHost", ih }, { "imapPort", ip }, { "smtpHost", sh }, { "smtpPort", sp }, { "encPass", ProtectSecretString(pw) } });
                    var inbox = FetchEmailSummary(em, 12, test);
                    test = null;
                    SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "state", GetStatePayload() }, { "inbox", inbox } });
                }
                catch (Exception ex) { CloseImapSession(test); SendJson(stream, new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }); }
                return true;
            }
            if (path == "/api/email/oauth-url")
            {
                var reqObj = FromJson(body);
                string cid = Str(reqObj, "clientId").Trim();
                if (string.IsNullOrEmpty(cid)) { SendJson(stream, new Dictionary<string, object> { { "ok", false }, { "error", "Paste your Microsoft Azure App Client ID first!" } }); return true; }
                byte[] rb = new byte[48];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rb);
                string ver = ToBase64Url(rb), ch;
                using (var sha = SHA256.Create()) ch = ToBase64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(ver)));
                string red = "http://127.0.0.1:" + BoundPort + "/api/email/oauth-callback";
                OutlookPendingOAuth = new Dictionary<string, string> { { "clientId", cid }, { "verifier", ver }, { "redirectUri", red } };
                string authUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize?client_id=" + Uri.EscapeDataString(cid)
                    + "&response_type=code&redirect_uri=" + Uri.EscapeDataString(red) + "&response_mode=query&scope=" + Uri.EscapeDataString("offline_access User.Read Mail.ReadWrite Mail.Send")
                    + "&code_challenge=" + Uri.EscapeDataString(ch) + "&code_challenge_method=S256";
                Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
                SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "authUrl", authUrl }, { "redirectUri", red } });
                return true;
            }
            if (path == "/api/email/oauth-callback")
            {
                bool ok = false;
                try
                {
                    string code = q.ContainsKey("code") ? q["code"] : "";
                    if (!string.IsNullOrEmpty(code) && OutlookPendingOAuth != null)
                    {
                        var po = OutlookPendingOAuth; OutlookPendingOAuth = null;
                        string form = "client_id=" + Uri.EscapeDataString(po["clientId"]) + "&grant_type=authorization_code&code=" + Uri.EscapeDataString(code)
                            + "&redirect_uri=" + Uri.EscapeDataString(po["redirectUri"]) + "&code_verifier=" + Uri.EscapeDataString(po["verifier"]);
                        var resp = Http.PostAsync("https://login.microsoftonline.com/common/oauth2/v2.0/token", new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded")).GetAwaiter().GetResult();
                        if (resp.IsSuccessStatusCode)
                        {
                            var tok = FromJson(resp.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                            string acc = Str(tok, "access_token");
                            var me = InvokeGraphJson(acc, "GET", "https://graph.microsoft.com/v1.0/me");
                            var md = me.ContainsKey("data") ? me["data"] as Dictionary<string, object> : null;
                            string em = md != null && !string.IsNullOrEmpty(Str(md, "mail")) ? Str(md, "mail") : (md != null ? Str(md, "userPrincipalName", "outlook-user") : "outlook-user");
                            SetRamEmailAccount(new Dictionary<string, object> { { "email", em }, { "provider", "outlook" }, { "authType", "oauth" }, { "oauthClientId", po["clientId"] }, { "encAccess", ProtectSecretString(acc) }, { "encRefresh", ProtectSecretString(Str(tok, "refresh_token")) }, { "expiresUtc", DateTime.UtcNow.AddSeconds(IntVal(tok, "expires_in", 3600) - 60).ToString("o") } });
                            ok = true;
                        }
                    }
                }
                catch { }
                SendHttpBytes(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(ok ? "<html><body style='font-family:monospace;padding:40px;'><h2>outlook linked in RAM!</h2><p>you can close this tab.</p></body></html>" : "<html><body style='font-family:monospace;padding:40px;'><h3>could not link outlook.</h3></body></html>"));
                return true;
            }
            if (path == "/api/email/account")
            {
                var reqObj = FromJson(body);
                string cmd = Str(reqObj, "cmd"), targetEm = !string.IsNullOrEmpty(Str(reqObj, "email")) ? Str(reqObj, "email") : Str(reqObj, "activeEmail");
                if (Bool(reqObj, "disconnectAll") || cmd == "disconnectAll") { EmailAccounts.Clear(); ActiveEmail = ""; OutlookPendingOAuth = null; }
                if (!string.IsNullOrEmpty(Str(reqObj, "activeEmail")) || (cmd == "switch" && !string.IsNullOrEmpty(targetEm))) ActiveEmail = targetEm;
                string remEm = !string.IsNullOrEmpty(Str(reqObj, "removeEmail")) ? Str(reqObj, "removeEmail") : (cmd == "remove" ? targetEm : "");
                if (!string.IsNullOrEmpty(remEm)) { EmailAccounts.RemoveAll(x => Str(x, "email").Equals(remEm, StringComparison.OrdinalIgnoreCase)); ActiveEmail = EmailAccounts.Count > 0 ? Str(EmailAccounts[0], "email") : ""; }
                if (reqObj.ContainsKey("autoSendReplies") && reqObj["autoSendReplies"] != null) EmailAutoSendReplies = Bool(reqObj, "autoSendReplies");
                else if (cmd == "autoSend") EmailAutoSendReplies = Bool(reqObj, "enabled");
                if (reqObj.ContainsKey("rememberSession") && reqObj["rememberSession"] != null) EmailRememberSession = Bool(reqObj, "rememberSession");
                SaveEmailVault();
                SendJson(stream, new Dictionary<string, object> { { "ok", true }, { "state", GetStatePayload() } });
                return true;
            }
            if (path == "/api/email/list") { SendJson(stream, FetchEmailSummary(q.ContainsKey("email") ? q["email"] : "", q.ContainsKey("limit") ? int.Parse(q["limit"]) : 12)); return true; }
            if (path == "/api/email/clear-spam") { var reqObj = FromJson(body); SendJson(stream, ClearAccountSpam(Str(reqObj, "email"), ToObjList(reqObj.ContainsKey("uids") ? reqObj["uids"] : null))); return true; }
            if (path == "/api/email/action") { var reqObj = FromJson(body); SendJson(stream, InvokeAccountMessageAction(Str(reqObj, "cmd"), Str(reqObj, "uid"), Str(reqObj, "email"))); return true; }
            if (path == "/api/email/send") { var reqObj = FromJson(body); SendJson(stream, SendAccountEmail(Str(reqObj, "to"), Str(reqObj, "subject"), Str(reqObj, "body"), Str(reqObj, "inReplyTo"), Str(reqObj, "uid"), Str(reqObj, "email"))); return true; }
            return false;
        }
    }
}
