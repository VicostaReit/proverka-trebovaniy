using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ReqCheck
{
    public class FoundGame
    {
        public string Name;
        public string FolderName;
        public string Path;
        public string Source = "Папка";
        public long Bytes;
        public Game Match;
        public string Signature;
    }

    public static class GameScanner
    {
        const long MinExe = 25L * 1024 * 1024;

        static readonly string[] ExcludedNames = {
            "windows", "windows.old", "program files", "program files (x86)", "programdata",
            "users", "documents and settings", "all users", "default", "default user",
            "$recycle.bin", "system volume information", "recovery", "perflogs", "msocache",
            "config.msi", "drivers", "intel", "amd", "nvidia", "temp", "tmp", "cache",
            ".cache", "node_modules", ".git", ".gradle", ".kotlin", ".toolchain", ".runtime",
            "steamapps", "$windows.~bt", "$winreagent", "appdata", "venv", ".venv", "__pycache__",
            "desktop", "documents", "music", "videos", "pictures", "onedrive"
        };

        static readonly string[] CollectionNames = {
            "tor", "games", "game", "downloads", "download", "down", "my games", "игры", "загрузки",
            "repack", "repacks", "library", "collections", "новая папка", "new folder"
        };

        static readonly string[] NonGameNames = {
            "telegram desktop", "pencil2d", "powerpoint", "wemod", "xmodhub",
            "ubisoft game launcher", "riot games", "epic games", "deadlock mod manager",
            "blender", "soundpad", "wallpaper engine", "steamworks common redistributables",
            "steam controller configs", "steam", "battle net", "ea app", "origin",
            "gog galaxy", "rockstar games launcher", "rpg maker vx ace"
        };

        static readonly string[] GenericNames = {
            "bin", "binaries", "engine", "content", "data", "system", "runtime", "win64",
            "win32", "x64", "x86", "retail", "shipping", "build", "client", "launcher",
            "paks", "movies", "sound", "config", "redist", "redistributables", "common",
            "thirdparty", "plugins", "mods", "saves", "save", "support", "docs", "documentation",
            "licenses", "tools", "game", "games", "app"
        };

        public static List<FoundGame> Scan(List<Game> db, Action<string> report)
        {
            var found = new List<FoundGame>();
            if (report == null) report = delegate { };

            report("Поиск в Steam…");
            try { ScanSteam(found); } catch { }
            report("Поиск в Epic Games…");
            try { ScanEpic(found); } catch { }
            report("Поиск в GOG…");
            try { ScanGog(found); } catch { }

            foreach (var drive in FixedDrives())
            {
                report("Сканирование диска " + drive.Name.TrimEnd('\\'));
                try { ScanDrive(drive, found, report); } catch { }
            }

            // Одинаковые находки (контейнер и вложенная игра) — оставляем ту, что глубже.
            var bySig = new Dictionary<string, FoundGame>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in found)
            {
                string sig = f.Signature ?? f.Path;
                FoundGame old;
                if (bySig.TryGetValue(sig, out old))
                {
                    if (f.Path.Length <= old.Path.Length) continue;
                }
                bySig[sig] = f;
            }

            var byPath = new Dictionary<string, FoundGame>(StringComparer.OrdinalIgnoreCase);
            var unique = new List<FoundGame>();
            foreach (var f in bySig.Values)
            {
                if (byPath.ContainsKey(f.Path)) continue;
                byPath[f.Path] = f;
                unique.Add(f);
            }

            // Сначала размеры: они нужны для отсева пустых записей Steam.
            foreach (var f in unique)
            {
                report("Подсчёт размера: " + f.Name);
                f.Bytes = DirSize(f.Path);
            }

            // Иерархия: папку-контейнер (2+ вложенные игры или типовое имя вроде «Games»)
            // убираем. Если вложенная игра одна, оставляем родителя с нормальным именем.
            var drop = new HashSet<FoundGame>();
            foreach (var f in unique)
            {
                if (drop.Contains(f)) continue;
                string prefix = f.Path.TrimEnd('\\') + "\\";
                var children = unique.Where(o => !object.ReferenceEquals(o, f) &&
                    o.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
                if (children.Count == 0) continue;
                if (children.Count >= 2 || IsCollectionName(f.FolderName))
                    drop.Add(f);
                else
                    drop.Add(children[0]);
            }

            var result = new List<FoundGame>();
            foreach (var f in unique)
            {
                if (drop.Contains(f)) continue;
                if (IsCollectionName(f.FolderName)) continue;
                if (f.Bytes <= 0) continue;
                if (f.Source == "Steam" && f.Bytes < 50L * 1024 * 1024) continue;
                if (IsNonGame(f.FolderName) || IsNonGame(f.Name)) continue;

                f.Match = MatchGame(db, f.Name);
                if (f.Match != null) f.Name = f.Match.name;
                else f.Name = CleanName(f.Name);
                result.Add(f);
            }

            return result.OrderByDescending(g => g.Bytes).ToList();
        }

        public static string FormatSize(long bytes)
        {
            if (bytes <= 0) return "—";
            double gb = bytes / 1073741824.0;
            if (gb >= 1) return gb.ToString("0.#") + " ГБ";
            return (bytes / 1048576.0).ToString("0") + " МБ";
        }

        static IEnumerable<DriveInfo> FixedDrives()
        {
            var list = new List<DriveInfo>();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType == DriveType.Fixed && d.IsReady) list.Add(d);
                }
                catch { }
            }
            return list;
        }

        static void ScanSteam(List<FoundGame> found)
        {
            string steam = null;
            try { steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; }
            catch { }
            if (string.IsNullOrEmpty(steam))
            {
                try { steam = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string; }
                catch { }
            }
            if (string.IsNullOrEmpty(steam) || !Directory.Exists(steam)) return;

            steam = steam.Replace('/', '\\');
            var libs = new List<string> { steam };

            try
            {
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string p = m.Groups[1].Value.Replace("\\\\", "\\").Replace('/', '\\');
                        if (Directory.Exists(p) && !libs.Any(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)))
                            libs.Add(p);
                    }
                }
            }
            catch { }

            foreach (var lib in libs)
            {
                string apps = Path.Combine(lib, "steamapps");
                string common = Path.Combine(apps, "common");
                if (!Directory.Exists(common)) continue;

                var left = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var d in Directory.EnumerateDirectories(common))
                    {
                        string n = Path.GetFileName(d);
                        if (IsExcludedName(n) || n.IndexOf("redistribut", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        left[n] = d;
                    }
                }
                catch { }

                try
                {
                    foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                    {
                        string txt;
                        try { txt = File.ReadAllText(acf); } catch { continue; }
                        string name = ExtractVdf(txt, "name");
                        string inst = ExtractVdf(txt, "installdir");
                        if (string.IsNullOrEmpty(inst)) continue;
                        string dir = Path.Combine(common, inst);
                        if (!Directory.Exists(dir)) continue;
                        left.Remove(inst);
                        found.Add(new FoundGame
                        {
                            Name = string.IsNullOrEmpty(name) ? inst : name,
                            FolderName = inst,
                            Path = dir,
                            Source = "Steam",
                            Signature = dir
                        });
                    }
                }
                catch { }

                foreach (var kv in left)
                {
                    found.Add(new FoundGame
                    {
                        Name = kv.Key,
                        FolderName = kv.Key,
                        Path = kv.Value,
                        Source = "Steam",
                        Signature = kv.Value
                    });
                }
            }
        }

        static string ExtractVdf(string text, string key)
        {
            var m = Regex.Match(text, "\"" + key + "\"\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        static void ScanEpic(List<FoundGame> found)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string dat = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");
                if (File.Exists(dat))
                {
                    var obj = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(dat));
                    object listObj;
                    if (obj != null && obj.TryGetValue("InstallationList", out listObj) && listObj is System.Collections.IEnumerable)
                    {
                        foreach (var item in (System.Collections.IEnumerable)listObj)
                        {
                            var d = item as Dictionary<string, object>;
                            if (d == null) continue;
                            string loc = d.ContainsKey("InstallLocation") ? Convert.ToString(d["InstallLocation"]) : null;
                            string app = d.ContainsKey("AppName") ? Convert.ToString(d["AppName"]) : null;
                            if (string.IsNullOrEmpty(loc) || !Directory.Exists(loc)) continue;
                            if (string.IsNullOrEmpty(app)) app = Path.GetFileName(loc);
                            seen.Add(loc);
                            found.Add(new FoundGame
                            {
                                Name = app,
                                FolderName = Path.GetFileName(loc),
                                Path = loc,
                                Source = "Epic Games",
                                Signature = loc
                            });
                        }
                    }
                }
            }
            catch { }

            string epicDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Epic Games");
            try
            {
                if (Directory.Exists(epicDir))
                {
                    foreach (var d in Directory.EnumerateDirectories(epicDir))
                    {
                        if (!seen.Add(d)) continue;
                        found.Add(new FoundGame
                        {
                            Name = Path.GetFileName(d),
                            FolderName = Path.GetFileName(d),
                            Path = d,
                            Source = "Epic Games",
                            Signature = d
                        });
                    }
                }
            }
            catch { }
        }

        static void ScanGog(List<FoundGame> found)
        {
            string[] roots = {
                @"SOFTWARE\WOW6432Node\GOG.com\Games",
                @"SOFTWARE\GOG.com\Games"
            };
            foreach (var root in roots)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(root))
                    {
                        if (key == null) continue;
                        foreach (string id in key.GetSubKeyNames())
                        {
                            using (var sk = key.OpenSubKey(id))
                            {
                                if (sk == null) continue;
                                string dir = Convert.ToString(sk.GetValue("path"));
                                if (string.IsNullOrEmpty(dir)) dir = Convert.ToString(sk.GetValue("InstallLocation"));
                                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                                string name = Convert.ToString(sk.GetValue("gameName"));
                                if (string.IsNullOrEmpty(name)) name = Path.GetFileName(dir.TrimEnd('\\'));
                                found.Add(new FoundGame
                                {
                                    Name = name,
                                    FolderName = Path.GetFileName(dir.TrimEnd('\\')),
                                    Path = dir,
                                    Source = "GOG",
                                    Signature = dir
                                });
                            }
                        }
                    }
                }
                catch { }
            }
        }

        static void ScanDrive(DriveInfo drive, List<FoundGame> found, Action<string> report)
        {
            List<string> tops;
            try { tops = Directory.EnumerateDirectories(drive.RootDirectory.FullName).ToList(); }
            catch { return; }

            foreach (var top in tops)
            {
                string tn = Path.GetFileName(top);
                if (IsExcludedName(tn) || IsReparse(top)) continue;
                if (IsToolFolder(top) || IsUserProfileDir(top)) continue;

                var det = Detect(top);
                if (det != null) AddPortable(found, top, det);

                List<string> subs;
                try { subs = Directory.EnumerateDirectories(top).ToList(); }
                catch { report("Проверено: " + tn); continue; }

                bool launcherGames = false;
                foreach (var sub in subs)
                {
                    string sn = Path.GetFileName(sub);
                    if (IsExcludedName(sn) || IsReparse(sub) || IsToolFolder(sub)) continue;

                    if (IsGenericName(sn))
                    {
                        // Лаунчеры (например GRYPHLINK) держат сами игры в подпапке games.
                        if (string.Equals(sn, "games", StringComparison.OrdinalIgnoreCase))
                        {
                            List<string> grands;
                            try { grands = Directory.EnumerateDirectories(sub).ToList(); }
                            catch { continue; }
                            foreach (var g in grands)
                            {
                                string gn = Path.GetFileName(g);
                                if (IsExcludedName(gn) || IsReparse(g) || IsToolFolder(g)) continue;
                                var dg = Detect(g);
                                if (dg == null) continue;
                                AddPortable(found, g, dg);
                                launcherGames = true;
                            }
                        }
                        continue;
                    }

                    if (AddLauncherGames(sub, found) > 0) continue;

                    var d2 = Detect(sub);
                    if (d2 != null) AddPortable(found, sub, d2);
                }

                // Если найденные игры лежат в подпапке games, верхнюю папку лаунчера не показываем.
                if (launcherGames)
                {
                    var topEntry = found.FirstOrDefault(x => string.Equals(x.Path, top, StringComparison.OrdinalIgnoreCase));
                    if (topEntry != null) found.Remove(topEntry);
                }
                report("Проверено: " + tn);
            }
        }

        static int AddLauncherGames(string dir, List<FoundGame> found)
        {
            string games = Path.Combine(dir, "games");
            if (!Directory.Exists(games)) return 0;

            List<string> subs;
            try { subs = Directory.EnumerateDirectories(games).ToList(); }
            catch { return 0; }

            int added = 0;
            foreach (var g in subs)
            {
                string gn = Path.GetFileName(g);
                if (IsExcludedName(gn) || IsReparse(g) || IsToolFolder(g)) continue;
                var dg = Detect(g);
                if (dg == null) continue;
                AddPortable(found, g, dg);
                added++;
            }
            return added;
        }

        static void AddPortable(List<FoundGame> found, string dir, string signature)
        {
            string folder = Path.GetFileName(dir.TrimEnd('\\'));
            found.Add(new FoundGame
            {
                Name = CleanName(folder),
                FolderName = folder,
                Path = dir,
                Source = "Папка",
                Signature = signature
            });
        }

        static string Detect(string dir)
        {
            if (!Directory.Exists(dir)) return null;
            string marker = FindMarker(dir, 4);
            if (marker != null) return marker;
            return FindBigExe(dir, 3);
        }

        static string FindMarker(string dir, int depth)
        {
            if (depth < 0) return null;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (IsMarkerFile(n)) return f;
                }
            }
            catch { }

            if (depth == 0) return null;
            List<string> dirs;
            try { dirs = Directory.GetDirectories(dir).ToList(); }
            catch { return null; }

            foreach (var d in dirs.OrderBy(x => DirRank(Path.GetFileName(x))))
            {
                if (IsReparse(d)) continue;
                string n = Path.GetFileName(d).ToLowerInvariant();
                if (n == "engine" && HasSubDir(d, "binaries")) return d;
                string r = FindMarker(d, depth - 1);
                if (r != null) return r;
            }
            return null;
        }

        static string FindBigExe(string dir, int depth)
        {
            if (depth < 0) return null;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*.exe"))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (IsToolExe(n)) continue;
                    try
                    {
                        if (new FileInfo(f).Length >= MinExe) return f;
                    }
                    catch { }
                }
            }
            catch { }

            if (depth == 0) return null;
            List<string> dirs;
            try { dirs = Directory.GetDirectories(dir).ToList(); }
            catch { return null; }

            foreach (var d in dirs.OrderBy(x => DirRank(Path.GetFileName(x))))
            {
                if (IsReparse(d)) continue;
                string r = FindBigExe(d, depth - 1);
                if (r != null) return r;
            }
            return null;
        }

        static bool IsMarkerFile(string n)
        {
            if (n == "unityplayer.dll" || n == "gameassembly.dll") return true;
            if (n.StartsWith("steam_api")) return true;
            if (n.StartsWith("unitycrashhandler")) return true;
            if (n.StartsWith("goggame-")) return true;
            if (n.EndsWith("-win64-shipping.exe") || n.EndsWith("-win32-shipping.exe")) return true;
            string ext = Path.GetExtension(n);
            return ext == ".pck" || ext == ".rpa" || ext == ".ucas" || ext == ".pak" || ext == ".gpk";
        }

        static bool IsToolExe(string n)
        {
            return n.Contains("unins") || n.Contains("uninstall") || n.Contains("vcredist")
                || n.Contains("dxsetup") || n.Contains("dxwebsetup") || n.Contains("crashreport")
                || n.Contains("setup") || n.Contains("installer") || n.Contains("updater")
                || n.Contains("redist");
        }

        static bool IsToolFolder(string dir)
        {
            try
            {
                string[] files = { "package.json", "build.gradle.kts", "settings.gradle.kts", "pom.xml",
                    "cargo.toml", "go.mod", "pyproject.toml", "tsconfig.json" };
                foreach (var f in files)
                    if (File.Exists(Path.Combine(dir, f))) return true;
                if (Directory.Exists(Path.Combine(dir, "node_modules"))) return true;
                if (Directory.Exists(Path.Combine(dir, ".git"))) return true;
            }
            catch { }
            return false;
        }

        static bool IsUserProfileDir(string dir)
        {
            try
            {
                if (File.Exists(Path.Combine(dir, "NTUSER.DAT"))) return true;
                if (Directory.Exists(Path.Combine(dir, "AppData"))
                    && Directory.Exists(Path.Combine(dir, "Desktop"))) return true;
            }
            catch { }
            return false;
        }

        static bool HasSubDir(string dir, string name)
        {
            try
            {
                foreach (var d in Directory.EnumerateDirectories(dir))
                    if (string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        static bool IsReparse(string dir)
        {
            try { return (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0; }
            catch { return true; }
        }

        static int DirRank(string name)
        {
            string n = name.ToLowerInvariant();
            if (n == "binaries" || n == "bin") return 0;
            if (n == "win64" || n == "win32" || n == "x64" || n == "x86") return 1;
            if (n == "engine" || n == "game" || n == "data" || n == "content") return 2;
            return 3;
        }

        static bool IsExcludedName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            return ExcludedNames.Contains(n);
        }

        static bool IsGenericName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            return GenericNames.Contains(n);
        }

        static bool IsCollectionName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return CollectionNames.Contains(name.Trim().ToLowerInvariant());
        }

        static bool IsNonGame(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.Trim().ToLowerInvariant();
            if (n.IndexOf("mod manager", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return NonGameNames.Contains(n);
        }

        static long DirSize(string dir)
        {
            long total = 0;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; }
                    catch { }
                }
            }
            catch { }
            return total;
        }

        static Game MatchGame(List<Game> db, string name)
        {
            if (db == null || string.IsNullOrEmpty(name)) return null;
            string hay = " " + HwDb.Norm(name) + " ";

            Game best = null;
            int bestLen = 0;
            foreach (var g in db)
            {
                if (g == null || string.IsNullOrEmpty(g.name)) continue;
                string gn = HwDb.Norm(g.name);
                if (gn.Length < 4) continue;
                if (hay.Contains(" " + gn + " ") && gn.Length > bestLen)
                {
                    best = g;
                    bestLen = gn.Length;
                }
            }
            if (best != null) return best;

            foreach (var g in db)
            {
                if (g == null || string.IsNullOrEmpty(g.name)) continue;
                string gn = HwDb.Norm(g.name);
                if (gn.Length >= 6 && hay.StartsWith(" " + gn + " ") && gn.Length > bestLen)
                {
                    best = g;
                    bestLen = gn.Length;
                }
            }
            return best;
        }

        public static string CleanName(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return "";
            string s = folder.Replace('_', ' ');
            s = Regex.Replace(s, @"(?<!\d)\.(?!\d)", " ");
            s = s.Replace("InsaneRamZes", "").Replace("insaneramzes", "")
                 .Replace("[RUNE]", "").Replace("RUNE", "");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = Regex.Replace(s, @"\s*\((\d{4})\)\s*$", " $1").Trim();
            s = s.TrimEnd('.', ',', '-', '–', '—', ':', ';', '_', ' ');
            return s;
        }
    }
}
