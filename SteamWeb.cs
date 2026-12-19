using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ReqCheck
{
    public class SteamGameInfo
    {
        public int Id;
        public string Name = "";

        public override string ToString()
        {
            return Name;
        }
    }

    // Поиск игр и загрузка системных требований через открытый API Steam.
    public static class SteamWeb
    {
        const string SearchUrl = "https://store.steampowered.com/api/storesearch/?term={0}&l=english&cc=GB";
        const string DetailsUrl = "https://store.steampowered.com/api/appdetails?appids={0}&l=english&cc=GB";

        static SteamWeb()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } // TLS 1.2
            catch { }
        }

        public static List<SteamGameInfo> Search(string term, out string error)
        {
            error = null;
            var list = new List<SteamGameInfo>();
            if (string.IsNullOrEmpty(term) || term.Trim().Length == 0) return list;

            try
            {
                string json = Get(string.Format(SearchUrl, Uri.EscapeDataString(term.Trim())));
                var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);

                object itemsObj;
                if (root == null || !root.TryGetValue("items", out itemsObj) || !(itemsObj is IEnumerable))
                    return list;

                foreach (var o in (IEnumerable)itemsObj)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    if (d.ContainsKey("type") && Convert.ToString(d["type"]) != "app") continue;

                    int id = 0;
                    if (d.ContainsKey("id"))
                    {
                        try { id = Convert.ToInt32(d["id"], CultureInfo.InvariantCulture); }
                        catch { }
                    }
                    if (id <= 0) continue;

                    var info = new SteamGameInfo();
                    info.Id = id;
                    info.Name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : ("app " + id);
                    list.Add(info);
                    if (list.Count >= 12) break;
                }
            }
            catch (Exception ex)
            {
                error = FriendlyError(ex);
            }
            return list;
        }

        public static Game Load(int appId, out string storeUrl, out string error)
        {
            error = null;
            storeUrl = "https://store.steampowered.com/app/" + appId;
            try
            {
                string json = Get(string.Format(DetailsUrl, appId));
                var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);

                object appObj;
                if (root == null || !root.TryGetValue(appId.ToString(CultureInfo.InvariantCulture), out appObj))
                {
                    error = "Steam не вернул данные об игре.";
                    return null;
                }

                var app = appObj as Dictionary<string, object>;
                bool success = false;
                try { success = app != null && Convert.ToBoolean(app["success"]); }
                catch { }
                if (!success)
                {
                    error = "Steam не отдал данные об этой игре (возрастное ограничение или регион).";
                    return null;
                }

                object dataObj;
                var data = app.TryGetValue("data", out dataObj) ? dataObj as Dictionary<string, object> : null;
                if (data == null)
                {
                    error = "Пустой ответ Steam.";
                    return null;
                }

                var g = new Game();
                g.name = data.ContainsKey("name") ? Convert.ToString(data["name"]) : ("app " + appId);
                g.year = ReadYear(data);
                g.genre = ReadGenres(data);
                g.min = new Req();
                g.rec = new Req();

                object pco;
                if (data.TryGetValue("pc_requirements", out pco))
                {
                    var pc = pco as Dictionary<string, object>;
                    if (pc != null)
                    {
                        object mo, ro;
                        if (pc.TryGetValue("minimum", out mo)) ParseReq(mo as string, g.min);
                        if (pc.TryGetValue("recommended", out ro)) ParseReq(ro as string, g.rec);
                    }
                }
                return g;
            }
            catch (Exception ex)
            {
                error = FriendlyError(ex);
                return null;
            }
        }

        public static bool HasRequirements(Game g)
        {
            if (g == null) return false;
            return HasAny(g.min) || HasAny(g.rec);
        }

        static bool HasAny(Req r)
        {
            if (r == null) return false;
            return !string.IsNullOrEmpty(r.cpu) || !string.IsNullOrEmpty(r.gpu)
                || r.ram > 0 || r.disk > 0 || r.vram > 0;
        }

        static string Get(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ReqCheck/1.0";
            req.Accept = "application/json";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.KeepAlive = false;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
        }

        static string FriendlyError(Exception ex)
        {
            if (ex is WebException)
            {
                var we = (WebException)ex;
                if (we.Status == WebExceptionStatus.Timeout) return "Истекло время ожидания ответа Steam.";
                if (we.Status == WebExceptionStatus.NameResolutionFailure
                    || we.Status == WebExceptionStatus.ConnectFailure)
                    return "Нет подключения к интернету.";
                var resp = we.Response as HttpWebResponse;
                if (resp != null) return "Steam ответил ошибкой " + (int)resp.StatusCode + ".";
                return "Не удалось связаться со Steam.";
            }
            return "Ошибка: " + ex.Message;
        }

        static string ReadYear(Dictionary<string, object> data)
        {
            try
            {
                object o;
                if (!data.TryGetValue("release_date", out o)) return "";
                var d = o as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("date")) return "";
                string s = Convert.ToString(d["date"]);
                var m = Regex.Match(s ?? "", @"\b(19|20)\d{2}\b");
                return m.Success ? m.Value : "";
            }
            catch { return ""; }
        }

        static string ReadGenres(Dictionary<string, object> data)
        {
            var names = new List<string>();
            try
            {
                object o;
                if (data.TryGetValue("genres", out o) && o is IEnumerable)
                {
                    foreach (var item in (IEnumerable)o)
                    {
                        var d = item as Dictionary<string, object>;
                        if (d == null || !d.ContainsKey("description")) continue;
                        string s = Convert.ToString(d["description"]);
                        if (!string.IsNullOrEmpty(s)) names.Add(s);
                    }
                }
            }
            catch { }
            if (names.Count > 2) names.RemoveRange(2, names.Count - 2);
            return string.Join(", ", names.ToArray());
        }

        static void ParseReq(string html, Req req)
        {
            if (string.IsNullOrEmpty(html) || req == null) return;

            foreach (var raw in StripHtml(html).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                int colon = line.IndexOf(':');
                if (colon <= 0) continue;

                string key = line.Substring(0, colon).Trim().ToLowerInvariant();
                string val = CleanVal(line.Substring(colon + 1).Trim());
                if (val.Length == 0) continue;

                if (key.Contains("processor") || key.Contains("процессор") || key == "cpu")
                {
                    req.cpu = Primary(val);
                    req.cpuScore = MinScore(HwDb.Cpus, val);
                }
                else if (key.Contains("graphics") || key.Contains("video") || key.Contains("видеокарта")
                    || key.Contains("видео") || key == "gpu")
                {
                    req.gpu = Primary(val);
                    req.gpuScore = MinScore(HwDb.Gpus, val);
                    req.vram = FirstGb(val, 2, 48);
                }
                else if (key.Contains("memory") || key.Contains("ram") || key.Contains("оперативн") || key == "озу")
                {
                    req.ram = FirstGb(val, 1, 512);
                }
                else if (key.Contains("storage") || key.Contains("disk") || key.Contains("hard drive")
                    || key.Contains("место") || key.Contains("диск"))
                {
                    req.disk = FirstGb(val, 1, 4096);
                }
                else if (key.Contains("operating") || key.Contains("system") || key == "os"
                    || key.Contains("систем") || key == "ос")
                {
                    req.os = OsFrom(val);
                }
            }
        }

        static string StripHtml(string html)
        {
            string s = Regex.Replace(html, @"(?i)<\s*br\s*/?\s*>", "\n");
            s = Regex.Replace(s, @"(?i)</\s*li\s*>", "\n");
            s = Regex.Replace(s, @"(?i)<\s*li[^>]*>", "");
            s = Regex.Replace(s, @"<[^>]+>", " ");
            s = WebUtility.HtmlDecode(s);
            s = s.Replace('\u00A0', ' ');
            s = Regex.Replace(s, @"[ \t]+", " ");
            s = Regex.Replace(s, @"\s*\n\s*", "\n");
            return s.Trim();
        }

        // Steam иногда отдаёт ® и ™ как буквы R и T: WindowsR10, IntelR CoreT.
        static string CleanVal(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            v = Regex.Replace(v, @"\b(Windows|Intel|NVIDIA|AMD|GeForce|Radeon|Core|Ryzen|Arc)(R|T)(?=\d)", "$1");
            v = Regex.Replace(v, @"\b(Windows|Intel|NVIDIA|AMD|GeForce|Radeon|Core|Ryzen|Arc)(R|T)\b", "$1");
            v = Regex.Replace(v, @"\s+", " ");
            return v.Trim();
        }

        // Для таблицы оставляем первый (основной) вариант требований.
        static string Primary(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            int cut = -1;
            int i = v.IndexOf(" or ", StringComparison.OrdinalIgnoreCase);
            if (i > 0) cut = i;
            i = v.IndexOf(" / ");
            if (i > 0 && (cut < 0 || i < cut)) cut = i;
            i = v.IndexOf(',');
            if (i > 0 && (cut < 0 || i < cut)) cut = i;
            string r = cut > 0 ? v.Substring(0, cut) : v;
            return r.Trim().TrimEnd(',');
        }

        static string OsFrom(string v)
        {
            if (v.IndexOf("Windows 11", StringComparison.OrdinalIgnoreCase) >= 0) return "Windows 11";
            if (v.IndexOf("Windows 10", StringComparison.OrdinalIgnoreCase) >= 0) return "Windows 10";
            if (v.IndexOf("Windows 8", StringComparison.OrdinalIgnoreCase) >= 0) return "Windows 8";
            if (v.IndexOf("Windows 7", StringComparison.OrdinalIgnoreCase) >= 0) return "Windows 7";
            return "";
        }

        static double FirstGb(string text, double min, double max)
        {
            var ms = Regex.Matches(text ?? "", @"(\d+(?:[.,]\d+)?)\s*(GB|ГБ)\b", RegexOptions.IgnoreCase);
            foreach (Match m in ms)
            {
                double d;
                if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out d) && d >= min && d <= max)
                    return d;
            }
            return 0;
        }

        // В требованиях часто перечислены варианты «или»: берём самый слабый из известных.
        // Если модель — часть более длинного названия (RTX 5070 в RTX 5070 Ti), короткую не учитываем.
        static int MinScore(List<HwItem> items, string text)
        {
            string n = " " + HwDb.Norm(text) + " ";
            var hits = new List<HwItem>();
            foreach (var it in items)
                if (n.Contains(" " + it.NKey + " ")) hits.Add(it);

            int best = 0;
            foreach (var it in hits)
            {
                bool shadowed = false;
                foreach (var other in hits)
                {
                    if (object.ReferenceEquals(other, it) || other.NKey.Length <= it.NKey.Length) continue;
                    if ((" " + other.NKey + " ").Contains(" " + it.NKey + " ")) { shadowed = true; break; }
                }
                if (shadowed) continue;
                if (best == 0 || it.Score < best) best = it.Score;
            }
            return best;
        }
    }
}
