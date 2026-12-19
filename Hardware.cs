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
    public class Hardware
    {
        public string CpuName = "Не определён";
        public int CpuCores;
        public int CpuThreads;
        public int CpuClock;
        public int CpuScore;
        public bool CpuApprox;

        public string GpuName = "Не определена";
        public int GpuScore;
        public bool GpuApprox;
        public double Vram;

        public double Ram;
        public string OsName = "Windows";
        public int Dx = 12;
        public string DiskDrive = "";
        public double DiskFree;
        public double DiskTotal;

        public string CpuShort { get { return Fmt.CleanCpu(CpuName); } }
        public string GpuShort { get { return Fmt.ShortGpu(GpuName); } }

        static int Int(object o)
        {
            if (o == null) return 0;
            try { return Convert.ToInt32(o, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        static bool IsVirtualGpu(string n)
        {
            if (string.IsNullOrEmpty(n)) return true;
            string l = n.ToLowerInvariant();
            return l.Contains("virtual") || l.Contains("basic display") || l.Contains("remote")
                || l.Contains("mirror") || l.Contains("parsec") || l.Contains("microsoft hyper-v");
        }

        public static Hardware Scan()
        {
            var h = new Hardware();
            ScanCpu(h);
            ScanRam(h);
            ScanGpu(h);
            ScanVram(h);
            ScanOs(h);
            ScanDisk(h);
            return h;
        }

        static void ScanCpu(Hardware h)
        {
            try
            {
                using (var q = new ManagementObjectSearcher(
                    "SELECT Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed FROM Win32_Processor"))
                {
                    foreach (ManagementObject mo in q.Get())
                    {
                        string name = Convert.ToString(mo["Name"]).Trim();
                        if (h.CpuName == "Не определён" && name.Length > 0) h.CpuName = name;
                        h.CpuCores += Int(mo["NumberOfCores"]);
                        h.CpuThreads += Int(mo["NumberOfLogicalProcessors"]);
                        int clk = Int(mo["MaxClockSpeed"]);
                        if (clk > h.CpuClock) h.CpuClock = clk;
                        mo.Dispose();
                    }
                }
            }
            catch { }

            if (h.CpuCores <= 0) h.CpuCores = Math.Max(1, h.CpuThreads / 2);
            if (h.CpuThreads <= 0) h.CpuThreads = Math.Max(1, h.CpuCores);

            h.CpuScore = HwDb.CpuScore(h.CpuName);
            if (h.CpuScore <= 0)
            {
                h.CpuApprox = true;
                h.CpuScore = Math.Max(1200, h.CpuThreads * 900);
            }
        }

        static void ScanRam(Hardware h)
        {
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject mo in q.Get())
                    {
                        h.Ram = Convert.ToDouble(mo["TotalPhysicalMemory"], CultureInfo.InvariantCulture) / 1073741824.0;
                        mo.Dispose();
                    }
                }
            }
            catch { }
            if (h.Ram <= 0) h.Ram = 0;
        }

        static void ScanGpu(Hardware h)
        {
            int best = 0;
            string bestName = null;
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name,AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in q.Get())
                    {
                        string n = Convert.ToString(mo["Name"]).Trim();
                        long adapterRam = 0;
                        try { adapterRam = Convert.ToInt64(mo["AdapterRAM"], CultureInfo.InvariantCulture); }
                        catch { }
                        mo.Dispose();
                        if (IsVirtualGpu(n)) continue;

                        int sc = HwDb.GpuScore(n);
                        if (sc > best)
                        {
                            best = sc;
                            bestName = n;
                            h.GpuScore = sc;
                            h.GpuApprox = false;
                        }
                        else if (bestName == null && sc == 0)
                        {
                            bestName = n;
                            h.GpuScore = 0;
                            h.GpuApprox = true;
                        }
                    }
                }
            }
            catch { }

            if (bestName != null) h.GpuName = bestName;
            else h.GpuApprox = true;
        }

        static void ScanVram(Hardware h)
        {
            long max = 0;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (key != null)
                    {
                        foreach (string sub in key.GetSubKeyNames())
                        {
                            if (sub.Length == 0 || !char.IsDigit(sub[0])) continue;
                            using (var sk = key.OpenSubKey(sub))
                            {
                                if (sk == null) continue;
                                object v = sk.GetValue("HardwareInformation.qwMemorySize");
                                if (v != null)
                                {
                                    try
                                    {
                                        long q = Convert.ToInt64(v, CultureInfo.InvariantCulture);
                                        if (q > max) max = q;
                                    }
                                    catch { }
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (var q = new ManagementObjectSearcher("SELECT AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in q.Get())
                    {
                        long v = 0;
                        try { v = Convert.ToInt64(mo["AdapterRAM"], CultureInfo.InvariantCulture); }
                        catch { }
                        mo.Dispose();
                        if (v > max) max = v;
                    }
                }
            }
            catch { }

            h.Vram = max > 0 ? max / 1073741824.0 : 0;
        }

        static void ScanOs(Hardware h)
        {
            string caption = "";
            try
            {
                using (var q = new ManagementObjectSearcher(
                    "SELECT Caption,OSArchitecture FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject mo in q.Get())
                    {
                        caption = Convert.ToString(mo["Caption"]).Trim();
                        mo.Dispose();
                    }
                }
            }
            catch { }

            if (caption.Length > 0)
            {
                caption = caption.Replace("Microsoft ", "").Replace("Майкрософт ", "");
                h.OsName = caption;
            }

            if (caption.Contains("Windows 11") || caption.Contains("Windows 10")) h.Dx = 12;
            else if (caption.Contains("Windows 8")) h.Dx = 11;
            else if (caption.Contains("Windows 7")) h.Dx = 11;
            else h.Dx = 10;
        }

        static void ScanDisk(Hardware h)
        {
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed) continue;
                    if (!d.IsReady) continue;
                    long free = d.AvailableFreeSpace;
                    if (free > h.DiskFree)
                    {
                        h.DiskDrive = d.Name.TrimEnd('\\');
                        h.DiskFree = free / 1073741824.0;
                        h.DiskTotal = d.TotalSize / 1073741824.0;
                    }
                }
            }
            catch { }
        }
    }

    public class Row
    {
        public string Name = "";
        public string MinText = "";
        public string RecText = "";
        public string YouText = "";
        public St MinSt;
        public St RecSt;
    }

    public class Verdict
    {
        public int Level;
        public string Title = "";
        public string Sub = "";
    }

    public static class Logic
    {
        static St ScoreSt(int actual, int req)
        {
            if (req <= 0) return St.Pass;
            if (actual <= 0) return St.Unknown;
            if (actual >= req) return St.Pass;
            if (actual >= req * 0.9) return St.Warn;
            return St.Fail;
        }

        static St VramSt(double actual, double req)
        {
            if (req <= 0) return St.Pass;
            if (actual <= 0) return St.Unknown;
            if (actual + 0.01 >= req) return St.Pass;
            if (actual >= req * 0.75) return St.Warn;
            return St.Fail;
        }

        static St RamSt(double actual, double req)
        {
            if (req <= 0) return St.Pass;
            if (actual <= 0) return St.Unknown;
            if (actual >= req) return St.Pass;
            if (actual >= req * 0.9) return St.Warn;
            return St.Fail;
        }

        static St DiskSt(double actual, double req)
        {
            if (req <= 0) return St.Pass;
            if (actual <= 0) return St.Unknown;
            if (actual >= req) return St.Pass;
            if (actual >= req * 0.92) return St.Warn;
            return St.Fail;
        }

        static St OsSt(string actual, string req)
        {
            if (string.IsNullOrEmpty(req)) return St.Pass;
            if (string.IsNullOrEmpty(actual)) return St.Unknown;
            if (actual.Contains("Windows 10") || actual.Contains("Windows 11")) return St.Pass;
            if (actual.Contains("Windows 8") || actual.Contains("Windows 7")) return St.Warn;
            return St.Unknown;
        }

        static Row MakeRow(string name, string min, string rec, string you, St ms, St rs)
        {
            var r = new Row();
            r.Name = name;
            r.MinText = string.IsNullOrEmpty(min) ? "—" : min;
            r.RecText = string.IsNullOrEmpty(rec) ? "—" : rec;
            r.YouText = string.IsNullOrEmpty(you) ? "—" : you;
            r.MinSt = ms;
            r.RecSt = rs;
            return r;
        }

        public static List<Row> BuildRows(Game g, Hardware h)
        {
            var rows = new List<Row>();
            if (g == null || h == null) return rows;

            Req mn = g.min ?? new Req();
            Req rc = g.rec ?? g.min ?? new Req();

            string cpuYou = h.CpuShort + (h.CpuApprox ? " (≈)" : "");
            rows.Add(MakeRow("Процессор", mn.cpu, rc.cpu, cpuYou,
                ScoreSt(h.CpuScore, mn.cpuScore), ScoreSt(h.CpuScore, rc.cpuScore)));

            string gpuYou = h.GpuShort + (h.GpuApprox && h.GpuScore > 0 ? " (≈)" : "");
            rows.Add(MakeRow("Видеокарта", mn.gpu, rc.gpu, gpuYou,
                ScoreSt(h.GpuScore, mn.gpuScore), ScoreSt(h.GpuScore, rc.gpuScore)));

            rows.Add(MakeRow("Видеопамять", Fmt.Gb(mn.vram), Fmt.Gb(rc.vram), Fmt.Gb(h.Vram),
                VramSt(h.Vram, mn.vram), VramSt(h.Vram, rc.vram)));

            rows.Add(MakeRow("Оперативная память", Fmt.Gb(mn.ram), Fmt.Gb(rc.ram), Fmt.Gb(h.Ram),
                RamSt(h.Ram, mn.ram), RamSt(h.Ram, rc.ram)));

            string diskYou = h.DiskFree > 0
                ? h.DiskFree.ToString("0", CultureInfo.CurrentCulture) + " ГБ свободно (" + h.DiskDrive + ")"
                : "Неизвестно";
            rows.Add(MakeRow("Диск", Fmt.Gb(mn.disk), Fmt.Gb(rc.disk), diskYou,
                DiskSt(h.DiskFree, mn.disk), DiskSt(h.DiskFree, rc.disk)));

            string osReq = string.IsNullOrEmpty(mn.os) ? "Windows 10" : mn.os;
            string osRec = string.IsNullOrEmpty(rc.os) ? osReq : rc.os;
            rows.Add(MakeRow("Система", osReq, osRec, h.OsName + " • DirectX " + h.Dx,
                OsSt(h.OsName, osReq), OsSt(h.OsName, osRec)));

            return rows;
        }

        public static Verdict Eval(Game g, Hardware h)
        {
            var v = new Verdict();
            var rows = BuildRows(g, h);

            var fails = rows.Where(r => r.MinSt == St.Fail).ToList();
            var warns = rows.Where(r => r.MinSt == St.Warn).ToList();
            bool unknown = rows.Any(r => r.MinSt == St.Unknown);

            if (fails.Count > 0)
            {
                v.Level = 1;
                v.Title = "Не запустится";
                v.Sub = "Не хватает: " + string.Join(", ", fails.Select(r => r.Name.ToLowerInvariant()).ToArray());
                return v;
            }
            if (unknown)
            {
                v.Level = 0;
                v.Title = "Нужна проверка";
                v.Sub = "Не удалось определить один из компонентов ПК";
                return v;
            }
            if (warns.Count > 0)
            {
                v.Level = 2;
                v.Title = "Запустится на минимальных";
                v.Sub = "На пределе: " + string.Join(", ", warns.Select(r => r.Name.ToLowerInvariant()).ToArray());
                return v;
            }

            bool recOk = rows.All(r => r.RecSt == St.Pass);
            if (recOk)
            {
                v.Level = 4;
                v.Title = "Запустится на высоких";
                v.Sub = "Выполнены все рекомендуемые требования";
            }
            else
            {
                v.Level = 3;
                v.Title = "Запустится на средних";
                v.Sub = "Минимум пройден, но до рекомендуемых настроек не хватает";
            }
            return v;
        }

        public static System.Drawing.Color LevelColor(int level)
        {
            if (level == 1) return T.Red;
            if (level == 2) return T.Yellow;
            if (level == 3) return T.Green;
            if (level == 4) return Color.FromArgb(74, 222, 128);
            return T.Blue;
        }

        public static string LevelTag(int level)
        {
            if (level == 1) return "не пойдёт";
            if (level == 2) return "на пределе";
            if (level == 3) return "средние";
            if (level == 4) return "высокие";
            return "?";
        }

        public static Color StColor(St s)
        {
            if (s == St.Fail) return T.Red;
            if (s == St.Warn) return T.Yellow;
            if (s == St.Unknown) return T.Muted;
            return T.Green;
        }
    }
}
