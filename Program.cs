using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ReqCheck
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--test", StringComparison.OrdinalIgnoreCase))
            {
                SelfTest();
                return;
            }
            if (args != null && args.Length > 0 && string.Equals(args[0], "--scan", StringComparison.OrdinalIgnoreCase))
            {
                ScanTest();
                return;
            }
            if (args != null && args.Length > 0 && string.Equals(args[0], "--online", StringComparison.OrdinalIgnoreCase))
            {
                string term = args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : "Cyberpunk 2077";
                OnlineTest(term);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        static void SelfTest()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }

            var hw = Hardware.Scan();
            Console.WriteLine("CPU : " + hw.CpuName);
            Console.WriteLine("      " + hw.CpuCores + "C/" + hw.CpuThreads + "T, score " + hw.CpuScore
                + (hw.CpuApprox ? " (approx)" : ""));
            Console.WriteLine("GPU : " + hw.GpuName);
            Console.WriteLine("      " + hw.Vram.ToString("0.##") + " GB VRAM, score " + hw.GpuScore
                + (hw.GpuApprox ? " (approx)" : ""));
            Console.WriteLine("RAM : " + hw.Ram.ToString("0.##") + " GB");
            Console.WriteLine("OS  : " + hw.OsName + ", DirectX " + hw.Dx);
            Console.WriteLine("DISK: " + hw.DiskDrive + " " + hw.DiskFree.ToString("0") + " / "
                + hw.DiskTotal.ToString("0") + " GB free");
            Console.WriteLine();

            var games = LoadDb();
            Console.WriteLine("Games: " + games.Count);
            foreach (var g in games)
            {
                var v = Logic.Eval(g, hw);
                Console.WriteLine("[" + v.Level + "] " + g.name + " -> " + v.Title + " :: " + v.Sub);
                foreach (var r in Logic.BuildRows(g, hw))
                {
                    Console.WriteLine("      " + r.Name.PadRight(20) + " min=" + r.MinSt
                        + " rec=" + r.RecSt + "  you=" + r.YouText);
                }
            }
        }

        static List<Game> LoadDb()
        {
            var games = new List<Game>();
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "games.json");
                if (File.Exists(path))
                {
                    var arr = new JavaScriptSerializer().Deserialize<List<Game>>(File.ReadAllText(path, Encoding.UTF8));
                    if (arr != null) games.AddRange(arr);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("games.json error: " + ex.Message);
            }
            return games;
        }

        static void OnlineTest(string term)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            var hw = Hardware.Scan();
            string err;
            var found = SteamWeb.Search(term, out err);
            if (err != null) { Console.WriteLine("Search error: " + err); return; }

            Console.WriteLine("Search: \"" + term + "\" -> " + found.Count);
            foreach (var f in found) Console.WriteLine("  " + f.Id + "  " + f.Name);
            if (found.Count == 0) return;

            string url;
            var g = SteamWeb.Load(found[0].Id, out url, out err);
            if (err != null) { Console.WriteLine("Load error: " + err); return; }
            if (g == null) return;

            Console.WriteLine();
            Console.WriteLine(g.name + " (" + g.year + " · " + g.genre + ")");
            Console.WriteLine("min: cpu=" + g.min.cpu + " [" + g.min.cpuScore + "]  gpu=" + g.min.gpu
                + " [" + g.min.gpuScore + "]  vram=" + g.min.vram + "  ram=" + g.min.ram
                + "  disk=" + g.min.disk + "  os=" + g.min.os);
            Console.WriteLine("rec: cpu=" + g.rec.cpu + " [" + g.rec.cpuScore + "]  gpu=" + g.rec.gpu
                + " [" + g.rec.gpuScore + "]  vram=" + g.rec.vram + "  ram=" + g.rec.ram
                + "  disk=" + g.rec.disk + "  os=" + g.rec.os);

            var v = Logic.Eval(g, hw);
            Console.WriteLine("Verdict: " + v.Title + " :: " + v.Sub);
            foreach (var r in Logic.BuildRows(g, hw))
                Console.WriteLine("      " + r.Name.PadRight(20) + " min=" + r.MinSt + " rec=" + r.RecSt
                    + "  you=" + r.YouText);
        }

        static void ScanTest()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            var db = LoadDb();
            var hw = Hardware.Scan();
            var found = GameScanner.Scan(db, delegate(string s) { Console.WriteLine("  ... " + s); });
            Console.WriteLine();
            Console.WriteLine("Найдено: " + found.Count);
            foreach (var f in found)
            {
                string tag = f.Match != null ? Logic.Eval(f.Match, hw).Title : "нет в базе";
                Console.WriteLine("* " + f.Name + " | " + GameScanner.FormatSize(f.Bytes) + " | " + f.Source
                    + " | " + f.Path + " | " + tag);
            }
        }
    }
}
