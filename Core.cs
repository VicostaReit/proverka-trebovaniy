using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using Microsoft.Win32;

namespace ReqCheck
{
    public class Req
    {
        public string cpu { get; set; }
        public int cpuScore { get; set; }
        public string gpu { get; set; }
        public int gpuScore { get; set; }
        public double vram { get; set; }
        public double ram { get; set; }
        public double disk { get; set; }
        public string os { get; set; }
    }

    public class Game
    {
        public string name { get; set; }
        public string year { get; set; }
        public string genre { get; set; }
        public Req min { get; set; }
        public Req rec { get; set; }
        public bool user { get; set; }
    }

    public enum St { Pass, Warn, Fail, Unknown }

    public static class T
    {
        public static readonly Color Bg = Color.FromArgb(13, 16, 22);
        public static readonly Color Card = Color.FromArgb(21, 26, 36);
        public static readonly Color Card2 = Color.FromArgb(29, 36, 49);
        public static readonly Color Line = Color.FromArgb(40, 48, 64);
        public static readonly Color Text = Color.FromArgb(231, 235, 243);
        public static readonly Color Muted = Color.FromArgb(138, 148, 168);
        public static readonly Color Green = Color.FromArgb(52, 211, 128);
        public static readonly Color Yellow = Color.FromArgb(245, 197, 82);
        public static readonly Color Red = Color.FromArgb(255, 96, 96);
        public static readonly Color Blue = Color.FromArgb(92, 160, 255);
    }

    public static class Fonts
    {
        public static readonly Font Title = new Font("Segoe UI Semibold", 20f);
        public static readonly Font Heading = new Font("Segoe UI Semibold", 16f);
        public static readonly Font H2 = new Font("Segoe UI Semibold", 12f);
        public static readonly Font Body = new Font("Segoe UI", 9.5f);
        public static readonly Font BodyB = new Font("Segoe UI Semibold", 9.5f);
        public static readonly Font Small = new Font("Segoe UI", 8.75f);
        public static readonly Font Tiny = new Font("Segoe UI", 8f);
        public static readonly Font Value = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font Verdict = new Font("Segoe UI Semibold", 13f);
    }

    public static class Fmt
    {
        public static string Gb(double v)
        {
            if (v <= 0) return "—";
            return v.ToString("0.#", CultureInfo.CurrentCulture) + " ГБ";
        }

        public static string Num(int v)
        {
            return v.ToString("N0", CultureInfo.CurrentCulture);
        }

        public static string CleanCpu(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Не определён";
            s = s.Replace("(R)", "").Replace("(r)", "").Replace("(TM)", "").Replace("(tm)", "");
            int at = s.IndexOf('@');
            if (at > 0) s = s.Substring(0, at);
            s = s.Replace(" CPU", "").Replace("CPU ", "").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        public static string ShortGpu(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Не определена";
            s = s.Replace("NVIDIA ", "").Replace("AMD ", "").Replace("Intel ", "");
            s = s.Replace("GeForce ", "").Replace("Radeon ", "");
            return s.Trim();
        }
    }

    public class HwItem
    {
        public string Key;
        public string Name;
        public int Score;
        public string NKey;

        public HwItem(string key, string name, int score)
        {
            Key = key;
            Name = name;
            Score = score;
            NKey = HwDb.Norm(key);
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public static class HwDb
    {
        public static readonly List<HwItem> Cpus = new List<HwItem>
        {
            new HwItem("core ultra 9 285k", "Intel Core Ultra 9 285K", 46000),
            new HwItem("core ultra 7 265k", "Intel Core Ultra 7 265K", 39000),
            new HwItem("core ultra 5 245k", "Intel Core Ultra 5 245K", 32000),
            new HwItem("i9 14900k", "Intel Core i9-14900K", 43000),
            new HwItem("i7 14700k", "Intel Core i7-14700K", 38000),
            new HwItem("i5 14600k", "Intel Core i5-14600K", 30000),
            new HwItem("ryzen 9 9950x", "AMD Ryzen 9 9950X", 46000),
            new HwItem("ryzen 7 9800x3d", "AMD Ryzen 7 9800X3D", 41000),
            new HwItem("ryzen 7 9700x", "AMD Ryzen 7 9700X", 33000),
            new HwItem("ryzen 5 9600x", "AMD Ryzen 5 9600X", 30000),
            new HwItem("ryzen 7 5700x3d", "AMD Ryzen 7 5700X3D", 24000),
            new HwItem("ryzen 5 7600x", "AMD Ryzen 5 7600X", 24500),
            new HwItem("ryzen 5 5500", "AMD Ryzen 5 5500", 16500),
            new HwItem("i5 13400", "Intel Core i5-13400", 22000),
            new HwItem("i3 12100", "Intel Core i3-12100", 12000),
            new HwItem("i9 13900k", "Intel Core i9-13900K", 42000),
            new HwItem("i7 13700k", "Intel Core i7-13700K", 34000),
            new HwItem("i7 12700k", "Intel Core i7-12700K", 27000),
            new HwItem("i7 12700", "Intel Core i7-12700", 26000),
            new HwItem("i5 14400f", "Intel Core i5-14400F", 24000),
            new HwItem("i5 13400f", "Intel Core i5-13400F", 23000),
            new HwItem("i5 12400f", "Intel Core i5-12400F", 20000),
            new HwItem("i5 12400", "Intel Core i5-12400", 19500),
            new HwItem("i9 12900k", "Intel Core i9-12900K", 33000),
            new HwItem("i7 10700k", "Intel Core i7-10700K", 17000),
            new HwItem("i7 10700", "Intel Core i7-10700", 16500),
            new HwItem("i5 10400f", "Intel Core i5-10400F", 12500),
            new HwItem("i5 10400", "Intel Core i5-10400", 12300),
            new HwItem("i5 9600k", "Intel Core i5-9600K", 12500),
            new HwItem("i7 9700k", "Intel Core i7-9700K", 14500),
            new HwItem("i7 8700k", "Intel Core i7-8700K", 13500),
            new HwItem("i7 8700", "Intel Core i7-8700", 13000),
            new HwItem("i5 8400", "Intel Core i5-8400", 9400),
            new HwItem("i3 8100", "Intel Core i3-8100", 6200),
            new HwItem("i3 10100", "Intel Core i3-10100", 8900),
            new HwItem("i7 7700k", "Intel Core i7-7700K", 8600),
            new HwItem("i7 6700", "Intel Core i7-6700", 7500),
            new HwItem("i5 7600k", "Intel Core i5-7600K", 7100),
            new HwItem("i5 6600k", "Intel Core i5-6600K", 6300),
            new HwItem("i5 6600", "Intel Core i5-6600", 6200),
            new HwItem("i7 4790", "Intel Core i7-4790", 6400),
            new HwItem("i7 4770k", "Intel Core i7-4770K", 6500),
            new HwItem("i5 4690", "Intel Core i5-4690", 5600),
            new HwItem("i5 3570k", "Intel Core i5-3570K", 4800),
            new HwItem("i5 3470", "Intel Core i5-3470", 4600),
            new HwItem("i5 2500k", "Intel Core i5-2500K", 4100),
            new HwItem("i3 3225", "Intel Core i3-3225", 2200),
            new HwItem("i3 3210", "Intel Core i3-3210", 2100),
            new HwItem("i5 750", "Intel Core i5-750", 2100),
            new HwItem("ryzen 7 7800x3d", "AMD Ryzen 7 7800X3D", 34500),
            new HwItem("ryzen 7 5800x3d", "AMD Ryzen 7 5800X3D", 25000),
            new HwItem("ryzen 7 3700x", "AMD Ryzen 7 3700X", 22700),
            new HwItem("ryzen 5 7600", "AMD Ryzen 5 7600", 24000),
            new HwItem("ryzen 5 5600", "AMD Ryzen 5 5600", 22000),
            new HwItem("ryzen 5 3600", "AMD Ryzen 5 3600", 17800),
            new HwItem("ryzen 5 2600", "AMD Ryzen 5 2600", 13200),
            new HwItem("ryzen 3 3300x", "AMD Ryzen 3 3300X", 12700),
            new HwItem("ryzen 5 1600", "AMD Ryzen 5 1600", 10600),
            new HwItem("ryzen 3 1200", "AMD Ryzen 3 1200", 6300),
            new HwItem("fx 8350", "AMD FX-8350", 6000),
            new HwItem("fx 6300", "AMD FX-6300", 4000)
        };

        public static readonly List<HwItem> Gpus = new List<HwItem>
        {
            new HwItem("rtx 5090", "NVIDIA GeForce RTX 5090", 48000),
            new HwItem("rtx 5080", "NVIDIA GeForce RTX 5080", 40000),
            new HwItem("rtx 5070 ti", "NVIDIA GeForce RTX 5070 Ti", 34000),
            new HwItem("rtx 5070", "NVIDIA GeForce RTX 5070", 29500),
            new HwItem("rtx 5060 ti", "NVIDIA GeForce RTX 5060 Ti", 25000),
            new HwItem("rtx 5060", "NVIDIA GeForce RTX 5060", 22000),
            new HwItem("rx 9070 xt", "AMD Radeon RX 9070 XT", 32000),
            new HwItem("rx 9070", "AMD Radeon RX 9070", 28500),
            new HwItem("rx 9060 xt", "AMD Radeon RX 9060 XT", 22000),
            new HwItem("rx 7600", "AMD Radeon RX 7600", 16500),
            new HwItem("arc b580", "Intel Arc B580", 19000),
            new HwItem("arc b570", "Intel Arc B570", 16000),
            new HwItem("arc a380", "Intel Arc A380", 5500),
            new HwItem("rtx 4090", "NVIDIA GeForce RTX 4090", 38000),
            new HwItem("rtx 4080", "NVIDIA GeForce RTX 4080", 32000),
            new HwItem("rtx 4070 ti", "NVIDIA GeForce RTX 4070 Ti", 28000),
            new HwItem("rtx 4070", "NVIDIA GeForce RTX 4070", 26000),
            new HwItem("rtx 4060 ti", "NVIDIA GeForce RTX 4060 Ti", 21000),
            new HwItem("rtx 4060", "NVIDIA GeForce RTX 4060", 19500),
            new HwItem("rtx 3090", "NVIDIA GeForce RTX 3090", 30000),
            new HwItem("rtx 3080", "NVIDIA GeForce RTX 3080", 24000),
            new HwItem("rtx 3070", "NVIDIA GeForce RTX 3070", 22000),
            new HwItem("rtx 3060 ti", "NVIDIA GeForce RTX 3060 Ti", 20000),
            new HwItem("rtx 3060", "NVIDIA GeForce RTX 3060", 17100),
            new HwItem("rtx 3050", "NVIDIA GeForce RTX 3050", 12800),
            new HwItem("rtx 2080 ti", "NVIDIA GeForce RTX 2080 Ti", 20000),
            new HwItem("rtx 2080", "NVIDIA GeForce RTX 2080", 18000),
            new HwItem("rtx 2070 super", "NVIDIA GeForce RTX 2070 Super", 17500),
            new HwItem("rtx 2070", "NVIDIA GeForce RTX 2070", 16100),
            new HwItem("rtx 2060 super", "NVIDIA GeForce RTX 2060 Super", 15800),
            new HwItem("rtx 2060", "NVIDIA GeForce RTX 2060", 14000),
            new HwItem("gtx 1660 super", "NVIDIA GeForce GTX 1660 Super", 12500),
            new HwItem("gtx 1660 ti", "NVIDIA GeForce GTX 1660 Ti", 11500),
            new HwItem("gtx 1660", "NVIDIA GeForce GTX 1660", 10900),
            new HwItem("gtx 1650 super", "NVIDIA GeForce GTX 1650 Super", 9200),
            new HwItem("gtx 1650", "NVIDIA GeForce GTX 1650", 7900),
            new HwItem("gtx 1080 ti", "NVIDIA GeForce GTX 1080 Ti", 18700),
            new HwItem("gtx 1080", "NVIDIA GeForce GTX 1080", 15000),
            new HwItem("gtx 1070 ti", "NVIDIA GeForce GTX 1070 Ti", 13500),
            new HwItem("gtx 1070", "NVIDIA GeForce GTX 1070", 11000),
            new HwItem("gtx 1060", "NVIDIA GeForce GTX 1060", 9100),
            new HwItem("gtx 1050 ti", "NVIDIA GeForce GTX 1050 Ti", 6300),
            new HwItem("gtx 1050", "NVIDIA GeForce GTX 1050", 4600),
            new HwItem("gtx 1630", "NVIDIA GeForce GTX 1630", 4000),
            new HwItem("gtx 980 ti", "NVIDIA GeForce GTX 980 Ti", 12500),
            new HwItem("gtx 980", "NVIDIA GeForce GTX 980", 9600),
            new HwItem("gtx 970", "NVIDIA GeForce GTX 970", 8000),
            new HwItem("gtx 960", "NVIDIA GeForce GTX 960", 5500),
            new HwItem("gtx 780", "NVIDIA GeForce GTX 780", 6500),
            new HwItem("gtx 770", "NVIDIA GeForce GTX 770", 4700),
            new HwItem("gtx 750 ti", "NVIDIA GeForce GTX 750 Ti", 3900),
            new HwItem("gtx 660", "NVIDIA GeForce GTX 660", 3000),
            new HwItem("gt 1030", "NVIDIA GeForce GT 1030", 2400),
            new HwItem("rx 7900 xtx", "AMD Radeon RX 7900 XTX", 33000),
            new HwItem("rx 7800 xt", "AMD Radeon RX 7800 XT", 27000),
            new HwItem("rx 7700 xt", "AMD Radeon RX 7700 XT", 25000),
            new HwItem("rx 6800 xt", "AMD Radeon RX 6800 XT", 23000),
            new HwItem("rx 6700 xt", "AMD Radeon RX 6700 XT", 20000),
            new HwItem("rx 6600 xt", "AMD Radeon RX 6600 XT", 17000),
            new HwItem("rx 6600", "AMD Radeon RX 6600", 15500),
            new HwItem("rx 580", "AMD Radeon RX 580", 8600),
            new HwItem("rx 570", "AMD Radeon RX 570", 7500),
            new HwItem("rx 470", "AMD Radeon RX 470", 6200),
            new HwItem("vega 64", "AMD Radeon RX Vega 64", 11000),
            new HwItem("vega 56", "AMD Radeon RX Vega 56", 10500),
            new HwItem("vega 8", "AMD Radeon Vega 8", 2000),
            new HwItem("arc a770", "Intel Arc A770", 21000),
            new HwItem("arc a750", "Intel Arc A750", 15000),
            new HwItem("iris xe", "Intel Iris Xe", 2500),
            new HwItem("uhd 630", "Intel UHD Graphics 630", 1200),
            new HwItem("hd 4000", "Intel HD Graphics 4000", 350)
        };

        static List<HwItem> _cpuSorted;
        static List<HwItem> _gpuSorted;

        public static List<HwItem> CpusSorted
        {
            get
            {
                if (_cpuSorted == null) _cpuSorted = Cpus.OrderByDescending(c => c.Key.Length).ToList();
                return _cpuSorted;
            }
        }

        public static List<HwItem> GpusSorted
        {
            get
            {
                if (_gpuSorted == null) _gpuSorted = Gpus.OrderByDescending(c => c.Key.Length).ToList();
                return _gpuSorted;
            }
        }

        public static string Norm(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char ch in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            return sb.ToString().Trim();
        }

        public static int Lookup(List<HwItem> sorted, string name, out HwItem found)
        {
            string n = " " + Norm(name) + " ";
            foreach (var it in sorted)
            {
                if (n.Contains(" " + it.NKey + " "))
                {
                    found = it;
                    return it.Score;
                }
            }
            found = null;
            return 0;
        }

        public static int CpuScore(string name) { HwItem f; return Lookup(CpusSorted, name, out f); }
        public static int GpuScore(string name) { HwItem f; return Lookup(GpusSorted, name, out f); }
    }
}
