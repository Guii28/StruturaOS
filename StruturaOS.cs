// StruturaOS - a tiny macOS-style top bar, Dock and Spotlight for Windows 10/11. MIT licensed.
// Single file, no dependencies: compiles with the C# compiler that ships with Windows (see build.ps1).
// It does NOT inject into Explorer. It only hides the taskbar while running and restores it on exit.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;
using Shapes = System.Windows.Shapes;

namespace StruturaOS
{
    // ------------------------------------------------------------------ native
    static class N
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint msg; public uint edge; public RECT rc; public IntPtr lParam; }
        [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Anim; }
        [StructLayout(LayoutKind.Sequential)] struct WCAD { public int Attr; public IntPtr Data; public int Size; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObj, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr min, IntPtr max);
        [StructLayout(LayoutKind.Sequential)] public struct SPS { public byte AC, Flag, Life, Saver; public int LifeTime, Full; }
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SPS s);
        public delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SHFO { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr maps; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFO op);
        public static void Recycle(string[] files) { try { SHFO o = new SHFO(); o.func = 3; o.from = string.Join("\0", files) + "\0\0"; o.flags = 0x40 | 0x10 | 0x4; SHFileOperation(ref o); } catch { } }
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] public static extern IntPtr GetClassLongPtr(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WCAD d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutS(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr res);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] public struct DTP { public int Flags; public RECT Dest, Src; public byte Opacity; public int Visible, OnlyClient; }
        [StructLayout(LayoutKind.Sequential)] public struct WINPL { public int Len, Flags, ShowCmd; public POINT Min, Max; public RECT Normal; }
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref WINPL p);
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DTP p);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("shell32.dll")] public static extern uint SHAppBarMessage(uint msg, ref APPBARDATA d);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acc, bool inh, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int n);

        public static long Style(IntPtr h, int idx) { return GetLongPtr(h, idx).ToInt64(); }
        public static void SetStyle(IntPtr h, int idx, long v) { SetLongPtr(h, idx, new IntPtr(v)); }
        public static void ToolStyle(IntPtr h) { SetStyle(h, -20, Style(h, -20) | 0x80 | 0x08000000); } // TOOLWINDOW | NOACTIVATE
        public static uint Abgr(int a, int r, int g, int b) { return (uint)((a << 24) | (b << 16) | (g << 8) | r); }
        public static void Blur(IntPtr h, uint abgr)
        {
            ACCENT a = new ACCENT(); a.State = 4; a.Flags = 2; a.Color = abgr;
            int sz = Marshal.SizeOf(a); IntPtr p = Marshal.AllocHGlobal(sz); Marshal.StructureToPtr(a, p, false);
            WCAD d = new WCAD(); d.Attr = 19; d.Data = p; d.Size = sz; SetWindowCompositionAttribute(h, ref d); Marshal.FreeHGlobal(p);
        }
        public static string ExePath(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return "";
            try { StringBuilder sb = new StringBuilder(1024); int n = sb.Capacity; if (QueryFullProcessImageName(h, 0, sb, ref n)) return sb.ToString(); }
            finally { CloseHandle(h); }
            return "";
        }
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, out RECT r, uint c);
        public static bool IsTopmost(IntPtr h) { return ((long)GetLongPtr(h, -20) & 0x8) != 0; }
        public static void Place(IntPtr h, int x, int y, int w, int hh) { SetWindowPos(h, new IntPtr(-1), x, y, w, hh, 0x10 | 0x40); }
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool alt);
        public static void Focus(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, 9); else ShowWindow(h, 5);
            IntPtr fg = GetForegroundWindow(); uint dummy, fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out dummy), me = GetCurrentThreadId();
            bool joined = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
            try
            {
                keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0x12, 0, 2, UIntPtr.Zero); // ALT tap lets us take the foreground
                BringWindowToTop(h); SetForegroundWindow(h);
            }
            finally { if (joined) AttachThreadInput(me, fgThread, false); }
            if (GetForegroundWindow() != h) SwitchToThisWindow(h, true);
        }
    }

    // ------------------------------------------------------------------ config
    class Pin { public string Name = "", Path = "", Args = "", Match = ""; }

    static class Cfg
    {
        public static string Dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StruturaOS");
        public static int Size = 44, Mag = 72, Margin = 6; public static bool AutoHide, Notch;
        public static string Anim = "normal";
        public static void ApplyAnim() { Genie.Speed = Anim == "fast" ? 0.6 : Anim == "slow" ? 1.6 : 1.0; }
        public static bool HideTaskbar = true;
        public static string Hotkey = "alt+space";
        public static List<Pin> Pins = new List<Pin>();

        public static void Load()
        {
            Directory.CreateDirectory(Dir);
            string f = System.IO.Path.Combine(Dir, "config.txt");
            if (!File.Exists(f)) File.WriteAllText(f, "# StruturaOS settings\r\nsize=44\r\nmagnified=72\r\ndock_margin=6\r\ndock_autohide=0\r\nnotch=0\r\nhide_taskbar=1\r\nhotkey=alt+space\r\ngenie=normal\r\n");
            foreach (string raw in File.ReadAllLines(f))
            {
                string l = raw.Trim(); if (l.StartsWith("#") || l.IndexOf('=') < 0) continue;
                string k = l.Substring(0, l.IndexOf('=')).Trim().ToLower(), v = l.Substring(l.IndexOf('=') + 1).Trim(); int n;
                if (k == "size" && int.TryParse(v, out n)) Size = Math.Max(32, Math.Min(96, n));
                else if (k == "magnified" && int.TryParse(v, out n)) Mag = Math.Max(Size, Math.Min(160, n));
                else if (k == "hide_taskbar") HideTaskbar = v != "0"; else if (k == "dock_autohide") AutoHide = v == "1"; else if (k == "notch") Notch = v == "1"; else if (k == "dock_margin" && int.TryParse(v, out n)) Margin = Math.Max(0, Math.Min(60, n));
                else if (k == "hotkey") Hotkey = v.ToLower();
                else if (k == "genie") { string g = v.ToLower(); Anim = g == "off" || g == "fast" || g == "slow" ? g : "normal"; }
            }
            string d = System.IO.Path.Combine(Dir, "dock.txt");
            try { if (File.Exists(d) && new FileInfo(d).Length < 10 && File.Exists(d + ".bak")) File.Copy(d + ".bak", d, true); else if (!File.Exists(d) && File.Exists(d + ".bak")) File.Copy(d + ".bak", d); } catch { }
            if (!File.Exists(d)) File.WriteAllText(d, DefaultPins());
            Pins.Clear();
            foreach (string raw in File.ReadAllLines(d))
            {
                string l = raw.Trim(); if (l.Length == 0 || l.StartsWith("#")) continue;
                string[] p = l.Split('|'); Pin pin = new Pin();
                pin.Name = p[0].Trim(); pin.Path = p.Length > 1 ? p[1].Trim() : ""; pin.Args = p.Length > 2 ? p[2].Trim() : ""; pin.Match = p.Length > 3 ? p[3].Trim() : "";
                Pins.Add(pin);
            }
            ApplyAnim();
        }
        public static void SaveConfig()
        {
            File.WriteAllText(System.IO.Path.Combine(Dir, "config.txt"), "# StruturaOS settings (restart after editing)\r\nsize=" + Size + "\r\nmagnified=" + Mag + "\r\ndock_margin=" + Margin + "\r\ndock_autohide=" + (AutoHide ? 1 : 0) + "\r\nnotch=" + (Notch ? 1 : 0) + "\r\nhide_taskbar=" + (HideTaskbar ? 1 : 0) + "\r\nhotkey=" + Hotkey + "\r\ngenie=" + Anim + "\r\n");
        }
        public static void SavePins()
        {
            StringBuilder sb = new StringBuilder("# Name|Path or shell:AppsFolder id|Arguments|Match (process name, or window title for Store apps)\r\n");
            foreach (Pin p in Pins) sb.Append(p.Name + "|" + p.Path + "|" + p.Args + "|" + p.Match + "\r\n");
            string f = System.IO.Path.Combine(Dir, "dock.txt"), tmp = f + ".tmp";
            try { File.WriteAllText(tmp, sb.ToString()); if (File.Exists(f)) File.Copy(f, f + ".bak", true); if (File.Exists(f)) File.Delete(f); File.Move(tmp, f); }
            catch { try { File.WriteAllText(f, sb.ToString()); } catch { } }
        }
        static string DefaultPins()
        {
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            StringBuilder sb = new StringBuilder("# Name|Path or shell:AppsFolder id|Arguments|Match (process name, or window title for Store apps)\r\n");
            sb.Append("Explorer|C:\\Windows\\explorer.exe||\r\n");
            string edge = System.IO.Path.Combine(pf86, "Microsoft\\Edge\\Application\\msedge.exe");
            if (File.Exists(edge)) sb.Append("Edge|" + edge + "||\r\n");
            string chrome = System.IO.Path.Combine(pf, "Google\\Chrome\\Application\\chrome.exe");
            if (File.Exists(chrome)) sb.Append("Chrome|" + chrome + "||\r\n");
            sb.Append("Terminal|shell:AppsFolder\\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App||WindowsTerminal\r\n");
            sb.Append("Notepad|C:\\Windows\\notepad.exe||Notepad\r\n");
            sb.Append("Calculator|shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App||Calculator\r\n");
            sb.Append("Settings|shell:AppsFolder\\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel||Settings\r\n");
            return sb.ToString();
        }
    }

    // ------------------------------------------------------------------ taskbar (hide/restore)
    static class Taskbar
    {
        static string StateFile { get { return System.IO.Path.Combine(Cfg.Dir, "taskbar.state"); } }
        static uint State(IntPtr tray, uint msg, uint val)
        {
            N.APPBARDATA d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = tray; d.lParam = new IntPtr(val); return N.SHAppBarMessage(msg, ref d);
        }
        public static void Hide()
        {
            IntPtr tray = N.FindWindow("Shell_TrayWnd", null); if (tray == IntPtr.Zero) return;
            if (!File.Exists(StateFile)) { Directory.CreateDirectory(Cfg.Dir); File.WriteAllText(StateFile, State(tray, 4, 0).ToString()); }
            State(tray, 10, (uint)(State(tray, 4, 0) | 1)); // ABS_AUTOHIDE: frees the work area
            Keep();
        }
        public static void Keep() // called repeatedly: keeps the (auto-hidden) taskbar out of sight
        {
            IntPtr tray = N.FindWindow("Shell_TrayWnd", null); if (tray != IntPtr.Zero && N.IsWindowVisible(tray)) N.ShowWindow(tray, 0);
            IntPtr sec = IntPtr.Zero; while ((sec = N.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) N.ShowWindow(sec, 0);
        }
        public static void Restore()
        {
            uint prev = 2; uint v;
            try { if (File.Exists(StateFile) && uint.TryParse(File.ReadAllText(StateFile).Trim(), out v)) prev = v & ~1u; } catch { }
            IntPtr tray = N.FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero) { N.ShowWindow(tray, 8); State(tray, 10, prev); }
            IntPtr sec = IntPtr.Zero; while ((sec = N.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) N.ShowWindow(sec, 8);
            try { File.Delete(StateFile); } catch { }
        }
    }

    static class AppBar
    {
        public static uint Msg = N.RegisterWindowMessage("StruturaOSAppBar");
        public static N.RECT Dock(IntPtr h, bool top, int thick, bool register)
        {
            N.APPBARDATA d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = h; d.msg = Msg;
            if (register) N.SHAppBarMessage(0, ref d);
            int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1);
            d.edge = top ? 1u : 3u; d.rc.L = 0; d.rc.R = sw; d.rc.T = 0; d.rc.B = sh;
            if (top) { d.rc.B = thick; N.SHAppBarMessage(2, ref d); d.rc.B = d.rc.T + thick; } else { d.rc.T = sh - thick; d.rc.B = sh; }
            N.SHAppBarMessage(3, ref d);
            return d.rc;
        }
        public static void Remove(IntPtr h) { N.APPBARDATA d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = h; N.SHAppBarMessage(1, ref d); }
    }

    // ------------------------------------------------------------------ icons
    static class Icons
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(N.SIZE size, int flags, out IntPtr phbm); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);

        public const double F = 112.0 / 96.0; // baked bitmap is 176px, the plate inside it is 150px
        static Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>(); // window icons are keyed by hwnd, so the cache is capped

        public static ImageSource Get(string name, string path)
        {
            string key = name + "|" + path; ImageSource s;
            if (cache.TryGetValue(key, out s)) return s;
            s = Custom(name) ?? Builtin(name) ?? Plate(Shell(path), name); cache[key] = s; return s;
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore { [PreserveSig] int GetCount(out uint c); [PreserveSig] int GetAt(uint i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out PROPVARIANT v); [PreserveSig] int SetValue(ref PKEY k, ref PROPVARIANT v); [PreserveSig] int Commit(); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PKEY { public Guid fmtid; public uint pid; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, out IPropertyStore ppv);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);
        static Dictionary<long, string> aumidCache = new Dictionary<long, string>();
        public static string Aumid(IntPtr h)
        {
            string r; if (aumidCache.TryGetValue(h.ToInt64(), out r)) return r; r = "";
            try
            {
                Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); IPropertyStore ps;
                if (SHGetPropertyStoreForWindow(h, ref iid, out ps) == 0 && ps != null)
                {
                    PKEY k = new PKEY(); k.fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); k.pid = 5; PROPVARIANT v;
                    if (ps.GetValue(ref k, out v) == 0) { if (v.vt == 31 && v.p != IntPtr.Zero) r = Marshal.PtrToStringUni(v.p) ?? ""; PropVariantClear(ref v); }
                    Marshal.ReleaseComObject(ps);
                }
            }
            catch { }
            if (aumidCache.Count > 400) aumidCache.Clear(); aumidCache[h.ToInt64()] = r; return r;
        }
        // the logo a Store package declares in its manifest (Square44x44Logo): the real app logo, not the generic exe icon
        static BitmapSource PackageLogo(string exe)
        {
            try
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(exe, @"(?i)^(.*\\WindowsApps\\[^\\]+)\\");
                if (!m.Success) return null; string dir = m.Groups[1].Value, mf = System.IO.Path.Combine(dir, "AppxManifest.xml"); if (!File.Exists(mf)) return null;
                System.Text.RegularExpressions.Match lg = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(mf), "Square44x44Logo=\"([^\"]+)\""); if (!lg.Success) return null;
                string rel = lg.Groups[1].Value.Replace('/', '\\'), folder = System.IO.Path.Combine(dir, System.IO.Path.GetDirectoryName(rel) ?? ""), bn = System.IO.Path.GetFileNameWithoutExtension(rel);
                if (!Directory.Exists(folder)) return null; string[] files = Directory.GetFiles(folder, bn + "*.png"); if (files.Length == 0) return null;
                string[] pref = { "targetsize-256", "targetsize-128", "scale-400", "targetsize-96", "scale-200", "targetsize-64", "targetsize-48", "scale-100" }; string best = null;
                foreach (string k in pref) { foreach (string f in files) { string n = System.IO.Path.GetFileName(f).ToLower(); if (n.Contains(k) && !n.Contains("altform")) { best = f; break; } } if (best != null) break; }
                if (best == null) best = files[0];
                BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(best); b.EndInit(); b.Freeze(); return b;
            }
            catch { return null; }
        }
        // when a Store app is pinned by id, keep its real logo as a custom icon so the pin looks right even when it is not running
        public static void SaveLogo(string name, string exe)
        {
            try
            {
                BitmapSource b = PackageLogo(exe); if (b == null) return; string d = System.IO.Path.Combine(Cfg.Dir, "icons"); Directory.CreateDirectory(d);
                PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using (FileStream fs = File.Create(System.IO.Path.Combine(d, name + ".png"))) enc.Save(fs);
            }
            catch { }
        }
        // icon for a running app: custom/builtin first, then the real logo (Store apps via their AppUserModelID), then the exe icon, then the window icon
        public static ImageSource ForApp(string name, string exe, IntPtr h)
        {
            string key = "a|" + name + "|" + exe + "|" + (exe.Length == 0 ? h.ToInt64().ToString() : ""); ImageSource s;
            if (cache.TryGetValue(key, out s)) return s;
            s = Custom(name) ?? Builtin(name);
            if (s == null)
            {
                BitmapSource b = null; bool store = exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0 || exe.Length == 0;
                if (store && exe.Length > 0) b = PackageLogo(exe); if (b == null && store) { string a = Aumid(h); if (a.Length > 0) b = Shell("shell:AppsFolder\\" + a); }
                if (b == null && exe.Length > 0) b = Shell(exe);
                if (b == null) b = FromWindow(h);
                s = Plate(b, name);
            }
            cache[key] = s; return s;
        }
        public static ImageSource ForWindow(IntPtr h, string name)
        {
            if (cache.Count > 300) cache.Clear(); string key = "w" + h.ToInt64(); ImageSource s;
            if (cache.TryGetValue(key, out s)) return s;
            s = Plate(FromWindow(h), name); cache[key] = s; return s;
        }
        static ImageSource Custom(string name)
        {
            try
            {
                string f = System.IO.Path.Combine(Cfg.Dir, "icons\\" + name + ".png");
                if (!File.Exists(f)) return null;
                BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze();
                return Draw(delegate (DrawingContext dc) { dc.DrawImage(b, new Rect(2, 2, 60, 60)); });
            }
            catch { return null; }
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIcons(string file, int idx, int cx, int cy, IntPtr[] icons, uint[] ids, uint n, uint flags);
        static BitmapSource FromExe(string path)
        {
            try
            {
                if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
                IntPtr[] h = new IntPtr[1]; uint[] id = new uint[1];
                if (PrivateExtractIcons(path, 0, 128, 128, h, id, 1, 0) < 1 || h[0] == IntPtr.Zero) return null;
                BitmapSource b = Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); N.DestroyIcon(h[0]); b.Freeze(); return b;
            }
            catch { return null; }
        }
        public static BitmapSource Shell(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            BitmapSource ex = FromExe(path); if (ex != null) return ex;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f) != 0) return null;
                N.SIZE sz; sz.cx = 128; sz.cy = 128; IntPtr hbm;
                if (f.GetImage(sz, 0x4, out hbm) != 0 || hbm == IntPtr.Zero) return null;
                BitmapSource b = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                N.DeleteObject(hbm); b.Freeze(); return b;
            }
            catch { return null; }
        }
        public static BitmapSource FromWindow(IntPtr h)
        {
            try
            {
                IntPtr res; N.SendMessageTimeout(h, 0x7F, new IntPtr(1), IntPtr.Zero, 2, 100, out res);
                IntPtr ic = res; if (ic == IntPtr.Zero) ic = N.GetClassLongPtr(h, -14);
                if (ic == IntPtr.Zero) return null;
                BitmapSource b = Imaging.CreateBitmapSourceFromHIcon(ic, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b;
            }
            catch { return null; }
        }

        // ---- drawing helpers (everything is drawn on a 64-unit grid and baked once into a 176px bitmap)
        static ImageSource Draw(Action<DrawingContext> a)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen()) { dc.PushTransform(new MatrixTransform(1.6, 0, 0, 1.6, 4.8, 4.8)); a(dc); dc.Pop(); }
            RenderTargetBitmap rtb = new RenderTargetBitmap(112, 112, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        static Brush Grad(string a, string b) { LinearGradientBrush g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); g.Freeze(); return g; }
        static Brush Solid(string c) { SolidColorBrush s = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); s.Freeze(); return s; }
        static Pen Stroke(string c, double w) { Pen p = new Pen(Solid(c), w); p.StartLineCap = PenLineCap.Round; p.EndLineCap = PenLineCap.Round; p.LineJoin = PenLineJoin.Round; p.Freeze(); return p; }
        static Geometry G(string d) { Geometry g = Geometry.Parse(d); g.Freeze(); return g; }
        static void Shadow(DrawingContext dc, bool plate)
        {
            if (!plate) return;
            for (int i = 1; i <= 5; i++) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(13, 0, 0, 0)), null, new Rect(2 - i * 0.55, 2.8 - i * 0.35, 60 + i * 1.1, 60 + i * 1.1), 13.4 + i * 0.5, 13.4 + i * 0.5);
        }
        static void PlateRect(DrawingContext dc, Brush fill)
        {
            Shadow(dc, true); dc.DrawRoundedRectangle(fill, new Pen(new SolidColorBrush(Color.FromArgb(36, 0, 0, 0)), 0.35), new Rect(2, 2, 60, 60), 13.4, 13.4);
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 0.5), new Rect(2.4, 2.4, 59.2, 59.2), 13, 13);
        }
        // fraction of the icon's pixels that are opaque: ~0.9+ for an icon that is already a rounded square, ~0.78 for a round logo
        static double Coverage(BitmapSource b)
        {
            try
            {
                BitmapSource c = b.Format == PixelFormats.Bgra32 ? b : new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
                int w = c.PixelWidth, h = c.PixelHeight; byte[] px = new byte[w * h * 4]; c.CopyPixels(px, w * 4, 0); long n = 0;
                for (int k = 3; k < px.Length; k += 4) if (px[k] > 128) n++;
                return (double)n / (w * h);
            }
            catch { return 0; }
        }
        static ImageSource Plate(BitmapSource raw, string name)
        {
            if (raw == null) return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#8A93AB", "#4A5170"));
                FormattedText t = new FormattedText((name.Length > 0 ? name.Substring(0, 1) : "?").ToUpper(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 30, Brushes.White);
                dc.DrawText(t, new Point(32 - t.Width / 2, 32 - t.Height / 2));
            });
            bool plated = Coverage(raw) >= 0.86; // already a rounded-square icon: show it as is, same size as every other plate
            return Draw(delegate (DrawingContext dc)
            {
                if (plated) { Shadow(dc, true); dc.DrawImage(raw, new Rect(2, 2, 60, 60)); }
                else dc.DrawImage(raw, new Rect(3, 3, 58, 58)); // round logos (Chrome, Edge...) show as they are, no plate
            });
        }
        static ImageSource Builtin(string name)
        {
            string n = name.ToLower();
            if (n.Contains("explorer")) return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#7CD4FF", "#1C6FE6"));
                dc.PushClip(new RectangleGeometry(new Rect(2, 2, 60, 60), 13.4, 13.4)); dc.DrawGeometry(Solid("#F0F8FF"), null, G("M32 2H2V62H32Z")); dc.Pop();
                dc.DrawGeometry(null, Stroke("#10284D", 3.4), G("M23 18v10M41 18v10")); dc.DrawGeometry(null, Stroke("#10284D", 2.6), G("M32 22v14l-3 2"));
                dc.DrawGeometry(null, Stroke("#10284D", 3.2), G("M17 43q15 11 30 0"));
            });
            if (n.Contains("terminal") || n.Contains("powershell") || n.Contains("command prompt") || n == "cmd") return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#4B4B4F", "#0E0E10")); dc.DrawGeometry(null, Stroke("#FFFFFF", 4.5), G("M15 22l12 10-12 10")); dc.DrawGeometry(null, Stroke("#FFFFFF", 4.5), G("M33 44h17"));
            });
            if (n.Contains("calculator")) return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#5C5C60", "#262628")); dc.DrawRoundedRectangle(Solid("#C7D0BF"), null, new Rect(10, 10, 44, 14), 3, 3);
                for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) dc.DrawRoundedRectangle(Solid(c == 3 ? "#FF9F0A" : "#8A8A8E"), null, new Rect(11.5 + c * 10, 29 + r * 9, 8, 6.5), 2, 2);
            });
            if (n == "settings" || n.Contains("system settings")) return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#E4E4E9", "#9A9AA1"));
                StreamGeometry gg = new StreamGeometry();
                using (StreamGeometryContext c = gg.Open())
                {
                    int teeth = 8; bool first = true;
                    for (int k = 0; k < teeth * 4; k++)
                    {
                        double a = (k - 0.5) * Math.PI * 2 / (teeth * 4); double r = (k % 4 == 1 || k % 4 == 2) ? 25 : 20.5; 
                        Point pt = new Point(32 + r * Math.Cos(a), 32 + r * Math.Sin(a));
                        if (first) { c.BeginFigure(pt, true, true); first = false; } else c.LineTo(pt, true, true);
                    }
                }
                gg.Freeze();
                dc.DrawGeometry(Grad("#6B6B73", "#35353B"), null, gg);
                dc.DrawEllipse(Grad("#CDCDD3", "#8E8E95"), null, new Point(32, 32), 11.5, 11.5);
                dc.DrawEllipse(Grad("#4A4A50", "#2A2A2F"), null, new Point(32, 32), 6, 6);
            });
            if (n.Contains("notepad") || n == "notes") return Draw(delegate (DrawingContext dc)
            {
                PlateRect(dc, Grad("#FFFFFF", "#F0F0F2")); dc.PushClip(new RectangleGeometry(new Rect(2, 2, 60, 60), 13.4, 13.4)); dc.DrawRectangle(Solid("#FFCF3F"), null, new Rect(2, 2, 60, 20)); dc.Pop();
                dc.DrawGeometry(null, Stroke("#D6D6DA", 2.4), G("M12 34h40M12 44h40M12 54h24"));
            });
            if (n.Contains("recycle") || n.Contains("trash")) return Draw(delegate (DrawingContext dc)
            {
                dc.DrawGeometry(Grad("#F6F8FA", "#B6BCC4"), new Pen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), 0.6), G("M14 16h36l-3 42a4 4 0 0 1-4 3H21a4 4 0 0 1-4-3z"));
                dc.DrawGeometry(null, Stroke("#AEB4BC", 5), G("M10 14h44")); dc.DrawGeometry(null, Stroke("#9AA1AA", 2.4), G("M24 22l1 32M32 22v32M40 22l-1 32"));
            });
            return null;
        }
    }

    // ------------------------------------------------------------------ model
    class WinInfo { public IntPtr H; public string Title = "", Exe = "", Proc = "", Cls = ""; public uint Pid; public bool Afh; }
    class Entry
    {
        public string Name = "", Path = "", Args = "", Match = ""; public bool Pinned, Trash, Sep; public Pin P;
        public List<WinInfo> Wins = new List<WinInfo>(); public ImageSource Icon;
    }

    static class Sh
    {
        public static bool Light, Snapshot, Hidden;
        public static double Scale = 1;
        public static bool GenieOn { get { return Cfg.Anim != "off"; } }
        public static bool Disabled;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AutoStart { get { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("StruturaOS") != null; } catch { return false; } } }
        public static void SetAutoStart(bool on) { try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (on) k.SetValue("StruturaOS", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --autostart"); else k.DeleteValue("StruturaOS", false); } } catch { } }
        public static bool TaskbarOn;
        public static void ToggleTaskbar() { TaskbarOn = !TaskbarOn; if (TaskbarOn) Taskbar.Restore(); else if (!Disabled) Taskbar.Hide(); }
        public static void SetEnabled(bool on)
        {
            if (on == !Disabled) return; Disabled = !on;
            if (on) { if (Cfg.HideTaskbar) Taskbar.Hide(); Bar.Enable(); Dock.Enable(); }
            else { UncalmAll(); Bar.Disable(); Dock.Disable(); Taskbar.Restore(); }
            if (AppWin.Cur != null) AppWin.Cur.Sync();
        }
        public static void TrayMenu()
        {
            List<MI> m = new List<MI>();
            MI st = new MI(Disabled ? "StruturaOS is off" : "StruturaOS is on"); st.Off = true; st.Bold = true; m.Add(st); m.Add(MI.Separator());
            m.Add(new MI("Open StruturaOS…", delegate { AppWin.ShowIt(); }));
            m.Add(new MI(Disabled ? "Turn On (hide Windows taskbar)" : "Turn Off (bring back Windows taskbar)", delegate { SetEnabled(Disabled); }));
            m.Add(new MI((AutoStart ? "✓ " : "    ") + "Open at Windows startup", delegate { SetAutoStart(!AutoStart); }));
            m.Add(MI.Separator()); m.Add(new MI("Quit StruturaOS", delegate { Exit(); }));
            N.POINT p; N.GetCursorPos(out p); new MenuWin(m).ShowAt(p.X, p.Y, true);
        }
        public static Bar Bar; public static Dock Dock; static Spot spot; public static Spot Spot { get { if (spot == null) spot = new Spot(); return spot; } }
        public static string Front = "Desktop"; public static IntPtr FrontWin;
        static List<string> seen = new List<string>();
        public static List<WinInfo> Wins;

        public static bool ReadLight()
        {
            try { object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0); return v is int && (int)v == 1; }
            catch { return false; }
        }
        public static void ToggleTheme()
        {
            int nv = Light ? 0 : 1; string k = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            Registry.SetValue(k, "AppsUseLightTheme", nv, RegistryValueKind.DWord); Registry.SetValue(k, "SystemUsesLightTheme", nv, RegistryValueKind.DWord);
            IntPtr r; N.SendMessageTimeoutS(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 200, out r);
        }
        // "C:\Program Files\WindowsApps\Claude_1.2.3.0_x64__abc\app\Claude.exe" -> "Claude_abc!Claude"
        static string StoreAumid(string path)
        {
            try
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(path ?? "", @"(?i)^(.*\\WindowsApps\\([^\\]+))\\(.+\.exe)$"); if (!m.Success) return null;
                string[] parts = m.Groups[2].Value.Split('_'); if (parts.Length < 2) return null; string family = parts[0] + "_" + parts[parts.Length - 1];
                string mf = System.IO.Path.Combine(m.Groups[1].Value, "AppxManifest.xml"); if (!File.Exists(mf)) return null; string rel = m.Groups[3].Value, first = null, hit = null;
                foreach (System.Text.RegularExpressions.Match a in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(mf), @"<Application\b[^>]*>"))
                {
                    System.Text.RegularExpressions.Match id = System.Text.RegularExpressions.Regex.Match(a.Value, "\\bId=\"([^\"]+)\""), ex = System.Text.RegularExpressions.Regex.Match(a.Value, "Executable=\"([^\"]+)\"");
                    if (!id.Success) continue; if (first == null) first = id.Groups[1].Value; if (ex.Success && string.Equals(ex.Groups[1].Value, rel, StringComparison.OrdinalIgnoreCase)) { hit = id.Groups[1].Value; break; }
                }
                string use = hit ?? first; return use == null ? null : family + "!" + use;
            }
            catch { return null; }
        }
        // apps that live in the tray keep their window hidden: bring it back instead of starting a second copy
        public static bool RevealHidden(string exe)
        {
            try
            {
                if (exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                string want = NormPkg(exe), name = System.IO.Path.GetFileNameWithoutExtension(exe); if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase) || name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) || name.Equals("svchost", StringComparison.OrdinalIgnoreCase)) return false; HashSet<uint> pids = new HashSet<uint>();
                foreach (Process p in Process.GetProcessesByName(name)) { try { if (string.Equals(NormPkg(ExeCached((uint)p.Id)), want, StringComparison.OrdinalIgnoreCase)) pids.Add((uint)p.Id); } catch { } }
                if (pids.Count == 0) return false; IntPtr found = IntPtr.Zero; long best = 0;
                N.EnumWindows(delegate (IntPtr h, IntPtr _)
                {
                    if (N.IsWindowVisible(h) || N.GetWindow(h, 4) != IntPtr.Zero || (N.Style(h, -20) & 0x80) != 0) return true; uint pid; N.GetWindowThreadProcessId(h, out pid); if (!pids.Contains(pid)) return true;
                    StringBuilder cn = new StringBuilder(64); N.GetClassName(h, cn, 64); if (cn.ToString().StartsWith("Chrome_WidgetWin")) return true;
                    StringBuilder t = new StringBuilder(256); N.GetWindowText(h, t, 256); if (t.Length == 0) return true; N.RECT r; N.GetWindowRect(h, out r); long area = (long)(r.R - r.L) * (r.B - r.T);
                    if (r.R - r.L > 260 && r.B - r.T > 160 && r.R > -5000 && r.L < 20000 && area > best) { best = area; found = h; } return true;
                }, IntPtr.Zero);
                if (found == IntPtr.Zero) return false; N.ShowWindow(found, 9); N.ShowWindow(found, 5); if (!N.IsWindowVisible(found)) return false; /* an elevated app ignores us */ N.Focus(found); return true;
            }
            catch { return false; }
        }
        static bool IsRunning(string exe)
        {
            try
            {
                string want = NormPkg(exe);
                foreach (Process p in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(exe))) { try { if (string.Equals(NormPkg(ExeCached((uint)p.Id)), want, StringComparison.OrdinalIgnoreCase)) return true; } catch { } }
            }
            catch { }
            return false;
        }
        // the Start Menu entry with this name (its AppsFolder id), or null
        public static string StartAppId(string name)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application"); if (t == null) return null; object sh = Activator.CreateInstance(t);
                object f = t.InvokeMember("NameSpace", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { "shell:AppsFolder" }); if (f == null) return null;
                object items = f.GetType().InvokeMember("Items", System.Reflection.BindingFlags.InvokeMethod, null, f, null);
                foreach (object it in (System.Collections.IEnumerable)items)
                {
                    string n = it.GetType().InvokeMember("Name", System.Reflection.BindingFlags.GetProperty, null, it, null) as string;
                    if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return it.GetType().InvokeMember("Path", System.Reflection.BindingFlags.GetProperty, null, it, null) as string;
                }
            }
            catch (Exception ex) { Program.LogError("startapp " + name + ": " + ex.Message); }
            return null;
        }
        public static void MigratePins()
        {
            bool ch = false;
            foreach (Pin p in Cfg.Pins)
            {
                try
                {
                    if (p.Path.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string r = ResolveExe(p.Path), a = StoreAumid(r); if (a == null) continue;
                        if (File.Exists(r)) Icons.SaveLogo(p.Name, r);
                        p.Path = "shell:AppsFolder\\" + a; p.Match = "aumid:" + a; ch = true;
                    }
                    else if (p.Path.Length > 2 && p.Path[1] == ':' && !File.Exists(p.Path) && !Directory.Exists(p.Path))
                    {
                        string r = ResolveExe(p.Path); if (r != p.Path && File.Exists(r)) { p.Path = r; ch = true; }
                    }
                }
                catch (Exception ex) { Program.LogError("migrate " + p.Name + ": " + ex.Message); }
            }
            if (ch) Cfg.SavePins();
        }
        // an exe that moved: Squirrel-style "app-1.2.3" folders, then Start Menu shortcuts pointing at an exe with the same name
        static IEnumerable<string> Links(string dir, int depth)
        {
            string[] files = new string[0], dirs = new string[0];
            try { files = Directory.GetFiles(dir, "*.lnk"); } catch { }
            try { if (depth < 4) dirs = Directory.GetDirectories(dir); } catch { }
            foreach (string f in files) yield return f;
            foreach (string d in dirs) foreach (string f in Links(d, depth + 1)) yield return f;
        }
        static string FindMoved(string path)
        {
            try
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(path, @"(?i)^(.*\\)app-[0-9.]+(\\.+)$");
                if (m.Success && Directory.Exists(m.Groups[1].Value))
                {
                    string best = null; Version top = null;
                    foreach (string d in Directory.GetDirectories(m.Groups[1].Value, "app-*")) { Version v; if (Version.TryParse(System.IO.Path.GetFileName(d).Substring(4), out v) && (top == null || v > top) && File.Exists(d + m.Groups[2].Value)) { top = v; best = d + m.Groups[2].Value; } }
                    if (best != null) return best;
                }
                string exe = System.IO.Path.GetFileName(path); Type t = Type.GetTypeFromProgID("WScript.Shell"); if (t == null) return null; object sh = Activator.CreateInstance(t);
                foreach (string root in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    foreach (string lnk in Links(root, 0))
                    {
                        try
                        {
                            object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                            string target = sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null) as string;
                            if (!string.IsNullOrEmpty(target) && string.Equals(System.IO.Path.GetFileName(target), exe, StringComparison.OrdinalIgnoreCase) && File.Exists(target)) return target;
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return null;
        }
        public static void Run(string file, string args)
        {
            try
            {
                string aum = StoreAumid(ResolveExe(file));
                if (aum != null) { Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + aum) { UseShellExecute = true }); return; }
                ProcessStartInfo p = new ProcessStartInfo(ResolveExe(file)); if (!string.IsNullOrEmpty(args)) p.Arguments = args; p.UseShellExecute = true;
                string dir = null; try { if (file.Length > 3 && file[1] == ':' && File.Exists(file)) dir = System.IO.Path.GetDirectoryName(file); } catch { } if (dir != null) p.WorkingDirectory = dir;
                Process.Start(p);
            }
            catch (Exception ex) { Program.LogError("run " + file + ": " + ex.Message); }
        }
        public static List<WinInfo> EnumWins()
        {
            List<WinInfo> l = new List<WinInfo>(); uint me = (uint)Process.GetCurrentProcess().Id;
            N.EnumWindows(delegate (IntPtr h, IntPtr _)
            {
                if (!N.IsWindowVisible(h) || N.GetWindow(h, 4) != IntPtr.Zero) return true;
                long ex = N.Style(h, -20); if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;
                int cl; N.DwmGetWindowAttribute(h, 14, out cl, 4); if (cl != 0) return true;
                int len = N.GetWindowTextLength(h); if (len == 0) return true;
                uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == me) return true;
                StringBuilder t = new StringBuilder(len + 1); N.GetWindowText(h, t, t.Capacity);
                StringBuilder c = new StringBuilder(256); N.GetClassName(h, c, 256);
                if (c.ToString() == "Progman" || c.ToString() == "WorkerW" || c.ToString() == "Shell_TrayWnd") return true;
                WinInfo w = new WinInfo(); w.H = h; w.Title = t.ToString(); w.Cls = c.ToString(); w.Pid = pid; w.Exe = ExeCached(pid);
                w.Proc = System.IO.Path.GetFileNameWithoutExtension(w.Exe); w.Afh = string.Equals(w.Proc, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);
                l.Add(w); return true;
            }, IntPtr.Zero);
            return l;
        }
        static string NormPkg(string path) { return System.Text.RegularExpressions.Regex.Replace(path ?? "", @"(?i)(\\WindowsApps\\[^\\_]+)_[0-9.]+_", "$1_*_"); }
        // a pinned Store app keeps working after it updates (its folder name carries the version): find the installed folder
        public static string ResolveExe(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || path.Length < 3 || path[1] != ':' || File.Exists(path) || Directory.Exists(path)) return path;
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(path, @"(?i)^(.*\\WindowsApps\\)([^\\_]+)_[0-9.]+_([^\\]*)(\\.*)$");
                if (!m.Success) return FindMoved(path) ?? path;
                string name = m.Groups[2].Value, pub = m.Groups[3].Value, rest = m.Groups[4].Value, best = null; Version top = null;
                using (RegistryKey repo = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                {
                    if (repo == null) return path;
                    foreach (string full in repo.GetSubKeyNames())
                    {
                        if (!full.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase) || !full.EndsWith("_" + pub, StringComparison.OrdinalIgnoreCase)) continue;
                        Version v; if (!Version.TryParse(full.Split('_')[1], out v) || (top != null && v <= top)) continue;
                        using (RegistryKey k = repo.OpenSubKey(full)) { string root = k == null ? null : k.GetValue("PackageRootFolder") as string; if (root != null && File.Exists(root + rest)) { best = root + rest; top = v; } }
                    }
                }
                if (best != null) return best;
            }
            catch { }
            return path;
        }
        static bool Matches(Pin p, WinInfo w)
        {
            if (p.Path.Length > 2 && p.Path[1] == ':' && string.Equals(NormPkg(p.Path), NormPkg(w.Exe), StringComparison.OrdinalIgnoreCase)) return true;
            if (p.Match.StartsWith("aumid:"))
            {
                string id = p.Match.Substring(6); if (string.Equals(Icons.Aumid(w.H), id, StringComparison.OrdinalIgnoreCase)) return true;
                int bang = id.IndexOf('!'), us = id.LastIndexOf('_', bang < 0 ? id.Length - 1 : bang); if (bang < 0 || us < 0) return false;
                string name = id.Substring(0, us), pub = id.Substring(us + 1, bang - us - 1);
                return System.Text.RegularExpressions.Regex.IsMatch(w.Exe ?? "", @"(?i)\\WindowsApps\\" + System.Text.RegularExpressions.Regex.Escape(name) + @"_[^\\]*_" + System.Text.RegularExpressions.Regex.Escape(pub) + @"\\");
            }
            if (p.Match.Length > 0)
            {
                if (w.Afh) return w.Title.IndexOf(p.Match, StringComparison.OrdinalIgnoreCase) >= 0;
                return string.Equals(w.Proc, p.Match, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }
        public static List<Entry> Build(List<WinInfo> wins)
        {
            List<Entry> res = new List<Entry>(); HashSet<IntPtr> used = new HashSet<IntPtr>();
            foreach (Pin p in Cfg.Pins)
            {
                Entry e = new Entry(); e.Name = p.Name; e.Path = p.Path; e.Args = p.Args; e.Match = p.Match; e.Pinned = true; e.P = p;
                foreach (WinInfo w in wins) if (!used.Contains(w.H) && Matches(p, w)) { e.Wins.Add(w); used.Add(w.H); }
                e.Icon = Icons.Get(p.Name, ResolveExe(p.Path)); res.Add(e);
            }
            Dictionary<string, Entry> g = new Dictionary<string, Entry>(); List<Entry> run = new List<Entry>();
            foreach (WinInfo w in wins)
            {
                if (used.Contains(w.H)) continue;
                string key = w.Afh || w.Exe == "" ? "h" + w.H.ToInt64() : w.Exe.ToLower(); Entry e;
                if (!g.TryGetValue(key, out e))
                {
                    e = new Entry(); e.Match = key; e.Path = w.Afh ? "" : w.Exe; e.Name = w.Afh ? w.Title : Friendly(w.Exe, w.Proc);
                    e.Icon = Icons.ForApp(e.Name, w.Afh ? "" : w.Exe, w.H);
                    g[key] = e; run.Add(e); if (!seen.Contains(key)) seen.Add(key);
                }
                e.Wins.Add(w);
            }
            run.Sort(delegate (Entry a, Entry b) { return seen.IndexOf(a.Match).CompareTo(seen.IndexOf(b.Match)); });
            res.AddRange(run);
            Entry sep = new Entry(); sep.Sep = true; res.Add(sep);
            Entry tr = new Entry(); tr.Name = "Recycle Bin"; tr.Trash = true; tr.Icon = Icons.Get("Recycle Bin", "::{645FF040-5081-101B-9F08-00AA002F954E}"); res.Add(tr);
            return res;
        }
        static Dictionary<uint, string> exeCache = new Dictionary<uint, string>(); static Dictionary<string, string> friendly = new Dictionary<string, string>();
        static DateTime exeStamp = DateTime.Now;
        public static string ExeCached(uint pid) { string e; if ((DateTime.Now - exeStamp).TotalSeconds > 30) { exeCache.Clear(); exeStamp = DateTime.Now; } if (exeCache.TryGetValue(pid, out e) && e.Length > 0) return e; if (exeCache.Count > 400) exeCache.Clear(); e = N.ExePath(pid); exeCache[pid] = e; return e; }
        public static string Friendly(string exe, string proc) { string f; if (friendly.TryGetValue(exe, out f)) return f; f = FriendlyRaw(exe, proc); friendly[exe] = f; return f; }
        static string FriendlyRaw(string exe, string proc)
        {
            try { FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe); if (!string.IsNullOrEmpty(v.FileDescription)) return v.FileDescription.Trim(); if (!string.IsNullOrEmpty(v.ProductName)) return v.ProductName.Trim(); } catch { }
            return proc;
        }
        public static void Activate(Entry e)
        {
            if (Dock != null) Dock.HidePreviewNow();
            if (e.Trash) { Run("shell:RecycleBinFolder", ""); return; }
            // windows that died or were replaced (Chromium browsers recreate theirs): drop them and look for the app's current window now
            if (e.Wins.Count > 0) e.Wins.RemoveAll(delegate (WinInfo w) { return !N.IsWindow(w.H) || (!N.IsWindowVisible(w.H) && !N.IsIconic(w.H)); });
            if (e.Wins.Count == 0 && e.Path.Length > 2 && e.Path[1] == ':')
            {
                IntPtr cur = LiveWindow(e.Path);
                if (cur != IntPtr.Zero) { N.Focus(cur); Program.Poke(); return; }
            }
            if (e.Wins.Count > 0)
            {
                IntPtr fg = N.GetForegroundWindow(); WinInfo f = e.Wins.FirstOrDefault(delegate (WinInfo w) { return w.H == fg; });
                if (f != null) { if (!(GenieOn && GenieMin(e, f.H))) N.ShowWindow(f.H, 6); }
                else { IntPtr h0 = e.Wins[0].H; if (!(N.IsIconic(h0) && GenieOn && GenieRestore(e, h0))) N.Focus(h0); }
            }
            else if (e.Path.Length > 0)
            {
                if (e.P != null && e.Path.Length > 2 && e.Path[1] == ':' && !File.Exists(e.Path) && !Directory.Exists(e.Path)) { string r = ResolveExe(e.Path); if (r != e.Path && File.Exists(r)) { e.P.Path = r; e.Path = r; Cfg.SavePins(); } }
                if (e.Path[0] != 's')
                {
                    if (RevealHidden(e.Path)) return;
                    // the pinned exe already runs with no window (a helper or background part): open the app's own Start Menu entry instead
                    if (IsRunning(e.Path))
                    {
                        string id = StartAppId(e.Name);
                        if (!string.IsNullOrEmpty(id) && id.IndexOf(System.IO.Path.GetFileName(e.Path), StringComparison.OrdinalIgnoreCase) < 0) { Dock.Bounce(e); Run("shell:AppsFolder\\" + id, ""); return; }
                    }
                }
                Dock.Bounce(e); Run(e.Path, e.Args);
            }
        }
        static IntPtr LiveWindow(string exe)
        {
            HashSet<uint> pids = new HashSet<uint>(); string want = NormPkg(exe);
            try { foreach (Process p in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(exe))) { try { if (string.Equals(NormPkg(ExeCached((uint)p.Id)), want, StringComparison.OrdinalIgnoreCase)) pids.Add((uint)p.Id); } catch { } } } catch { }
            if (pids.Count == 0) return IntPtr.Zero; IntPtr found = IntPtr.Zero;
            N.EnumWindows(delegate (IntPtr h, IntPtr _)
            {
                if (!N.IsWindowVisible(h) || N.GetWindow(h, 4) != IntPtr.Zero || (N.Style(h, -20) & 0x80) != 0) return true;
                uint pid; N.GetWindowThreadProcessId(h, out pid); if (!pids.Contains(pid)) return true;
                if (N.GetWindowTextLength(h) == 0) return true; found = h; return false; // topmost in z-order first
            }, IntPtr.Zero);
            return found;
        }
        // genie: the Dock keeps a small copy of each window it minimized (at most 4), to fly it back out on restore
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out N.RECT r, int size);
        static bool genieBusy; static List<KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>>> snaps = new List<KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>>>();
        static void NoTransitions(IntPtr h, bool off) { int v = off ? 1 : 0; try { N.DwmSetWindowAttribute(h, 3, ref v, 4); } catch { } }
        // Windows starts its own minimize animation before anyone hears of the minimize, so for the window's own minimize button
        // to play the genie, the system animation is kept off in advance for the Dock's windows (as Muelle does).
        static HashSet<IntPtr> calmed = new HashSet<IntPtr>(); static Dictionary<IntPtr, DateTime> seenAt = new Dictionary<IntPtr, DateTime>(); static DispatcherTimer calmLater;
        static Dictionary<IntPtr, KeyValuePair<Rect, Rect>> lastRect = new Dictionary<IntPtr, KeyValuePair<Rect, Rect>>(); // window rect, visible frame
        static void AfterGenie(IntPtr h) { if (!GenieOn || Disabled) NoTransitions(h, false); }
        public static void CalmWindows(List<Entry> list)
        {
            if (!GenieOn || Disabled || Snapshot) { UncalmAll(); return; }
            HashSet<IntPtr> now = new HashSet<IntPtr>(); DateTime t0 = DateTime.UtcNow; bool later = false;
            foreach (Entry e in list) foreach (WinInfo w in e.Wins)
            {
                now.Add(w.H);
                // Only a window on screen needs the system animation off (for the genie on its minimize button). A minimized
                // one gets it back, so it still animates when it comes back by Alt+Tab or any other way; it is turned off
                // again a moment after the window is back, once that animation has played.
                if (N.IsIconic(w.H) || !N.IsWindowVisible(w.H))
                {
                    seenAt.Remove(w.H);
                    if (!genieBusy && calmed.Remove(w.H)) NoTransitions(w.H, false);
                    continue;
                }
                DateTime since; if (!seenAt.TryGetValue(w.H, out since)) { since = t0; seenAt[w.H] = t0; }
                if ((t0 - since).TotalMilliseconds >= 600) { NoTransitions(w.H, true); calmed.Add(w.H); } // re-asserted every time: some apps reset it
                else later = true;
                N.RECT r, f; if (!N.GetWindowRect(w.H, out r)) continue; if (DwmGetWindowAttribute(w.H, 9, out f, 16) != 0) f = r;
                lastRect[w.H] = new KeyValuePair<Rect, Rect>(new Rect(new Point(r.L, r.T), new Point(r.R, r.B)), new Rect(new Point(f.L, f.T), new Point(f.R, f.B)));
            }
            foreach (IntPtr h in calmed.Where(delegate (IntPtr x) { return !now.Contains(x); }).ToList()) { if (N.IsWindow(h)) NoTransitions(h, false); calmed.Remove(h); }
            foreach (IntPtr h in lastRect.Keys.Where(delegate (IntPtr x) { return !now.Contains(x); }).ToList()) lastRect.Remove(h);
            foreach (IntPtr h in seenAt.Keys.Where(delegate (IntPtr x) { return !now.Contains(x); }).ToList()) seenAt.Remove(h);
            if (later) { if (calmLater == null) { calmLater = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; calmLater.Tick += delegate { calmLater.Stop(); if (Dock != null) Dock.Refresh(false); }; } if (!calmLater.IsEnabled) calmLater.Start(); }
            Arm();
        }
        public static void UncalmAll() { HideStandIn(); foreach (IntPtr h in calmed) if (N.IsWindow(h)) NoTransitions(h, false); calmed.Clear(); }
        // stand-in: a live DWM copy of the minimized window, shown where it was until the genie's first frame covers it
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        static IntPtr standIn, standThumb, armedSrc; static Rect armedRect = Rect.Empty;
        static bool EnsureHost()
        {
            if (standIn != IntPtr.Zero && N.IsWindow(standIn)) return true;
            // layered, click-through, no redirection bitmap: DWM has nothing of it to draw but the thumbnail
            standIn = CreateWindowEx(0x80000 | 0x20 | 0x80 | 0x8000000 | 0x8 | 0x200000, "Static", "", 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (standIn == IntPtr.Zero) return false; SetLayeredWindowAttributes(standIn, 0, 255, 2); return true;
        }
        static void ThumbProps(Rect win, bool visible)
        {
            N.DTP d = new N.DTP(); d.Flags = 1 | 4 | 8 | 0x10; d.Dest.R = (int)Math.Round(win.Width); d.Dest.B = (int)Math.Round(win.Height); d.Opacity = 255; d.Visible = visible ? 1 : 0; d.OnlyClient = 0;
            N.DwmUpdateThumbnailProperties(standThumb, ref d);
        }
        static void PlaceHost(Rect win) { N.SetWindowPos(standIn, Dock.Handle, (int)Math.Round(win.X), (int)Math.Round(win.Y), (int)Math.Round(win.Width), (int)Math.Round(win.Height), 0x10 | 0x40); } // just under the Dock
        // The front window's copy waits in the (empty, invisible) host before any minimize, so at the minimize only one call
        // makes it visible: otherwise the desktop shows for a moment between the window vanishing and its copy appearing.
        static void Arm()
        {
            if (genieBusy || Dock == null) return;
            IntPtr h = N.GetForegroundWindow(); KeyValuePair<Rect, Rect> wr;
            if (!GenieOn || Disabled || Hidden || !calmed.Contains(h) || N.IsIconic(h) || !lastRect.TryGetValue(h, out wr)) { HideStandIn(); return; }
            if (h == armedSrc && wr.Key == armedRect && standThumb != IntPtr.Zero) return;
            if (!EnsureHost()) return;
            if (h != armedSrc || standThumb == IntPtr.Zero)
            {
                if (standThumb != IntPtr.Zero) { N.DwmUnregisterThumbnail(standThumb); standThumb = IntPtr.Zero; }
                if (N.DwmRegisterThumbnail(standIn, h, out standThumb) != 0) { standThumb = IntPtr.Zero; armedSrc = IntPtr.Zero; return; }
            }
            armedSrc = h; armedRect = wr.Key; ThumbProps(wr.Key, false); PlaceHost(wr.Key);
        }
        static bool ShowStandIn(IntPtr src, Rect win)
        {
            if (src == armedSrc && standThumb != IntPtr.Zero) { ThumbProps(win, true); if (win != armedRect) PlaceHost(win); return true; }
            if (!EnsureHost()) return false;
            if (standThumb != IntPtr.Zero) N.DwmUnregisterThumbnail(standThumb);
            if (N.DwmRegisterThumbnail(standIn, src, out standThumb) != 0) { standThumb = IntPtr.Zero; return false; }
            armedSrc = src; ThumbProps(win, true); PlaceHost(win); return true;
        }
        static void HideStandIn() { if (standThumb != IntPtr.Zero) { N.DwmUnregisterThumbnail(standThumb); standThumb = IntPtr.Zero; } armedSrc = IntPtr.Zero; armedRect = Rect.Empty; if (standIn != IntPtr.Zero) N.ShowWindow(standIn, 0); }
        // a Dock window was minimized by its own button (or by Windows): fly it into its Dock icon
        public static void OnMinimizeStart(IntPtr h)
        {
            if (!GenieOn || genieBusy || Dock == null || Disabled || Hidden || !calmed.Contains(h)) return;
            KeyValuePair<Rect, Rect> wr; if (!lastRect.TryGetValue(h, out wr)) return;
            Entry e = Dock.EntryOf(h); if (e == null) return;
            Rect slot = Dock.SlotRectPx(e); if (slot.IsEmpty) return;
            Rect win = wr.Key, frame = wr.Value; if (frame.Width < 80 || frame.Height < 60) return;
            try
            {
                genieBusy = true;
                if (!ShowStandIn(h, win)) { HideStandIn(); genieBusy = false; return; }
                DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(34) }; // two frames: the stand-in is on screen
                t.Tick += delegate
                {
                    t.Stop(); BitmapSource snap = null;
                    try { snap = Genie.CaptureScreen(frame); } catch { }
                    if (snap == null) { HideStandIn(); genieBusy = false; return; }
                    Genie.Play(snap, frame, slot, false, delegate { HideStandIn(); }, delegate
                    {
                        HideStandIn(); genieBusy = false;
                        snaps.RemoveAll(delegate (KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>> k) { return k.Key == h; });
                        snaps.Add(new KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>>(h, new KeyValuePair<BitmapSource, Rect>(Half(snap), frame))); while (snaps.Count > 2) snaps.RemoveAt(0);
                        Program.TrimSoon();
                    });
                };
                t.Start();
            }
            catch (Exception ex) { HideStandIn(); genieBusy = false; Program.LogError("genie: " + ex.Message); }
        }
        static bool GenieMin(Entry e, IntPtr h)
        {
            if (genieBusy || Dock == null) return false;
            try
            {
                Rect slot = Dock.SlotRectPx(e); if (slot.IsEmpty) return false;
                N.RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !N.GetWindowRect(h, out r)) return false;
                Rect win = new Rect(new Point(r.L, r.T), new Point(r.R, r.B)); if (win.Width < 80 || win.Height < 60) return false;
                BitmapSource snap = Genie.Capture(h); if (snap == null) return false;
                genieBusy = true; NoTransitions(h, true);
                Genie.Play(snap, win, slot, false, delegate { N.ShowWindow(h, 6); }, delegate
                {
                    AfterGenie(h); genieBusy = false;
                    snaps.RemoveAll(delegate (KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>> k) { return k.Key == h; });
                    snaps.Add(new KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>>(h, new KeyValuePair<BitmapSource, Rect>(Half(snap), win))); while (snaps.Count > 2) snaps.RemoveAt(0);
                    Program.TrimSoon();
                });
                return true;
            }
            catch (Exception ex) { genieBusy = false; AfterGenie(h); Program.LogError("genie: " + ex.Message); return false; }
        }
        // a half-size copy is plenty for a window that is moving fast, and costs a quarter of the memory
        static BitmapSource Half(BitmapSource b)
        {
            try { TransformedBitmap t = new TransformedBitmap(b, new ScaleTransform(0.5, 0.5)); WriteableBitmap w = new WriteableBitmap(t); w.Freeze(); return w; } catch { return b; }
        }
        static bool GenieRestore(Entry e, IntPtr h)
        {
            if (genieBusy || Dock == null) return false;
            int at = snaps.FindIndex(delegate (KeyValuePair<IntPtr, KeyValuePair<BitmapSource, Rect>> k) { return k.Key == h; }); if (at < 0) return false;
            try
            {
                Rect slot = Dock.SlotRectPx(e); if (slot.IsEmpty) return false;
                BitmapSource snap = snaps[at].Value.Key; Rect win = snaps[at].Value.Value; snaps.RemoveAt(at);
                genieBusy = true; NoTransitions(h, true);
                Genie.Play(snap, win, slot, true, null, delegate
                {
                    N.Focus(h); genieBusy = false;
                    DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; t.Tick += delegate { t.Stop(); AfterGenie(h); }; t.Start();
                    Program.TrimSoon();
                });
                return true;
            }
            catch (Exception ex) { genieBusy = false; AfterGenie(h); Program.LogError("genie: " + ex.Message); return false; }
        }
        public static void Quit(Entry e) { foreach (WinInfo w in e.Wins) N.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); }
        public static void PinEntry(Entry e) { string aum = e.Wins.Count > 0 ? Icons.Aumid(e.Wins[0].H) : ""; if (aum.Length > 0 && (e.Path.Length == 0 || e.Path.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)) { Pin sp = new Pin(); sp.Name = e.Name; Icons.SaveLogo(e.Name, e.Path); sp.Path = "shell:AppsFolder\\" + aum; sp.Match = "aumid:" + aum; if (!Cfg.Pins.Any(delegate (Pin q) { return q.Path == sp.Path; })) { Cfg.Pins.Add(sp); Cfg.SavePins(); Dock.Refresh(true); } return; } if (Cfg.Pins.Any(delegate (Pin q) { return string.Equals(NormPkg(q.Path), NormPkg(e.Path), StringComparison.OrdinalIgnoreCase); })) return; Pin p = new Pin(); p.Name = e.Name; p.Path = e.Path; Cfg.Pins.Add(p); Cfg.SavePins(); Dock.Refresh(true); }
        public static void PinAt(Entry e, int idx)
        {
            string aum = e.Wins.Count > 0 ? Icons.Aumid(e.Wins[0].H) : ""; Pin np = new Pin(); np.Name = e.Name; np.Path = e.Path;
            if (aum.Length > 0 && (e.Path.Length == 0 || e.Path.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)) { Icons.SaveLogo(e.Name, e.Path); np.Path = "shell:AppsFolder\\" + aum; np.Match = "aumid:" + aum; }
            if (np.Path.Length == 0 || Cfg.Pins.Any(delegate (Pin q) { return string.Equals(NormPkg(q.Path), NormPkg(np.Path), StringComparison.OrdinalIgnoreCase); })) return;
            Cfg.Pins.Insert(Math.Min(Math.Max(idx, 0), Cfg.Pins.Count), np); Cfg.SavePins(); Dock.Refresh(true);
        }
        public static void UnpinEntry(Entry e) { Cfg.Pins.RemoveAll(delegate (Pin p) { return p.Name == e.Name && p.Path == e.Path; }); Cfg.SavePins(); Dock.Refresh(true); }
        public static void EntryMenu(Entry e, Point screenPx)
        {
            List<MI> m = new List<MI>();
            MI title = new MI(); title.Text = e.Name; title.Off = true; title.Bold = true; m.Add(title);
            if (e.Trash) { m.Add(new MI("Open", delegate { Run("shell:RecycleBinFolder", ""); })); m.Add(new MI("Empty Recycle Bin…", delegate { N.SHEmptyRecycleBin(IntPtr.Zero, null, 0); })); }
            else
            {
                if (e.Wins.Count > 1) { m.Add(new MI("Show All Windows", delegate { foreach (WinInfo w in e.Wins) { if (N.IsIconic(w.H)) N.ShowWindow(w.H, 9); } N.Focus(e.Wins[0].H); })); m.Add(new MI("Minimize All", delegate { foreach (WinInfo w in e.Wins) N.ShowWindow(w.H, 6); })); }
                if (e.Wins.Count > 1) { m.Add(MI.Separator()); foreach (WinInfo w in e.Wins) { WinInfo ww = w; m.Add(new MI(Trim(w.Title, 42), delegate { N.Focus(ww.H); })); } }
                m.Add(MI.Separator());
                if (e.Path.Length > 0) m.Add(new MI(e.Wins.Count > 0 ? "New Window" : "Open", delegate { Run(e.Path, e.Args); }));
                if (e.Pinned) m.Add(new MI("Remove from Dock", delegate { UnpinEntry(e); }));
                else if (e.Path.Length > 0) m.Add(new MI("Keep in Dock", delegate { PinEntry(e); }));
                if (e.Path.Length > 2 && e.Path[1] == ':' && File.Exists(e.Path)) m.Add(new MI("Show in Explorer", delegate { Run("explorer.exe", "/select,\"" + e.Path + "\""); }));
                if (e.Wins.Count > 0) { m.Add(MI.Separator()); m.Add(new MI("Quit", delegate { Quit(e); })); }
            }
            new MenuWin(m).ShowAt(screenPx.X, screenPx.Y, true);
        }
        public static void Keys(IntPtr target, params byte[] keys)
        {
            if (target != IntPtr.Zero) N.Focus(target);
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(160);
            t.Tick += delegate { t.Stop(); foreach (byte k in keys) N.keybd_event(k, 0, 0, UIntPtr.Zero); for (int i = keys.Length - 1; i >= 0; i--) N.keybd_event(keys[i], 0, 2, UIntPtr.Zero); }; t.Start();
        }
        public static Pin PinFromFile(string f)
        {
            try
            {
                Pin p = new Pin(); p.Name = System.IO.Path.GetFileNameWithoutExtension(f);
                if (Directory.Exists(f)) { p.Name = new DirectoryInfo(f).Name; p.Path = f; return p; }
                if (System.IO.Path.GetExtension(f).ToLower() == ".lnk")
                {
                    object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); System.Reflection.BindingFlags gp = System.Reflection.BindingFlags.GetProperty;
                    object lk = sh.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { f });
                    string t = (string)lk.GetType().InvokeMember("TargetPath", gp, null, lk, null), a = (string)lk.GetType().InvokeMember("Arguments", gp, null, lk, null);
                    if (!string.IsNullOrEmpty(t)) { p.Path = t; p.Args = a; } else p.Path = f; return p;
                }
                p.Path = f; return p;
            }
            catch { return null; }
        }
        public static string Trim(string s, int n) { return s.Length > n ? s.Substring(0, n - 1) + "\u2026" : s; }

        public static void Exit()
        {
            try { N.UnregisterHotKey(Bar.Handle, 1); } catch { }
            try { if (!Snapshot) { Tray.Remove(Bar.Handle); AppBar.Remove(Bar.Handle); AppBar.Remove(Dock.Handle); } } catch { }
            if (!Snapshot) Taskbar.Restore();
            Application.Current.Shutdown();
        }
    }

    // ------------------------------------------------------------------ popup menu
    class MI
    {
        public string Text = "", Right = ""; public Action Act; public bool Sep, Off, Bold;
        public MI() { }
        public MI(string t) { Text = t; }
        public MI(string t, Action a) { Text = t; Act = a; }
        public static MI Separator() { MI m = new MI(); m.Sep = true; return m; }
    }

    class MenuWin : Window
    {
        public static MenuWin Cur;
        public MenuWin(List<MI> items)
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
            Color bg = Sh.Light ? Color.FromArgb(0xF2, 0xF6, 0xF6, 0xF8) : Color.FromArgb(0xF2, 0x2C, 0x2C, 0x30);
            Brush fg = Sh.Light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White;
            StackPanel sp = new StackPanel();
            foreach (MI it in items)
            {
                if (it.Sep) { sp.Children.Add(new Shapes.Rectangle { Height = 1, Margin = new Thickness(8, 4, 8, 4), Fill = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)) }); continue; }
                Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock t = new TextBlock { Text = it.Text, Foreground = fg, FontWeight = it.Bold ? FontWeights.SemiBold : FontWeights.Normal, Opacity = it.Off ? 0.55 : 1, MinWidth = 170, Margin = new Thickness(0, 0, 18, 0) };
                TextBlock r = new TextBlock { Text = it.Right, Foreground = fg, Opacity = 0.55 }; Grid.SetColumn(r, 1);
                g.Children.Add(t); g.Children.Add(r);
                Border row = new Border { Child = g, Padding = new Thickness(10, 3, 10, 3), CornerRadius = new CornerRadius(5), Background = Brushes.Transparent };
                if (!it.Off)
                {
                    MI mi = it;
                    row.MouseEnter += delegate { row.Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF)); t.Foreground = Brushes.White; r.Foreground = Brushes.White; };
                    row.MouseLeave += delegate { row.Background = Brushes.Transparent; t.Foreground = fg; r.Foreground = fg; };
                    row.MouseLeftButtonUp += delegate { SafeClose(); if (mi.Act != null) Dispatcher.BeginInvoke(mi.Act); };
                }
                sp.Children.Add(row);
            }
            Content = new Border
            {
                Background = new SolidColorBrush(bg), CornerRadius = new CornerRadius(10), Padding = new Thickness(5), Margin = new Thickness(16), Child = sp,
                BorderBrush = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128)), BorderThickness = new Thickness(1)
            };
            Deactivated += delegate { SafeClose(); };
        }
        bool closed; void SafeClose() { if (closed) return; closed = true; try { Close(); } catch { } }
        public static void Pop(FrameworkElement c, bool fromBottom)
        {
            ScaleTransform st = new ScaleTransform(0.95, 0.95); c.RenderTransform = st; c.RenderTransformOrigin = new Point(0.5, fromBottom ? 1 : 0); c.Opacity = 0;
            TimeSpan d = TimeSpan.FromMilliseconds(130); CubicEase ease = new CubicEase(); ease.EasingMode = EasingMode.EaseOut;
            c.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
            DoubleAnimation a = new DoubleAnimation(0.95, 1, d); a.EasingFunction = ease; st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        public void ShowAt(double pxX, double pxY, bool up)
        {
            if (Cur != null) { try { Cur.Close(); } catch { } }
            Cur = this; Soft.Wrap(this); double s = Sh.Scale; Left = pxX / s - 16; Top = pxY / s; Show(); Activate(); UpdateLayout(); Pop((FrameworkElement)Content, up);
            if (up) Top = pxY / s - ActualHeight + 16 - 6;
            double maxL = SystemParameters.PrimaryScreenWidth - ActualWidth + 16; if (Left > maxL) Left = maxL; if (Left < -16) Left = -16;
        }
    }

    // ------------------------------------------------------------------ menu bar
    class Bar : Window
    {
        public IntPtr Handle;
        public SolidColorBrush Fg = new SolidColorBrush(Colors.White);
        TextBlock appName, clock, batt, bMsg; Border appBtn, logoBtn, winBtn; StackPanel left; Canvas bFace = new Canvas { Width = 32, Height = 32 }; TranslateTransform bBob = new TranslateTransform(); DispatcherTimer bLife;
        const double H = 24;
        static readonly FontFamily Ui = new FontFamily("Segoe UI Variable Text, Segoe UI");

        public Bar()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
            Background = Brushes.Transparent; Height = H; Width = SystemParameters.PrimaryScreenWidth; Left = 0; Top = 0;
            FontFamily = Ui; FontSize = 13; SnapsToDevicePixels = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Grid root = new Grid(); Content = root;
            left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 0, 0) };
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
            if (Cfg.Notch) root.Children.Add(new Border { Width = 176, Height = H, HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Black, CornerRadius = new CornerRadius(0, 0, 11, 11), IsHitTestVisible = false });
            root.Children.Add(left); root.Children.Add(right);

            Shapes.Path logo = new Shapes.Path { Data = Geometry.Parse("M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zm0 2a7 7 0 0 1 6.9 5.8C16 9.5 13 11 10.5 13.5 8.5 15.4 6.5 16 5.2 15.5A7 7 0 0 1 12 5z"), Fill = Fg, Width = 14, Height = 14, Stretch = Stretch.Uniform };
            logoBtn = Btn(logo, delegate { LogoMenu(); }, 11); left.Children.Add(logoBtn);
            appName = Txt("Desktop", FontWeights.Bold); appBtn = Btn(appName, delegate { AppMenu(); }, 10); left.Children.Add(appBtn);
            string[] names = { "File", "Edit", "View", "Window", "Help" };
            foreach (string n in names) { string nn = n; Border b = null; b = Btn(Txt(n, FontWeights.Normal), delegate { TopMenu(nn, b); }, 10); left.Children.Add(b); if (n == "Window") winBtn = b; }

            Buddy.Draw(bFace, "idle"); bFace.RenderTransform = bBob; bMsg = Txt("", FontWeights.Normal); bMsg.Margin = new Thickness(6, 0, 0, 0); bMsg.MaxWidth = 280; bMsg.TextTrimming = TextTrimming.CharacterEllipsis;
            StackPanel bp0 = new StackPanel { Orientation = Orientation.Horizontal }; bp0.Children.Add(new Viewbox { Width = 20, Height = 20, Child = bFace }); bp0.Children.Add(bMsg);
            StackPanel mid = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Btn(bp0, delegate { BuddyMenu(); }, 7)); root.Children.Add(mid);
            bLife = new DispatcherTimer(); bLife.Tick += delegate { bLife.Stop(); SetBuddy("idle", ""); };
            right.Children.Add(Btn(Ico("\uE70E"), delegate { BgPanel.Toggle(); }, 7));
            right.Children.Add(Btn(Ico(""), delegate { QuickPanel.Toggle(); }, 7));
            batt = Txt("", FontWeights.Normal); StackPanel bp = new StackPanel { Orientation = Orientation.Horizontal }; batt.Margin = new Thickness(0, 0, 5, 0); bp.Children.Add(batt); bp.Children.Add(Ico(""));
            right.Children.Add(Btn(bp, delegate { Sh.Run("ms-settings:batterysaver", ""); }, 7));
            right.Children.Add(Btn(Ico(""), delegate { Sh.Spot.Toggle(); }, 7));
            right.Children.Add(Btn(Ico(""), delegate { QuickPanel.Toggle(); }, 7));
            clock = Txt("", FontWeights.Normal); right.Children.Add(Btn(clock, delegate { N.keybd_event(0x5B, 0, 0, UIntPtr.Zero); N.keybd_event(0x4E, 0, 0, UIntPtr.Zero); N.keybd_event(0x4E, 0, 2, UIntPtr.Zero); N.keybd_event(0x5B, 0, 2, UIntPtr.Zero); }, 8));

            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(1); t.Tick += delegate { Tick(); }; t.Start(); Tick();
        }
        public void SetBuddy(string st, string text)
        {
            try
            {
                Buddy.Draw(bFace, st); bMsg.Text = text; bBob.BeginAnimation(TranslateTransform.YProperty, null); bLife.Stop();
                if (st == "ask") bBob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -4, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
                if (st != "idle") { bLife.Interval = TimeSpan.FromSeconds(st == "ask" ? 600 : st == "work" ? 900 : st == "ok" ? 8 : 15); bLife.Start(); }
                Program.TrimSoon();
            }
            catch (Exception ex) { Program.LogError("setbuddy " + ex.Message); }
        }
        void BuddyMenu()
        {
            List<MI> m = new List<MI>(); MI t = new MI(); t.Text = "Notifications"; t.Off = true; t.Bold = true; m.Add(t);
            if (Buddy.History.Count == 0) { MI e = new MI(); e.Text = "Nothing yet"; e.Off = true; m.Add(e); }
            foreach (string h in Buddy.History) { MI i = new MI(); i.Text = h; i.Off = true; m.Add(i); }
            if (Buddy.History.Count > 0) m.Add(new MI("Clear", delegate { Buddy.History.Clear(); SetBuddy("idle", ""); }));
            Show(m, bFace);
        }
        TextBlock Txt(string s, FontWeight w) { TextBlock t = new TextBlock { Text = s, Foreground = Fg, FontWeight = w, VerticalAlignment = VerticalAlignment.Center }; return t; }
        TextBlock Ico(string g) { return new TextBlock { Text = g, Foreground = Fg, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center }; }
        Border Btn(UIElement c, Action a, double padX)
        {
            Border b = new Border { Child = c, Padding = new Thickness(padX, 0, padX, 0), Margin = new Thickness(0, 2, 0, 2), CornerRadius = new CornerRadius(5), Background = Brushes.Transparent };
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(Sh.Light ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255)); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate { b.Background = new SolidColorBrush(Sh.Light ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(80, 255, 255, 255)); };
            b.MouseLeftButtonUp += delegate { a(); };
            return b;
        }
        Point Below(FrameworkElement e) { return e.PointToScreen(new Point(0, e.ActualHeight)); }
        void Show(List<MI> m, FrameworkElement anchor) { Point p = Below(anchor); new MenuWin(m).ShowAt(p.X, p.Y, false); }
        void LogoMenu()
        {
            List<MI> m = new List<MI>();
            m.Add(new MI("StruturaOS Settings…", delegate { AppWin.ShowIt(); }));
            m.Add(new MI("About StruturaOS", delegate { MessageBox.Show("StruturaOS\nA tiny macOS-style bar, Dock and Spotlight for Windows.\nOpen source (MIT).", "StruturaOS"); }));
            m.Add(MI.Separator());
            m.Add(new MI("System Settings…", delegate { Sh.Run("ms-settings:", ""); }));
            m.Add(new MI("Task Manager…", delegate { Sh.Run("taskmgr.exe", ""); }));
            m.Add(new MI(Sh.Light ? "Switch to Dark Mode" : "Switch to Light Mode", delegate { Sh.ToggleTheme(); }));
            m.Add(MI.Separator());
            m.Add(new MI("Sleep", delegate { Sh.Run("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0"); }));
            m.Add(new MI("Restart…", delegate { if (MessageBox.Show("Restart now?", "StruturaOS", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Sh.Run("shutdown.exe", "/r /t 0"); }));
            m.Add(new MI("Shut Down…", delegate { if (MessageBox.Show("Shut down now?", "StruturaOS", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Sh.Run("shutdown.exe", "/s /t 0"); }));
            m.Add(MI.Separator());
            m.Add(new MI("Lock Screen", delegate { Sh.Run("rundll32.exe", "user32.dll,LockWorkStation"); }));
            m.Add(new MI(Sh.Disabled ? "Turn StruturaOS On" : "Turn StruturaOS Off (show taskbar)", delegate { Sh.SetEnabled(Sh.Disabled); }));
            m.Add(new MI((Sh.AutoStart ? "✓ " : "    ") + "Open at Windows startup", delegate { Sh.SetAutoStart(!Sh.AutoStart); }));
            m.Add(new MI("Quit StruturaOS (restore taskbar)", delegate { Sh.Exit(); }));
            Show(m, logoBtn);
        }
        MI K(string text, string right, IntPtr tgt, params byte[] keys) { MI i = new MI(text, delegate { Sh.Keys(tgt, keys); }); i.Right = right; i.Off = tgt == IntPtr.Zero; return i; }
        void AppMenu()
        {
            IntPtr h = Sh.FrontWin; string n = Sh.Front; List<MI> m = new List<MI>(); bool ok = h != IntPtr.Zero;
            MI hd = new MI("Hide " + n, delegate { N.ShowWindow(h, 6); }); hd.Off = !ok; m.Add(hd);
            m.Add(MI.Separator());
            MI q = new MI("Quit " + n, delegate { uint pid; N.GetWindowThreadProcessId(h, out pid); foreach (WinInfo w in Sh.EnumWins()) if (w.Pid == pid) N.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); }); q.Off = !ok; q.Right = "Alt+F4"; m.Add(q);
            Show(m, appBtn);
        }
        void TopMenu(string name, Border anchor)
        {
            IntPtr h = Sh.FrontWin; List<MI> m = new List<MI>(); bool ok = h != IntPtr.Zero;
            if (name == "File")
            {
                m.Add(K("New Window", "Ctrl+N", h, 0x11, 0x4E)); m.Add(K("New Tab", "Ctrl+T", h, 0x11, 0x54)); m.Add(MI.Separator());
                m.Add(K("Open…", "Ctrl+O", h, 0x11, 0x4F)); m.Add(K("Save", "Ctrl+S", h, 0x11, 0x53)); m.Add(K("Print…", "Ctrl+P", h, 0x11, 0x50)); m.Add(MI.Separator());
                MI cw = new MI("Close Window", delegate { N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }); cw.Off = !ok; m.Add(cw);
            }
            else if (name == "Edit")
            {
                m.Add(K("Undo", "Ctrl+Z", h, 0x11, 0x5A)); m.Add(K("Redo", "Ctrl+Y", h, 0x11, 0x59)); m.Add(MI.Separator());
                m.Add(K("Cut", "Ctrl+X", h, 0x11, 0x58)); m.Add(K("Copy", "Ctrl+C", h, 0x11, 0x43)); m.Add(K("Paste", "Ctrl+V", h, 0x11, 0x56)); m.Add(K("Select All", "Ctrl+A", h, 0x11, 0x41)); m.Add(MI.Separator());
                m.Add(K("Find…", "Ctrl+F", h, 0x11, 0x46));
            }
            else if (name == "View")
            {
                m.Add(K("Reload", "Ctrl+R", h, 0x11, 0x52)); m.Add(MI.Separator());
                m.Add(K("Zoom In", "Ctrl++", h, 0x11, 0xBB)); m.Add(K("Zoom Out", "Ctrl+-", h, 0x11, 0xBD)); m.Add(K("Actual Size", "Ctrl+0", h, 0x11, 0x30)); m.Add(MI.Separator());
                m.Add(K("Enter Full Screen", "F11", h, 0x7A));
            }
            else if (name == "Window")
            {
                MI mn = new MI("Minimize", delegate { N.ShowWindow(h, 6); }); mn.Off = !ok; m.Add(mn);
                MI zm = new MI(ok && N.IsZoomed(h) ? "Restore" : "Zoom", delegate { N.ShowWindow(h, N.IsZoomed(h) ? 9 : 3); }); zm.Off = !ok; m.Add(zm);
                List<WinInfo> w = Sh.EnumWins(); if (w.Count > 0) m.Add(MI.Separator());
                foreach (WinInfo x in w) { WinInfo xx = x; m.Add(new MI(Sh.Trim(x.Title, 46), delegate { N.Focus(xx.H); })); }
            }
            else
            {
                m.Add(K("Help", "F1", h, 0x70)); m.Add(MI.Separator());
                m.Add(new MI("StruturaOS Settings Folder", delegate { Sh.Run("explorer.exe", "\"" + Cfg.Dir + "\""); }));
            }
            Show(m, anchor);
        }
        void Tick()
        {
            clock.Text = DateTime.Now.ToString("ddd d MMM  HH:mm", CultureInfo.CurrentCulture);
            try
            {
                N.SPS ps; if (N.GetSystemPowerStatus(out ps)) batt.Text = ((ps.Flag & 128) != 0 || ps.Life == 255) ? "" : ps.Life + "%";
            }
            catch { }
        }
        public void SetFront(string name) { appName.Text = Sh.Trim(name, 40); }
        public void ApplyTheme()
        {
            Fg.Color = Sh.Light ? Color.FromRgb(0x10, 0x10, 0x12) : Colors.White;
            if (Handle != IntPtr.Zero) N.Blur(Handle, Sh.Light ? N.Abgr(0x70, 250, 250, 252) : N.Abgr(0x58, 16, 16, 20));
        }
        public void Place()
        {
            int thick = (int)Math.Round(H * Sh.Scale);
            if (Sh.Snapshot) { N.Place(Handle, 0, 0, N.GetSystemMetrics(0), thick); return; }
            N.RECT r = AppBar.Dock(Handle, true, thick, false);
            N.Place(Handle, r.L, r.T, r.R - r.L, r.B - r.T);
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).Handle; HwndSource src = HwndSource.FromHwnd(Handle);
            src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Hook); N.ToolStyle(Handle);
            Sh.Scale = src.CompositionTarget.TransformToDevice.M11; Sh.Light = Sh.ReadLight(); ApplyTheme();
            if (!Sh.Snapshot)
            {
                AppBar.Dock(Handle, true, (int)Math.Round(H * Sh.Scale), true); Place();
                uint mod = 0x4000, vk = 0x20; string hk = Cfg.Hotkey;
                if (hk.Contains("ctrl")) mod |= 2; if (hk.Contains("alt")) mod |= 1; if (hk.Contains("shift")) mod |= 4; if (hk.Contains("win")) mod |= 8;
                N.RegisterHotKey(Handle, 1, mod, vk);
                N.RegisterHotKey(Handle, 2, 0x4000 | 2 | 1 | 4, 0x51); N.RegisterHotKey(Handle, 3, 0x4000 | 8 | 1, 0x44); N.RegisterHotKey(Handle, 4, 0x4000 | 8 | 1, 0x54); // Ctrl+Alt+Shift+Q = emergency quit (restores taskbar)
            }
            else Place();
        }
        public void Enable() { Show(); AppBar.Dock(Handle, true, (int)Math.Round(H * Sh.Scale), true); Place(); }
        public void Disable() { try { AppBar.Remove(Handle); } catch { } Hide(); }
        public void Reassert() { try { if (Sh.Disabled || Handle == IntPtr.Zero || !IsVisible) return; N.RECT wa; N.SystemParametersInfo(0x30, 0, out wa, 0); if (wa.T < (int)Math.Round(H * Sh.Scale) - 1 || !N.IsTopmost(Handle)) { AppBar.Dock(Handle, true, (int)Math.Round(H * Sh.Scale), true); Place(); } else N.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); } catch (Exception ex) { Program.LogError("bar reassert " + ex.Message); } }
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == Tray.Msg) { handled = true; int ev = l.ToInt32() & 0xFFFF; if (ev == 0x205) Sh.TrayMenu(); else if (ev == 0x203 || ev == 0x202) AppWin.ShowIt(); }
            else if (msg == 0x312) { handled = true; int id = w.ToInt32(); if (id == 1) Sh.Spot.Toggle(); else if (id == 3) Sh.Dock.ToggleAutoHide(); else if (id == 4) Sh.ToggleTaskbar(); else Sh.Exit(); }
            else if (msg == (int)AppBar.Msg && w.ToInt32() == 1) Place();
            else if (msg == 0x1A) { Sh.Light = Sh.ReadLight(); ApplyTheme(); Sh.Dock.ApplyTheme(); }
            return IntPtr.Zero;
        }
    }

    // ------------------------------------------------------------------ dock
    class Slot
    {
        public Entry E; public string Key = ""; public Image Img; public Shapes.Rectangle Dot; public Shapes.Rectangle Line;
        public ScaleTransform Sc; public double S = 1, L = 1, LT = 1, LX, Off, OffY, Cx, Size; public long Bounce; public bool Dying; public Border Badge; public TextBlock BadgeText;
    }

    // One transparent window holds the whole Dock (pill + icons), so nothing is ever resized or re-stacked while animating: no flicker.
    // Mac-style minimize / restore: a short-lived window shows a DWM thumbnail of the real window and flies it to/from the Dock icon.
    class PreviewWin : Window
    {
        List<IntPtr> thumbs = new List<IntPtr>(); List<KeyValuePair<IntPtr, FrameworkElement>> items = new List<KeyValuePair<IntPtr, FrameworkElement>>(); IntPtr hwnd;
        public Action Leave;
        public PreviewWin()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight;
            MouseLeave += delegate { if (Leave != null) Leave(); };
        }
        public bool Over { get { return IsVisible && IsMouseOver; } }
        public void Clear() { foreach (IntPtr t in thumbs) N.DwmUnregisterThumbnail(t); thumbs.Clear(); items.Clear(); Hide(); Content = null; }
        public void ShowFor(List<WinInfo> wins, double centerPx, double bottomPx)
        {
            Clear(); double sc = Sh.Scale; bool light = Sh.Light;
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3) };
            foreach (WinInfo w in wins.Take(5))
            {
                N.RECT r; N.GetWindowRect(w.H, out r); double ar = Math.Max(0.5, Math.Min(2.2, (double)Math.Max(1, r.R - r.L) / Math.Max(1, r.B - r.T)));
                double tw = ar >= 1 ? 230 : 230 * ar * 1.0, th = ar >= 1 ? 230 / ar : 230; if (th > 150) { th = 150; tw = 150 * ar; }
                Border b = new Border { Margin = new Thickness(2), Padding = new Thickness(5), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                StackPanel sp = new StackPanel();
                TextBlock t = new TextBlock { Text = Sh.Trim(w.Title.Length > 0 ? w.Title : "Window", 30), FontSize = 12, Margin = new Thickness(2, 0, 2, 6), MaxWidth = Math.Max(tw, 120), TextTrimming = TextTrimming.CharacterEllipsis, Foreground = light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Direction = 270, Opacity = 0.55, Color = Colors.Black } };
                Border area = new Border { Width = Math.Max(tw, 120), Height = th, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)) };
                sp.Children.Add(t); sp.Children.Add(area); b.Child = sp; IntPtr h = w.H;
                b.MouseEnter += delegate { b.Background = new SolidColorBrush(Color.FromArgb(46, 128, 128, 128)); }; b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
                b.MouseLeftButtonUp += delegate { N.Focus(h); if (Leave != null) Leave(); };
                b.MouseDown += delegate (object s3, MouseButtonEventArgs ev3) { if (ev3.ChangedButton == MouseButton.Middle) { N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); if (Leave != null) Leave(); } };
                row.Children.Add(b); items.Add(new KeyValuePair<IntPtr, FrameworkElement>(w.H, area));
            }
            Border root = new Border { Child = row, Background = new SolidColorBrush(light ? Color.FromRgb(0xF2, 0xF2, 0xF5) : Color.FromRgb(0x2B, 0x2B, 0x30)), BorderBrush = new SolidColorBrush(light ? Color.FromRgb(0xC8, 0xC8, 0xCE) : Color.FromRgb(0x58, 0x58, 0x60)), BorderThickness = new Thickness(0.5), CornerRadius = new CornerRadius(12) };
            Content = root; Show(); hwnd = new WindowInteropHelper(this).Handle; N.ToolStyle(hwnd);
            int pref = 2; N.DwmSetWindowAttribute(hwnd, 33, ref pref, 4);
            UpdateLayout(); double wpx = ActualWidth * sc, hpx = ActualHeight * sc;
            int x = (int)(centerPx - wpx / 2), y = (int)(bottomPx - hpx); int sw = N.GetSystemMetrics(0); if (x + wpx > sw - 8) x = (int)(sw - 8 - wpx); if (x < 8) x = 8;
            N.Place(hwnd, x, y, (int)Math.Ceiling(wpx), (int)Math.Ceiling(hpx));
            foreach (KeyValuePair<IntPtr, FrameworkElement> kv in items)
            {
                IntPtr th2; if (N.DwmRegisterThumbnail(hwnd, kv.Key, out th2) != 0) continue; thumbs.Add(th2);
                Point tl = kv.Value.TransformToAncestor(this).Transform(new Point(0, 0));
                N.DTP d = new N.DTP(); d.Flags = 1 | 4 | 8; d.Opacity = 255; d.Visible = 1;
                d.Dest.L = (int)(tl.X * sc); d.Dest.T = (int)(tl.Y * sc); d.Dest.R = (int)((tl.X + kv.Value.ActualWidth) * sc); d.Dest.B = (int)((tl.Y + kv.Value.ActualHeight) * sc);
                N.DwmUpdateThumbnailProperties(th2, ref d);
            }
        }
    }

    class Dock : Window
    {
        public IntPtr Handle;
        Canvas cv = new Canvas(); Border pill = new Border(); Border[] soft = new Border[3]; Shapes.Rectangle hit = new Shapes.Rectangle();
        Border label = new Border(), tint = new Border(), spec = new Border(); ImageBrush vib; TextBlock labelText = new TextBlock();
        List<Slot> slots = new List<Slot>(); string sig = "", pendingSig = ""; double mouseX = -1; bool inside, attached; List<Entry> entries = new List<Entry>();
        double B, Gap = 6, Pad = 7, SepW = 10, MaxS, W, Hh, pillCur = -1, pillTarget; Stopwatch clock = Stopwatch.StartNew();
        double amt, amtV; long lastFrame = -1; // magnification amount 0..1 and its velocity
        Slot drag, downSlot; Point downPt; bool dragging, outside; int phIdx = -1; double dragX, dragY;
        double hideT = 1; bool wantHide; DateTime lastHot = DateTime.MinValue; DispatcherTimer hotTimer;
        int wy, wx, wpw, wph; bool shown = true; PreviewWin prev; Slot hoverSlot, prevSlot; DispatcherTimer prevTimer; DateTime hoverSince, lastOver = DateTime.Now;
        void HoverTick()
        {
            if (drag != null || Sh.Hidden) { HidePreview(); return; }
            if (!inside && (prev == null || !prev.IsVisible)) { prevTimer.Stop(); return; }
            bool pOver = prev != null && prev.Over;
            if (pOver) { lastOver = DateTime.Now; return; }
            if (inside && hoverSlot != null && hoverSlot.E.Wins.Count > 0 && !hoverSlot.Dying)
            {
                lastOver = DateTime.Now;
                if (prevSlot != hoverSlot && (DateTime.Now - hoverSince).TotalMilliseconds > 450)
                {
                    if (prev == null) { prev = new PreviewWin(); prev.Leave = HidePreview; }
                    prevSlot = hoverSlot; double s = Sh.Scale;
                    prev.ShowFor(hoverSlot.E.Wins, hoverSlot.Cx * s + wx, wy + (Hh - (B + Pad * 2)) * s - 10 * s);
                }
            }
            else if ((DateTime.Now - lastOver).TotalMilliseconds > 350) HidePreview();
        }
        public void HidePreviewNow() { HidePreview(); }
        void HidePreview() { prevSlot = null; if (prev != null && prev.IsVisible) { prev.Clear(); Program.TrimSoon(); } }

        public Dock()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
            AllowsTransparency = true; Background = Brushes.Transparent; Content = cv; SnapsToDevicePixels = false; AllowDrop = true; cv.AllowDrop = true;
            label.CornerRadius = new CornerRadius(7); label.Padding = new Thickness(11, 3, 11, 3); label.Child = labelText; label.Visibility = Visibility.Collapsed; label.IsHitTestVisible = false;
            labelText.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); labelText.FontSize = 13;
            hit.Fill = Brushes.Transparent; pill.CornerRadius = new CornerRadius(22); tint.CornerRadius = new CornerRadius(22); spec.CornerRadius = new CornerRadius(22); tint.IsHitTestVisible = false; spec.IsHitTestVisible = false; spec.BorderThickness = new Thickness(1); pill.BorderThickness = new Thickness(1);
            for (int i = 0; i < 3; i++) soft[i] = new Border { CornerRadius = new CornerRadius(22 + i * 2), Background = new SolidColorBrush(Color.FromArgb(14, 0, 0, 0)), IsHitTestVisible = false };
            cv.MouseMove += delegate (object s, MouseEventArgs e) { mouseX = e.GetPosition(cv).X; inside = true; if (!prevTimer.IsEnabled) prevTimer.Start(); if (drag == null) UpdateLabel(e.GetPosition(cv)); Attach(); };
            cv.MouseLeave += delegate { inside = false; if (drag == null) label.Visibility = Visibility.Collapsed; Attach(); };
            cv.DragOver += OnDragOver; cv.DragLeave += delegate { SetPh(-1); }; cv.Drop += OnDrop;
            hit.MouseRightButtonUp += delegate (object s, MouseButtonEventArgs e) { Point p = hit.PointToScreen(e.GetPosition(hit)); DockMenu(p); };
            Configure(Cfg.Size); if (Sh.Snapshot) hideT = 0;
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(4); t.Tick += delegate { if (drag == null) Refresh(false); }; t.Start(); // safety net; real updates are event driven
            prevTimer = new DispatcherTimer(); prevTimer.Interval = TimeSpan.FromMilliseconds(120); prevTimer.Tick += delegate { HoverTick(); };
            hotTimer = new DispatcherTimer(); hotTimer.Interval = TimeSpan.FromMilliseconds(70); hotTimer.Tick += delegate { HotCheck(); }; if (Cfg.AutoHide) hotTimer.Start();
        }
        void Configure(int size)
        {
            B = size; MaxS = Math.Max(1.0, (double)Cfg.Mag / Cfg.Size); Hh = Pad * 2 + B * MaxS + 44;
            Dock_Static();
        }
        void Dock_Static() { cv.Children.Clear(); foreach (Border b in soft) cv.Children.Add(b); cv.Children.Add(pill); cv.Children.Add(tint); cv.Children.Add(spec); cv.Children.Add(hit); cv.Children.Add(label); }

        public void ApplyTheme()
        {
            BitmapSource wp = Vibrancy.Build(Sh.Light);
            if (wp != null) { vib = new ImageBrush(wp); vib.ViewboxUnits = BrushMappingMode.RelativeToBoundingBox; vib.Stretch = Stretch.Fill; vib.Opacity = 0.92; pill.Background = vib; } else { vib = null; pill.Background = Sh.Light ? Lin(0xB4, 255, 255, 255, 0x82, 245, 246, 250) : Lin(0x8C, 74, 74, 84, 0x70, 40, 40, 48); }
            // layers: wallpaper vibrancy, tint, soft top light (meniscus), hairline specular rim
            tint.Background = Sh.Light ? Lin(0x70, 255, 255, 255, 0x40, 240, 244, 252) : Lin(0x62, 120, 124, 140, 0x58, 24, 26, 34);
            LinearGradientBrush rim = new LinearGradientBrush(); rim.StartPoint = new Point(0, 0); rim.EndPoint = new Point(1, 1);
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(Sh.Light ? (byte)220 : (byte)170, 255, 255, 255), 0)); rim.GradientStops.Add(new GradientStop(Color.FromArgb(34, 255, 255, 255), 0.4));
            rim.GradientStops.Add(new GradientStop(Color.FromArgb(12, 255, 255, 255), 0.6)); rim.GradientStops.Add(new GradientStop(Color.FromArgb(Sh.Light ? (byte)170 : (byte)110, 255, 255, 255), 1)); rim.Freeze(); spec.BorderBrush = rim;
            pill.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)); pill.BorderThickness = new Thickness(0.6);
            label.Background = new SolidColorBrush(Sh.Light ? Color.FromArgb(0xEC, 0xF6, 0xF6, 0xF8) : Color.FromArgb(0xEC, 0x30, 0x30, 0x34));
            label.BorderBrush = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)); label.BorderThickness = new Thickness(1);
            labelText.Foreground = Sh.Light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White;
        }
        static Brush Lin(int a1, int r1, int g1, int b1, int a2, int r2, int g2, int b2) { return new LinearGradientBrush(Color.FromArgb((byte)a1, (byte)r1, (byte)g1, (byte)b1), Color.FromArgb((byte)a2, (byte)r2, (byte)g2, (byte)b2), 90); }
        public static Point IconCenter(Entry e)
        {
            Dock d = Sh.Dock; double s = Sh.Scale;
            foreach (Slot sl in d.slots) if (sl.E == e || (sl.E.Name == e.Name && sl.E.Path == e.Path)) return new Point(sl.Cx * s + d.wx, d.wy + (d.Hh - d.Pad - B0(d) / 2) * s);
            return new Point(N.GetSystemMetrics(0) / 2, N.GetSystemMetrics(1) - 40);
        }
        static double B0(Dock d) { return d.B; }
        public void Bounce(Entry e) { foreach (Slot s in slots) if (s.E == e || (s.E.Name == e.Name && s.E.Path == e.Path)) s.Bounce = clock.ElapsedMilliseconds; Attach(); }

        static string KeyOf(Entry e) { return e.Sep ? "sep" : e.Trash ? "trash" : e.Pinned ? "p:" + e.Name + "|" + e.Path : (e.Path.Length > 0 ? "p:" + e.Name + "|" + e.Path : "r:" + e.Match); }

        public void Refresh(bool force)
        {
            List<WinInfo> wins = Sh.EnumWins(); Sh.Wins = wins; entries = Sh.Build(wins); Sh.CalmWindows(entries);
            string s = string.Join("|", entries.Select(delegate (Entry e) { return KeyOf(e) + ":" + (e.Wins.Count > 0 ? 1 : 0); }).ToArray());
            if (s == sig && !force) { pendingSig = ""; UpdateDots(); return; }
            if (!force && s != pendingSig && slots.Count > 0) { pendingSig = s; Program.Poke(); return; } // changes must be seen twice in a row: avoids flicker from half-created windows
            pendingSig = ""; sig = s; Rebuild();
        }
        string lastDots = "";
        static string EntryAumid(Entry e)
        {
            if (e.Match != null && e.Match.StartsWith("aumid:")) return e.Match.Substring(6);
            if (e.Path != null && e.Path.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase)) return e.Path.Substring(17);
            foreach (WinInfo w in e.Wins) { string a = Icons.Aumid(w.H); if (!string.IsNullOrEmpty(a)) return a; }
            return null;
        }
        void SetBadge(Slot sl)
        {
            if (sl.Badge == null) return; string a = EntryAumid(sl.E), t = a == null ? null : Badges.Get(a);
            if (t != null) { int n; if (int.TryParse(t, out n) && n > 99) t = "99+"; }
            if (t == null) { sl.Badge.Visibility = Visibility.Collapsed; return; }
            sl.BadgeText.Text = t; sl.Badge.Visibility = Visibility.Visible;
        }
        public Entry EntryOf(IntPtr h) { foreach (Entry e in entries) foreach (WinInfo w in e.Wins) if (w.H == h) return e; return null; }
        public Rect SlotRectPx(Entry e)
        {
            foreach (Slot sl in slots)
                if (!sl.Dying && sl.Img != null && (sl.E == e || sl.Key == KeyOf(e)))
                { double s = Sh.Scale; return new Rect(new Point(wx + (sl.Cx - B / 2) * s, wy + (Hh - Pad - B) * s), new Point(wx + (sl.Cx + B / 2) * s, wy + (Hh - Pad) * s)); }
            return Rect.Empty;
        }
        public void UpdateBadges() { foreach (Slot sl in slots) if (!sl.Dying) SetBadge(sl); Attach(); }
        void UpdateDots()
        {
            IntPtr fg = N.GetForegroundWindow(); string ds = fg.ToString() + string.Join(",", entries.Select(delegate (Entry x) { return x.Wins.Count + "." + x.Wins.Count(delegate (WinInfo w) { return N.IsIconic(w.H); }); }).ToArray());
            if (ds == lastDots) return; lastDots = ds; foreach (Slot b in slots) if (!b.Dying) SetBadge(b);
            foreach (Entry e in entries) foreach (Slot sl in slots) if (!sl.Dying && sl.Dot != null && KeyOf(e) == sl.Key)
            {
                bool open = e.Wins.Count > 0, front = open && e.Wins.Any(delegate (WinInfo w) { return w.H == fg; }), allMin = open && e.Wins.All(delegate (WinInfo w) { return N.IsIconic(w.H); });
                sl.Dot.Visibility = open ? Visibility.Visible : Visibility.Hidden; sl.Dot.Width = front ? 14 : 4; sl.Dot.Height = 4; sl.Dot.RadiusX = sl.Dot.RadiusY = 2;
                sl.Dot.Fill = new SolidColorBrush(allMin ? Color.FromArgb(235, 255, 176, 32) : Color.FromArgb(front ? (byte)245 : (byte)190, 255, 255, 255));
            }
            ApplyVisuals();
        }
        Dictionary<Slot, double> Snap() { Dictionary<Slot, double> d = new Dictionary<Slot, double>(); foreach (Slot s in slots) d[s] = s.LX + s.Off; return d; }
        void Flip(Dictionary<Slot, double> before) { foreach (Slot s in slots) { double b; if (before.TryGetValue(s, out b)) s.Off = b - s.LX; } }

        void Rebuild()
        {
            Dictionary<Slot, double> before = Snap();
            Dictionary<string, Slot> old = new Dictionary<string, Slot>(); foreach (Slot s in slots) if (!s.Dying) old[s.Key] = s;
            List<Slot> prev = slots, nl = new List<Slot>();
            foreach (Entry e in entries)
            {
                string k = KeyOf(e); Slot sl;
                if (old.TryGetValue(k, out sl)) { old.Remove(k); sl.E = e; if (sl.Img != null) { sl.Img.Source = e.Icon; sl.Dot.Visibility = e.Wins.Count > 0 ? Visibility.Visible : Visibility.Hidden; } if (sl.LT < 1) sl.LT = 1; }
                else { sl = MakeSlot(e, k); sl.L = 0; sl.LT = 1; }
                nl.Add(sl);
            }
            slots = nl;
            for (int i = 0; i < prev.Count; i++) { Slot s = prev[i]; if (nl.Contains(s)) continue; s.Dying = true; s.LT = 0; slots.Insert(Math.Min(i, slots.Count), s); }
            PlaceWindows(); ApplyTheme(); ComputeLayout(); Flip(before); if (pillCur < 0) pillCur = pillTarget; lastDots = ""; UpdateDots(); Attach(); ApplyVisuals();
        }
        Slot MakeSlot(Entry e, string key)
        {
            Slot sl = new Slot(); sl.E = e; sl.Key = key;
            if (e.Sep) { sl.Line = new Shapes.Rectangle { Width = 1, Fill = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)), IsHitTestVisible = false }; cv.Children.Insert(cv.Children.IndexOf(label), sl.Line); return sl; }
            sl.Sc = new ScaleTransform(1, 1); double bm = B * MaxS * Icons.F; sl.Img = new Image { Source = e.Icon, Stretch = Stretch.Uniform, Width = bm, Height = bm, RenderTransformOrigin = new Point(0, 0), RenderTransform = sl.Sc };
            RenderOptions.SetBitmapScalingMode(sl.Img, BitmapScalingMode.HighQuality);
            sl.Img.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs ev) { if (sl.Dying) return; downSlot = sl; downPt = ev.GetPosition(cv); dragging = false; sl.Img.CaptureMouse(); };
            sl.Img.MouseMove += delegate (object s, MouseEventArgs ev)
            {
                if (downSlot != sl || !sl.Img.IsMouseCaptured) return; Point p = ev.GetPosition(cv);
                if (!dragging && sl.E.Pinned && (p - downPt).Length > 7) { dragging = true; StartDrag(sl); }
                if (dragging) DragMove(p);
            };
            sl.Img.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs ev)
            {
                if (downSlot != sl) return; sl.Img.ReleaseMouseCapture(); bool was = dragging; downSlot = null; dragging = false;
                if (was) EndDrag(); else Sh.Activate(sl.E);
            };
            sl.Img.MouseDown += delegate (object s2, MouseButtonEventArgs ev2) { if (ev2.ChangedButton == MouseButton.Middle && !sl.Dying && sl.E.Path.Length > 0 && !sl.E.Trash) { Bounce(sl.E); Sh.Run(sl.E.Path, sl.E.Args); } };
            sl.Img.MouseRightButtonUp += delegate { Point p = sl.Img.PointToScreen(new Point(sl.Img.ActualWidth / 2, 0)); Sh.EntryMenu(sl.E, p); };
            int at = cv.Children.IndexOf(label); cv.Children.Insert(at, sl.Img);
            sl.Dot = new Shapes.Rectangle { Width = 4, Height = 4, Fill = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), Visibility = e.Wins.Count > 0 ? Visibility.Visible : Visibility.Hidden, IsHitTestVisible = false };
            cv.Children.Insert(cv.Children.IndexOf(label), sl.Dot);
            sl.BadgeText = new TextBlock { Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) };
            sl.Badge = new Border { Child = sl.BadgeText, Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x3B, 0x30)), CornerRadius = new CornerRadius(9), MinWidth = 18, Height = 18, Padding = new Thickness(5, 0, 5, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed, BorderBrush = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), BorderThickness = new Thickness(0.5) };
            cv.Children.Insert(cv.Children.IndexOf(label), sl.Badge); SetBadge(sl); return sl;
        }

        // ---- drag to reorder / drag out to remove
        void StartDrag(Slot sl)
        {
            Dictionary<Slot, double> before = Snap(); drag = sl; Panel.SetZIndex(sl.Img, 50); sl.Dot.Visibility = Visibility.Hidden; label.Visibility = Visibility.Collapsed;
            dragX = sl.LX + sl.Off + sl.Size / 2; phIdx = IndexFor(dragX, Order()); ComputeLayout(); Flip(before); Attach();
        }
        List<Slot> Order() { List<Slot> o = new List<Slot>(); foreach (Slot s in slots) if (s != drag) o.Add(s); return o; }
        int IndexFor(double x, List<Slot> o) { int idx = 0; for (int i = 0; i < o.Count; i++) if (o[i].E.Pinned && !o[i].Dying && o[i].Cx < x) idx = i + 1; return idx; }
        int PinIndex(int orderIdx, List<Slot> o) { int c = 0; for (int i = 0; i < orderIdx && i < o.Count; i++) if (o[i].E.Pinned && !o[i].Dying) c++; return c; }
        void SetPh(int v) { if (v == phIdx) return; Dictionary<Slot, double> before = Snap(); phIdx = v; ComputeLayout(); Flip(before); Attach(); }
        void DragMove(Point p)
        {
            dragX = p.X; dragY = p.Y; double pillTop = Hh - (B + Pad * 2); outside = p.Y < pillTop - 38;
            label.Visibility = outside ? Visibility.Visible : Visibility.Collapsed;
            if (outside) { labelText.Text = "Remove"; Canvas.SetLeft(label, p.X - 28); Canvas.SetTop(label, p.Y - B - 30); SetPh(-1); }
            else SetPh(IndexFor(p.X, Order()));
            Attach();
        }
        void EndDrag()
        {
            Slot sl = drag; if (sl == null) return; label.Visibility = Visibility.Collapsed;
            double dl = Canvas.GetLeft(sl.Img), dt = Canvas.GetTop(sl.Img); Dictionary<Slot, double> before = Snap();
            List<Slot> o = Order(); int pin = PinIndex(phIdx < 0 ? 0 : phIdx, o); bool remove = outside; drag = null; phIdx = -1; outside = false; Panel.SetZIndex(sl.Img, 0);
            if (remove) { Cfg.Pins.Remove(sl.E.P); Cfg.SavePins(); sl.Dying = true; sl.LT = 0; }
            else if (sl.E.P != null)
            {
                Cfg.Pins.Remove(sl.E.P); Cfg.Pins.Insert(Math.Min(pin, Cfg.Pins.Count), sl.E.P); Cfg.SavePins();
                slots.Remove(sl); int at = 0, seen = 0; for (int i = 0; i < slots.Count; i++) { if (seen == pin) break; at = i + 1; if (slots[i].E.Pinned && !slots[i].Dying) seen++; } slots.Insert(pin == 0 ? 0 : at, sl);
            }
            else if (sl.E.Path.Length > 0 || sl.E.Wins.Count > 0) Sh.PinAt(sl.E, pin);
            ComputeLayout(); Flip(before); sl.Off = (dl + (Icons.F - 1) / 2 * sl.Size) - sl.LX; sl.OffY = (dt + (Icons.F - 1) / 2 * sl.Size) - (Hh - Pad - sl.Size);
            sl.Dot.Visibility = sl.E.Wins.Count > 0 ? Visibility.Visible : Visibility.Hidden; Attach(); Refresh(true);
        }

        // ---- drop files / shortcuts / folders onto the dock to add them
        void OnDragOver(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || UrlOf(e.Data) != null)
            {
                e.Effects = DragDropEffects.Copy; Slot on = OnIcon(e.GetPosition(cv).X);
                if (on != null && e.Data.GetDataPresent(DataFormats.FileDrop)) { SetPh(-1); mouseX = e.GetPosition(cv).X; inside = true; } else SetPh(IndexFor(e.GetPosition(cv).X, slots)); Attach();
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
        }
        Slot OnIcon(double x) { foreach (Slot sl in slots) if (!sl.E.Sep && !sl.Dying && Math.Abs(x - sl.Cx) < sl.Size * 0.42 && (sl.E.Trash || sl.E.Path.Length > 0)) return sl; return null; }
        void OnDrop(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                Slot on = OnIcon(e.GetPosition(cv).X); string[] fs = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (on != null) { SetPh(-1); if (on.E.Trash) N.Recycle(fs); else { Bounce(on.E); foreach (string f in fs) Sh.Run(on.E.Path, (on.E.Args + " \"" + f + "\"").Trim()); } return; }
            }
            string url = UrlOf(e.Data); if (!e.Data.GetDataPresent(DataFormats.FileDrop) && url == null) return;
            int pin = PinIndex(phIdx < 0 ? slots.Count : phIdx, slots); SetPh(-1);
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) AddFiles((string[])e.Data.GetData(DataFormats.FileDrop), pin); else AddFiles(new string[] { url }, pin);
        }
        static string UrlOf(IDataObject d)
        {
            try { if (d.GetDataPresent(DataFormats.UnicodeText)) { string t = ((string)d.GetData(DataFormats.UnicodeText)).Trim(); if (t.StartsWith("http://") || t.StartsWith("https://")) return t.Split('\n')[0].Trim(); } } catch { }
            return null;
        }
        public void AddFiles(string[] files, int pin)
        {
            foreach (string f in files)
            {
                Pin p; string fu = f.Trim(); if (!fu.Contains("://") && !File.Exists(fu) && !Directory.Exists(fu) && fu.Contains(".") && !fu.Contains("\\")) fu = "https://" + fu;
                if (fu.StartsWith("http://") || fu.StartsWith("https://")) { p = new Pin(); p.Path = fu; string h = fu.Substring(fu.IndexOf("://") + 3).Split('/')[0]; if (h.StartsWith("www.")) h = h.Substring(4); string[] hp = h.Split('.'); h = hp.Length > 1 ? hp[hp.Length - 2] : h; p.Name = h.Length > 0 ? char.ToUpper(h[0]) + h.Substring(1) : fu; }
                else p = Sh.PinFromFile(f);
                if (p == null) continue;
                if (Cfg.Pins.Any(delegate (Pin x) { return x.Path.Equals(p.Path, StringComparison.OrdinalIgnoreCase) && x.Args == p.Args; })) continue;
                Cfg.Pins.Insert(Math.Min(pin < 0 ? Cfg.Pins.Count : pin++, Cfg.Pins.Count), p);
            }
            Cfg.SavePins(); Refresh(true);
        }

        // ---- right-click on the dock itself
        void DockMenu(Point screenPx)
        {
            List<MI> m = new List<MI>();
            m.Add(new MI("Add Application…", delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Title = "Add to Dock"; d.Filter = "Programs and shortcuts|*.exe;*.lnk|All files|*.*"; d.Multiselect = true;
                if (d.ShowDialog() == true) AddFiles(d.FileNames, -1);
            }));
            m.Add(new MI("Add Folder…", delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Title = "Choose a folder to add to the Dock"; d.ValidateNames = false; d.CheckFileExists = false; d.CheckPathExists = true; d.FileName = "Select this folder";
                if (d.ShowDialog() == true) { string dir = System.IO.Path.GetDirectoryName(d.FileName); if (!string.IsNullOrEmpty(dir)) AddFiles(new string[] { dir }, -1); }
            }));
            m.Add(new MI("Add Website…", delegate { string u = AskUrl(); if (u != null) AddFiles(new string[] { u }, -1); }));
            m.Add(MI.Separator());
            int[] sizes = { 32, 38, 44, 52, 60 }; string[] names = { "Smallest", "Small", "Medium", "Large", "Largest" };
            for (int i = 0; i < sizes.Length; i++) { int sz = sizes[i]; MI it = new MI((Cfg.Size == sz ? "✓ " : "    ") + names[i], delegate { SetSize(sz); }); m.Add(it); }
            m.Add(MI.Separator());
            m.Add(new MI((Cfg.AutoHide ? "✓ " : "    ") + "Automatically Hide the Dock", delegate { ToggleAutoHide(); }));
            m.Add(new MI((Sh.AutoStart ? "✓ " : "    ") + "Open at Windows startup", delegate { Sh.SetAutoStart(!Sh.AutoStart); }));
            m.Add(new MI("Quit StruturaOS (restore Windows)", delegate { Sh.Exit(); }));
            m.Add(new MI("Open Dock Folder", delegate { Sh.Run("explorer.exe", "\"" + Cfg.Dir + "\""); }));
            new MenuWin(m).ShowAt(screenPx.X, screenPx.Y, true);
        }
        static string AskUrl()
        {
            Window w = new Window(); w.Title = "Add Website to Dock"; w.Width = 380; w.SizeToContent = SizeToContent.Height; w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.Topmost = true; w.ResizeMode = ResizeMode.NoResize;
            StackPanel sp = new StackPanel(); sp.Margin = new Thickness(16);
            TextBox tb = new TextBox(); tb.Text = "https://"; tb.Padding = new Thickness(6); tb.FontSize = 14; Button ok = new Button(); ok.Content = "Add"; ok.IsDefault = true; ok.Margin = new Thickness(0, 12, 0, 0); ok.Padding = new Thickness(18, 5, 18, 5); ok.HorizontalAlignment = HorizontalAlignment.Right;
            string res = null; ok.Click += delegate { res = tb.Text.Trim(); w.Close(); };
            sp.Children.Add(new TextBlock { Text = "Website address", Margin = new Thickness(0, 0, 0, 6) }); sp.Children.Add(tb); sp.Children.Add(ok); w.Content = sp;
            w.Loaded += delegate { tb.Focus(); tb.CaretIndex = tb.Text.Length; }; w.ShowDialog();
            return string.IsNullOrEmpty(res) || res == "https://" ? null : res;
        }
        public void SetSize(int n)
        {
            Cfg.Size = n; Cfg.Mag = (int)Math.Round(n * 1.6); Cfg.SaveConfig(); foreach (Slot s in slots) { } slots.Clear(); sig = ""; pillCur = -1;
            Configure(n); PlaceWindows(); if (!Sh.Snapshot && !Cfg.AutoHide) AppBar.Dock(Handle, false, Reserve(), false); Refresh(true);
        }
        public void ToggleAutoHide()
        {
            Cfg.AutoHide = !Cfg.AutoHide; Cfg.SaveConfig();
            if (Cfg.AutoHide) { AppBar.Remove(Handle); hotTimer.Start(); wantHide = false; lastHot = DateTime.Now; }
            else { hotTimer.Stop(); wantHide = false; AppBar.Dock(Handle, false, Reserve(), true); }
            PlaceWindows(); Attach();
        }
        int Reserve() { return (int)Math.Round((B + Pad * 2 + Cfg.Margin + 2) * Sh.Scale); }

        // ---- layout + animation
        void ComputeLayout()
        {
            List<Slot> o = Order(); double total = 0;
            for (int i = 0; i < o.Count; i++) { if (i == phIdx) total += B + Gap; total += Wd(o[i]) + Gap * o[i].L; }
            if (phIdx >= o.Count) total += B + Gap; total -= Gap; if (o.Count == 0) total = 0;
            double x = (W - total) / 2;
            for (int i = 0; i < o.Count; i++) { if (i == phIdx) x += B + Gap; o[i].LX = x; o[i].Size = o[i].E.Sep ? SepW : B * o[i].S * o[i].L; x += Wd(o[i]) + Gap * o[i].L; }
            pillTarget = total + Pad * 2;
        }
        double Wd(Slot s) { return s.E.Sep ? SepW * s.L : B * s.S * s.L; }

        void ApplyVisuals()
        {
            double iconBottom = Hh - Pad; long now = clock.ElapsedMilliseconds; double pw = Math.Max(0, pillCur), left = (W - pw) / 2, ph = B + Pad * 2, top = Hh - ph;
            foreach (Slot sl in slots)
            {
                if (sl.E.Sep) { Canvas.SetLeft(sl.Line, sl.LX + sl.Off + SepW * sl.L / 2); Canvas.SetTop(sl.Line, iconBottom - B + 4); sl.Line.Height = B - 8; sl.Line.Opacity = sl.L; continue; }
                double size = B * sl.S * sl.L, by = 0; long dt = now - sl.Bounce; sl.Size = size;
                if (sl.Bounce > 0 && dt < 1400) by = Math.Abs(Math.Sin(dt / 700.0 * Math.PI)) * B * 0.42;
                double box = Math.Max(1, size * Icons.F), extra = (box - size) / 2; sl.Sc.ScaleX = sl.Sc.ScaleY = Math.Max(0.01, box / (B * MaxS * Icons.F)); sl.Img.Opacity = Math.Min(1, sl.L * 1.2);
                if (sl == drag) { Canvas.SetLeft(sl.Img, dragX - box / 2); Canvas.SetTop(sl.Img, dragY - box / 2); sl.Cx = dragX; continue; }
                double lx = sl.LX + sl.Off; Canvas.SetLeft(sl.Img, lx - extra); Canvas.SetTop(sl.Img, iconBottom - size - by + sl.OffY - extra); sl.Cx = lx + size / 2;
                Canvas.SetLeft(sl.Dot, lx + size / 2 - sl.Dot.Width / 2); Canvas.SetTop(sl.Dot, Hh - 7); sl.Dot.Opacity = sl.L;
                if (sl.Badge != null && sl.Badge.Visibility == Visibility.Visible) { double bw = Math.Max(18, sl.Badge.ActualWidth); Canvas.SetLeft(sl.Badge, lx + size - bw * 0.72); Canvas.SetTop(sl.Badge, iconBottom - size - by + sl.OffY - 5); sl.Badge.Opacity = sl.L; }
            }
            for (int i = 0; i < 3; i++) { double g = (i + 1) * 2.2; soft[i].Width = pw + g * 2; soft[i].Height = ph + g * 1.4; Canvas.SetLeft(soft[i], left - g); Canvas.SetTop(soft[i], top - g * 0.4 + 1.5); }
            pill.Width = pw; pill.Height = ph; Canvas.SetLeft(pill, left); Canvas.SetTop(pill, top);
            Canvas.SetLeft(hit, left); Canvas.SetTop(hit, top); hit.Width = pw; hit.Height = ph;
            tint.Width = pw; tint.Height = ph; Canvas.SetLeft(tint, left); Canvas.SetTop(tint, top); spec.Width = pw; spec.Height = ph; Canvas.SetLeft(spec, left); Canvas.SetTop(spec, top);
            if (vib != null && pw > 1) { double sc = Sh.Scale, sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1); vib.Viewbox = new Rect((wx + left * sc) / sw, (wy + top * sc) / sh, pw * sc / sw, ph * sc / sh); }
        }
        void PlaceWindows()
        {
            double s = Sh.Scale; int sw = N.GetSystemMetrics(0), sh = N.GetSystemMetrics(1); double need = Math.Min(sw / s, (slots.Count + 2) * (B * MaxS + Gap) + Pad * 2 + 260); wpw = (int)Math.Round(need * s); wx = (sw - wpw) / 2; wph = (int)Math.Round(Hh * s); W = need; cv.Width = W; cv.Height = Hh;
            int margin = (int)Math.Round(Cfg.Margin * s); wy = sh - margin - wph;
            if (!Sh.Snapshot && !Cfg.AutoHide) AppBar.Dock(Handle, false, Reserve(), false);
            ApplyWindow();
        }
        void ApplyWindow()
        {
            if (Handle == IntPtr.Zero || Sh.Disabled) return;
            int off = (int)Math.Round(hideT * (wph + 24 * Sh.Scale)); bool vis = hideT < 0.985;
            if (vis != shown) { shown = vis; N.ShowWindow(Handle, vis ? 4 : 0); }
            if (vis) N.Place(Handle, wx, wy + off, wpw, wph);
        }

        void HotCheck()
        {
            N.POINT p; if (!N.GetCursorPos(out p) || !Cfg.AutoHide) return; int sh = N.GetSystemMetrics(1);
            bool hot = p.Y >= sh - 2 || (hideT < 0.9 && p.Y >= wy + wph - (int)((B + Pad * 2 + 30) * Sh.Scale)) || drag != null;
            if (hot) lastHot = DateTime.Now; bool want = (DateTime.Now - lastHot).TotalMilliseconds > 500 && !Sh.Hidden; if (want != wantHide) { wantHide = want; Attach(); }
        }
        void Attach() { if (!attached) { CompositionTarget.Rendering += OnFrame; attached = true; } }
        void OnFrame(object s, EventArgs e)
        {
            bool busy = false; long now = clock.ElapsedMilliseconds; double range = B * 2.6;
            double dt = lastFrame < 0 ? 1 / 60.0 : Math.Min(0.05, Math.Max(0.001, (now - lastFrame) / 1000.0)); lastFrame = now;
            double k20 = 1 - Math.Exp(-dt * 13.0), k74 = Math.Exp(-dt * 18.0), k78 = Math.Exp(-dt * 15.0); // the old per-frame factors, now time-based
            bool mag = inside && drag == null && phIdx < 0 && Cfg.Mag > Cfg.Size;
            // critically damped spring (no overshoot): magnification eases in and out in about 0.2 s
            { const double om = 30; double target = mag ? 1 : 0, dist = amt - target, c = amtV + om * dist, decay = Math.Exp(-om * dt), next = (dist + c * dt) * decay; amtV = (c - om * (dist + c * dt)) * decay; amt = target + next; if (Math.Abs(next) < 0.001 && Math.Abs(amtV) < 0.01) { amt = target; amtV = 0; } else busy = true; }
            // the zoom is read from where each icon rests, not where it currently is, so growing icons never push the curve around (no wobble)
            List<Slot> ord = Order(); double restTotal = 0; foreach (Slot o in ord) restTotal += (o.E.Sep ? SepW : B) * o.L + Gap * o.L; restTotal -= Gap;
            double rx = (W - restTotal) / 2, strength = (MaxS - 1) * amt;
            foreach (Slot o in ord) { double w = (o.E.Sep ? SepW : B) * o.L; double rc = rx + w / 2; rx += w + Gap * o.L; if (o.E.Sep) continue; double d = Math.Min(1, Math.Abs(rc - mouseX) / range); o.S = 1 + strength * (1 - 3 * d * d + 2 * d * d * d); }
            foreach (Slot sl in slots)
            {
                double dl = sl.LT - sl.L; if (Math.Abs(dl) > 0.01) { sl.L += dl * k20; busy = true; } else sl.L = sl.LT;
                if (!sl.E.Sep && sl.Bounce > 0 && now - sl.Bounce < 1400) busy = true;
                if (Math.Abs(sl.Off) > 0.3) { sl.Off *= k74; busy = true; } else sl.Off = 0;
                if (Math.Abs(sl.OffY) > 0.3) { sl.OffY *= k78; busy = true; } else sl.OffY = 0;
            }
            for (int i = slots.Count - 1; i >= 0; i--) { Slot sl = slots[i]; if (sl.Dying && sl.L < 0.03) { if (sl.Img != null) { cv.Children.Remove(sl.Img); cv.Children.Remove(sl.Dot); } if (sl.Line != null) cv.Children.Remove(sl.Line); slots.RemoveAt(i); } }
            ComputeLayout(); if (pillCur < 0) pillCur = pillTarget; if (Math.Abs(pillTarget - pillCur) > 0.5) { pillCur += (pillTarget - pillCur) * (1 - Math.Exp(-dt * 21.0)); busy = true; } else pillCur = pillTarget;
            bool hideBusy = false; double ht = (Cfg.AutoHide && wantHide) ? 1 : 0; if (Math.Abs(ht - hideT) > 0.004) { hideT += (ht - hideT) * k20; hideBusy = true; } else hideT = ht;
            ApplyVisuals(); if (hideBusy) ApplyWindow();
            if (!busy && !hideBusy && !inside && drag == null) { CompositionTarget.Rendering -= OnFrame; attached = false; lastFrame = -1; Program.TrimSoon(); }
        }
        void UpdateLabel(Point p)
        {
            Slot best = null; foreach (Slot sl in slots) if (!sl.E.Sep && !sl.Dying && Math.Abs(p.X - sl.Cx) < sl.Size / 2 + Gap / 2) best = sl;
            if (best != hoverSlot) { hoverSlot = best; hoverSince = DateTime.Now; }
            if (best == null || best.E.Name.Length == 0) { label.Visibility = Visibility.Collapsed; return; }
            labelText.Text = best.E.Name; label.Visibility = Visibility.Visible; label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, best.Cx - label.DesiredSize.Width / 2); Canvas.SetTop(label, Hh - Pad - best.Size - 38);
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); Handle = new WindowInteropHelper(this).Handle; HwndSource.FromHwnd(Handle).CompositionTarget.BackgroundColor = Colors.Transparent; N.ToolStyle(Handle);
        }
        public void Start()
        {
            Show(); ApplyTheme(); Refresh(true);
            if (!Sh.Snapshot && !Cfg.AutoHide) AppBar.Dock(Handle, false, Reserve(), true);
            wantHide = Cfg.AutoHide; PlaceWindows(); Attach(); ApplyVisuals();
        }
        public List<Entry> PinnedIdle() { return entries.Where(delegate (Entry e) { return e.Pinned && !e.Sep && !e.Trash && e.Wins.Count == 0; }).ToList(); }
        public void Enable() { Show(); Refresh(true); AppBar.Dock(Handle, false, Reserve(), true); PlaceWindows(); ApplyVisuals(); }
        public void Disable() { try { AppBar.Remove(Handle); } catch { } Hide(); }
        public void SetVisible(bool v) { if (Sh.Disabled) return; Visibility = v ? Visibility.Visible : Visibility.Hidden; }
        public Canvas Canvas_ { get { return cv; } }
        public Size Dip { get { return new Size(W, Hh); } }
    }

    // ------------------------------------------------------------------ spotlight
    static class Calc
    {
        static string t; static int i;
        public static bool TryEval(string expr, out double v)
        {
            t = expr.Replace(" ", ""); i = 0; v = 0;
            try { v = Add(); return i == t.Length && !double.IsNaN(v) && !double.IsInfinity(v); } catch { return false; }
        }
        static double Add() { double a = Mul(); while (i < t.Length && (t[i] == '+' || t[i] == '-')) { char o = t[i++]; double b = Mul(); a = o == '+' ? a + b : a - b; } return a; }
        static double Mul() { double a = Un(); while (i < t.Length && (t[i] == '*' || t[i] == '/')) { char o = t[i++]; double b = Un(); a = o == '*' ? a * b : a / b; } return a; }
        static double Un() { if (i < t.Length && t[i] == '-') { i++; return -Un(); } double a = Atom(); while (i < t.Length && t[i] == '%') { i++; a /= 100; } return a; }
        static double Atom()
        {
            if (i < t.Length && t[i] == '(') { i++; double a = Add(); if (i >= t.Length || t[i] != ')') throw new FormatException(); i++; return a; }
            int s = i; while (i < t.Length && (char.IsDigit(t[i]) || t[i] == '.')) i++; if (s == i) throw new FormatException();
            return double.Parse(t.Substring(s, i - s), CultureInfo.InvariantCulture);
        }
    }

    class Hit { public string Name = "", Target = "", Kind = ""; public string Calc; }

    class Spot : Window
    {
        TextBox tb = new TextBox(); StackPanel list = new StackPanel(); List<Hit> hits = new List<Hit>(); int sel;
        static List<Hit> index = new List<Hit>(); static DateTime built = DateTime.MinValue;

        public Spot()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = 680; SizeToContent = SizeToContent.Height; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            tb.FontSize = 24; tb.FontWeight = FontWeights.Light; tb.BorderThickness = new Thickness(0); tb.Background = Brushes.Transparent; tb.Padding = new Thickness(18, 12, 18, 12); tb.CaretBrush = Brushes.Gray;
            StackPanel sp = new StackPanel(); sp.Children.Add(tb); sp.Children.Add(list);
            Content = new Border { Margin = new Thickness(20), CornerRadius = new CornerRadius(16), Child = sp, Name = "box" };
            tb.TextChanged += delegate { sel = 0; Query(); };
            PreviewKeyDown += OnKey; Deactivated += delegate { HideSpot(); };
        }
        void Theme()
        {
            Border b = (Border)Content; b.Background = new SolidColorBrush(Sh.Light ? Color.FromArgb(0xF0, 0xF6, 0xF6, 0xF8) : Color.FromArgb(0xF0, 0x2A, 0x2A, 0x2E));
            tb.Foreground = Sh.Light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White;
        }
        public void Toggle() { if (IsVisible) HideSpot(); else ShowSpot(); }
        void HideSpot() { if (IsVisible) Hide(); }
        void ShowSpot()
        {
            Theme(); tb.Text = ""; sel = 0; Left = (SystemParameters.PrimaryScreenWidth - Width) / 2; Top = SystemParameters.PrimaryScreenHeight * 0.18; list.Children.Clear();
            if ((DateTime.Now - built).TotalSeconds > 60) BuildIndex();
            Show(); MenuWin.Pop((FrameworkElement)Content, false); N.Focus(new WindowInteropHelper(this).Handle); Activate(); tb.Focus(); Keyboard.Focus(tb);
        }
        static void BuildIndex()
        {
            built = DateTime.Now; index = new List<Hit>();
            string[] dirs = { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) + "\\Programs", Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) + "\\Programs", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) };
            foreach (string d in dirs)
            {
                try { if (!Directory.Exists(d)) continue; foreach (string f in Directory.EnumerateFiles(d, "*.*", SearchOption.AllDirectories)) { string ext = System.IO.Path.GetExtension(f).ToLower(); if (ext == ".lnk" || ext == ".url" || ext == ".exe") { Hit h = new Hit(); h.Name = System.IO.Path.GetFileNameWithoutExtension(f); h.Target = f; h.Kind = "Application"; index.Add(h); } } } catch { }
            }
            string[][] b = { new[] { "Settings", "ms-settings:" }, new[] { "Task Manager", "taskmgr.exe" }, new[] { "Calculator", "calc.exe" }, new[] { "Command Prompt", "cmd.exe" }, new[] { "PowerShell", "powershell.exe" }, new[] { "Control Panel", "control.exe" }, new[] { "Notepad", "notepad.exe" }, new[] { "Downloads", "shell:Downloads" }, new[] { "Documents", "shell:Personal" }, new[] { "Recycle Bin", "shell:RecycleBinFolder" } };
            foreach (string[] x in b) { Hit h = new Hit(); h.Name = x[0]; h.Target = x[1]; h.Kind = "System"; index.Add(h); }
        }
        void Query()
        {
            string q = tb.Text.Trim(); hits.Clear();
            if (q.Length > 0)
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(q, @"^[\d\s+\-*/().,%]+$") && System.Text.RegularExpressions.Regex.IsMatch(q, @"[+\-*/]"))
                {
                    double cv; if (Calc.TryEval(q.Replace(',', '.'), out cv)) { Hit c = new Hit(); c.Calc = cv.ToString("0.##########", CultureInfo.InvariantCulture); c.Name = q + " = " + c.Calc; c.Kind = "Calculator"; hits.Add(c); }
                }
                string ql = q.ToLower();
                var found = index.Where(delegate (Hit h) { return h.Name.ToLower().Contains(ql); }).OrderBy(delegate (Hit h) { return h.Name.ToLower().StartsWith(ql) ? 0 : 1; }).ThenBy(delegate (Hit h) { return h.Name.Length; }).Take(6);
                hits.AddRange(found);
                Hit w = new Hit(); w.Name = "Search the web for \u201C" + q + "\u201D"; w.Kind = "Web"; w.Target = "https://www.google.com/search?q=" + Uri.EscapeDataString(q); hits.Add(w);
            }
            Draw();
        }
        void Draw()
        {
            list.Children.Clear(); if (hits.Count == 0) return;
            list.Children.Add(new Shapes.Rectangle { Height = 1, Fill = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)) });
            Brush fg = Sh.Light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White;
            for (int i = 0; i < hits.Count; i++)
            {
                Hit h = hits[i]; int idx = i; bool on = i == sel;
                Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Image im = new Image { Width = 28, Height = 28, Source = h.Kind == "Application" || h.Kind == "System" ? Icons.Shell(h.Target) : null }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); g.Children.Add(im);
                TextBlock n = new TextBlock { Text = h.Name, FontSize = 15, Foreground = on ? Brushes.White : fg, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(n, 1); g.Children.Add(n);
                TextBlock k = new TextBlock { Text = h.Kind, FontSize = 12, Opacity = 0.6, Foreground = on ? Brushes.White : fg, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(k, 2); g.Children.Add(k);
                Border row = new Border { Child = g, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(6, 3, 6, 3), CornerRadius = new CornerRadius(8), Background = on ? new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF)) : Brushes.Transparent };
                row.MouseLeftButtonUp += delegate { Go(hits[idx]); };
                list.Children.Add(row);
            }
        }
        void OnKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { HideSpot(); e.Handled = true; }
            else if (e.Key == Key.Down) { if (hits.Count > 0) { sel = (sel + 1) % hits.Count; Draw(); } e.Handled = true; }
            else if (e.Key == Key.Up) { if (hits.Count > 0) { sel = (sel + hits.Count - 1) % hits.Count; Draw(); } e.Handled = true; }
            else if (e.Key == Key.Enter) { if (hits.Count > 0) Go(hits[sel]); e.Handled = true; }
        }
        void Go(Hit h)
        {
            HideSpot();
            if (h.Calc != null) { try { Clipboard.SetText(h.Calc); } catch { } return; }
            Sh.Run(h.Target, "");
        }
    }

    // Cheap "glass": the wallpaper is read once, shrunk, blurred and saturated; the Dock pill just shows the part of it that lies under the pill.
    static class Vibrancy
    {
        public static BitmapSource Build(bool light)
        {
            try
            {
                string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
                if (!File.Exists(f)) return null;
                BitmapImage bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 240; bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; bi.UriSource = new Uri(f); bi.EndInit();
                BitmapSource c = new FormatConvertedBitmap(bi, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; byte[] px = new byte[w * h * 4]; c.CopyPixels(px, w * 4, 0);
                for (int pass = 0; pass < 3; pass++) { Box(px, w, h, 4, true); Box(px, w, h, 4, false); }
                for (int i = 0; i < px.Length; i += 4)
                {
                    double b = px[i], g = px[i + 1], r = px[i + 2], l = 0.299 * r + 0.587 * g + 0.114 * b;
                    r = l + (r - l) * 1.3; g = l + (g - l) * 1.3; b = l + (b - l) * 1.3; double k = light ? 1.12 : 0.9;
                    px[i] = Cl(b * k); px[i + 1] = Cl(g * k); px[i + 2] = Cl(r * k); px[i + 3] = 255;
                }
                BitmapSource o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4); o.Freeze(); return o;
            }
            catch { return null; }
        }
        static byte Cl(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }
        static void Box(byte[] px, int w, int h, int rad, bool horiz)
        {
            int n = horiz ? w : h, m = horiz ? h : w; int[] acc = new int[3]; byte[] line = new byte[n * 3];
            for (int j = 0; j < m; j++)
            {
                for (int i = 0; i < n; i++) { int idx = horiz ? (j * w + i) * 4 : (i * w + j) * 4; line[i * 3] = px[idx]; line[i * 3 + 1] = px[idx + 1]; line[i * 3 + 2] = px[idx + 2]; }
                for (int i = 0; i < n; i++)
                {
                    int a = Math.Max(0, i - rad), z = Math.Min(n - 1, i + rad), cnt = z - a + 1; acc[0] = acc[1] = acc[2] = 0;
                    for (int q = a; q <= z; q++) { acc[0] += line[q * 3]; acc[1] += line[q * 3 + 1]; acc[2] += line[q * 3 + 2]; }
                    int idx = horiz ? (j * w + i) * 4 : (i * w + j) * 4; px[idx] = (byte)(acc[0] / cnt); px[idx + 1] = (byte)(acc[1] / cnt); px[idx + 2] = (byte)(acc[2] / cnt);
                }
            }
        }
    }

    // ------------------------------------------------------------------ quick settings panel (brightness, sound, network...)
    static class AudioVol
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { int A(); int GetDefaultAudioEndpoint(int flow, int role, out IDev dev); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVol { int a(); int b(); int c(); int d(float v, ref Guid g); int SetScalar(float v, ref Guid g); int e(out float v); int GetScalar(out float v); int f(); int g(); int h(); int i(); int j(); int SetMute(bool m, ref Guid g); int GetMute(out bool m); }
        static IVol Vol() { try { IEnum e = (IEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); IDev d; e.GetDefaultAudioEndpoint(0, 1, out d); Guid iid = typeof(IVol).GUID; object o; d.Activate(ref iid, 23, IntPtr.Zero, out o); return (IVol)o; } catch { return null; } }
        public static double Get() { IVol v = Vol(); float f = 0; if (v != null) v.GetScalar(out f); return f; }
        public static void Set(double x) { IVol v = Vol(); Guid g = Guid.Empty; if (v != null) v.SetScalar((float)Math.Max(0, Math.Min(1, x)), ref g); }
    }
    static class Bright
    {
        public static double Get() { try { using (System.Management.ManagementObjectSearcher q = new System.Management.ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (System.Management.ManagementObject o in q.Get()) return Convert.ToDouble(o["CurrentBrightness"]) / 100.0; } catch { } return -1; }
        public static void Set(double x)
        {
            try { using (System.Management.ManagementObjectSearcher q = new System.Management.ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject o in q.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(1, Math.Min(100, (int)(x * 100))) }); } catch { }
        }
    }
    class QuickPanel : Window
    {
        public static QuickPanel Cur;
        public static void Toggle() { if (Cur != null) { try { Cur.Close(); } catch { } Cur = null; return; } Cur = new QuickPanel(); Cur.ShowPanel(); }
        bool closed; void SafeClose() { if (closed) return; closed = true; try { Close(); } catch { } if (Cur == this) Cur = null; Program.TrimSoon(); }
        Brush fg, tile; StackPanel sp; int briIdx; DateTime lastSet = DateTime.MinValue;
        Grid Slider(string glyph, double v, Action<double> set, Action<double> done)
        {
            Grid g = new Grid { Height = 30, Margin = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent };
            Border track = new Border { CornerRadius = new CornerRadius(15), Background = tile }; Border fill = new Border { CornerRadius = new CornerRadius(15), Background = Sh.Light ? new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x24)) : Brushes.White, HorizontalAlignment = HorizontalAlignment.Left };
            TextBlock ic = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Sh.Light ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x34)), IsHitTestVisible = false };
            g.Children.Add(track); g.Children.Add(fill); g.Children.Add(ic); double cur = Math.Max(0, Math.Min(1, v));
            Action<double> layout = delegate (double w) { fill.Width = Math.Max(30, 30 + (w - 30) * cur); };
            g.SizeChanged += delegate { layout(g.ActualWidth); };
            Action<MouseEventArgs> upd = delegate (MouseEventArgs e) { cur = Math.Max(0, Math.Min(1, (e.GetPosition(g).X - 15) / Math.Max(1, g.ActualWidth - 30))); layout(g.ActualWidth); set(cur); };
            g.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e) { g.CaptureMouse(); upd(e); };
            g.MouseMove += delegate (object s, MouseEventArgs e) { if (g.IsMouseCaptured) upd(e); };
            g.MouseLeftButtonUp += delegate { if (g.IsMouseCaptured) { g.ReleaseMouseCapture(); if (done != null) done(cur); } };
            return g;
        }
        Border Tile(string glyph, string text, Action act)
        {
            StackPanel p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, Foreground = fg });
            p.Children.Add(new TextBlock { Text = text, FontSize = 11, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Foreground = fg });
            Border b = new Border { Child = p, Height = 58, Margin = new Thickness(3), CornerRadius = new CornerRadius(12), Background = tile, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Opacity = 0.8; }; b.MouseLeave += delegate { b.Opacity = 1; };
            b.MouseLeftButtonUp += delegate { SafeClose(); Dispatcher.BeginInvoke(act); }; return b;
        }
        static void Chord(params byte[] k) { foreach (byte x in k) N.keybd_event(x, 0, 0, UIntPtr.Zero); for (int i = k.Length - 1; i >= 0; i--) N.keybd_event(k[i], 0, 2, UIntPtr.Zero); }
        public QuickPanel()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; Width = 332; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13; bool light = Sh.Light;
            fg = light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White; tile = new SolidColorBrush(light ? Color.FromArgb(0x30, 0, 0, 0) : Color.FromArgb(0x30, 255, 255, 255));
            sp = new StackPanel(); System.Windows.Controls.Primitives.UniformGrid grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            grid.Children.Add(Tile("", "Wi-Fi", delegate { Sh.Run("ms-availablenetworks:", ""); })); grid.Children.Add(Tile("", "Bluetooth", delegate { Sh.Run("ms-settings:bluetooth", ""); })); grid.Children.Add(Tile("", "Airplane", delegate { Sh.Run("ms-settings:network-airplanemode", ""); }));
            grid.Children.Add(Tile("", light ? "Light" : "Dark", delegate { Sh.ToggleTheme(); })); grid.Children.Add(Tile("", "Night Light", delegate { Sh.Run("ms-settings:nightlight", ""); })); grid.Children.Add(Tile("", "Focus", delegate { Sh.Run("ms-settings:quiethours", ""); }));
            sp.Children.Add(grid);
            sp.Children.Add(new TextBlock { Text = "Display", Foreground = fg, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 10, 0, 0) }); briIdx = sp.Children.Count; sp.Children.Add(new Border { Height = 0 });
            sp.Children.Add(new TextBlock { Text = "Sound", Foreground = fg, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 8, 0, 0) });
            sp.Children.Add(Slider("", AudioVol.Get(), delegate (double v) { AudioVol.Set(v); }, null));
            System.Windows.Controls.Primitives.UniformGrid row2 = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 0) };
            row2.Children.Add(Tile("", "Screenshot", delegate { Chord(0x5B, 0x10, 0x53); })); row2.Children.Add(Tile("", "Task Manager", delegate { Sh.Run("taskmgr.exe", ""); })); row2.Children.Add(Tile("", "Lock", delegate { Sh.Run("rundll32.exe", "user32.dll,LockWorkStation"); }));
            sp.Children.Add(row2);
            Content = new Border { Child = sp, Padding = new Thickness(10), Margin = new Thickness(14), CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(light ? Color.FromArgb(0xF0, 0xF4, 0xF4, 0xF7) : Color.FromArgb(0xF0, 0x26, 0x26, 0x2B)), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)), BorderThickness = new Thickness(1) };
            Deactivated += delegate { SafeClose(); };
        }
        public void ShowPanel()
        {
            Soft.Wrap(this);
            Left = SystemParameters.PrimaryScreenWidth - 332 + 8; Top = 24 + 2 - 14; Show(); Activate();
            Dispatcher.BeginInvoke(new Action(delegate // brightness is read after the panel shows (first WMI call is slow); hidden on PCs without an internal display
            {
                double v = Bright.Get(); if (v < 0 || closed) return;
                Grid slB = Slider("", v, delegate (double x) { if ((DateTime.Now - lastSet).TotalMilliseconds > 150) { lastSet = DateTime.Now; Bright.Set(x); } }, delegate (double x) { Bright.Set(x); }); sp.Children.RemoveAt(briIdx); sp.Children.Insert(briIdx, slB);
            }), DispatcherPriority.Background);
            MenuWin.Pop((FrameworkElement)Content, false);
        }
    }

    // ------------------------------------------------------------------ running / background apps panel
    class BgPanel : Window
    {
        public static BgPanel Cur;
        public static void Toggle() { if (Cur != null) { try { Cur.Close(); } catch { } Cur = null; return; } Cur = new BgPanel(); Cur.ShowPanel(); }
        bool closed; void SafeClose() { if (closed) return; closed = true; try { Close(); } catch { } if (Cur == this) Cur = null; Program.TrimSoon(); }
        Brush fg, dim, tile;
        class Row { public string Name; public double Mb; public bool Open; public int Count; public List<Process> Procs = new List<Process>(); }
        static List<Row> Scan()
        {
            Dictionary<string, Row> by = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase); int me = Process.GetCurrentProcess().Id, sess = Process.GetCurrentProcess().SessionId; string win = Environment.GetEnvironmentVariable("WINDIR") ?? "C:\\Windows";
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == me || p.SessionId != sess) continue; string path = p.MainModule.FileName; if (path.StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                    Row r; if (!by.TryGetValue(p.ProcessName, out r)) { r = new Row(); r.Name = p.ProcessName; by[p.ProcessName] = r; }
                    r.Mb += p.WorkingSet64 / 1048576.0; r.Count++; r.Procs.Add(p); if (p.MainWindowHandle != IntPtr.Zero) r.Open = true;
                }
                catch { }
            }
            List<Row> l = by.Values.ToList(); l.Sort(delegate (Row a, Row b) { if (a.Open != b.Open) return a.Open ? -1 : 1; return b.Mb.CompareTo(a.Mb); }); return l;
        }
        TextBlock T(string t, double size, Brush b, FontWeight w) { return new TextBlock { Text = t, FontSize = size, Foreground = b, FontWeight = w, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; }
        public BgPanel()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; Width = 360; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13; bool light = Sh.Light;
            fg = light ? new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)) : Brushes.White; dim = new SolidColorBrush(Color.FromArgb(150, 128, 128, 128)); tile = new SolidColorBrush(light ? Color.FromArgb(0x22, 0, 0, 0) : Color.FromArgb(0x26, 255, 255, 255));
            sp = new StackPanel(); sp.Children.Add(T("Loading…", 12, dim, FontWeights.SemiBold));
            ScrollViewer sv = new ScrollViewer { Content = sp, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            Content = new Border { Child = sv, Padding = new Thickness(12), Margin = new Thickness(14), CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(light ? Color.FromArgb(0xF0, 0xF4, 0xF4, 0xF7) : Color.FromArgb(0xF0, 0x26, 0x26, 0x2B)), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)), BorderThickness = new Thickness(1) };
            Deactivated += delegate { SafeClose(); };
        }
        StackPanel sp;
        void Fill()
        {
            try
            {
                sp.Children.Clear(); sp.Children.Add(T("Running", 12, dim, FontWeights.SemiBold)); List<Row> rows = Scan(); int shown = 0; bool bgHeader = false;
            foreach (Row r in rows)
            {
                if (shown >= 18) break; if (!r.Open && !bgHeader) { bgHeader = true; TextBlock h = T("In the background", 12, dim, FontWeights.SemiBold); h.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(h); }
                shown++; Row rr = r; Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock n = T(r.Name + (r.Count > 1 ? "  ×" + r.Count : ""), 13, fg, FontWeights.Normal); TextBlock mb = T(((int)r.Mb) + " MB", 12, dim, FontWeights.Normal); mb.Margin = new Thickness(8, 0, 8, 0); Grid.SetColumn(mb, 1);
                TextBlock x = T("✕", 12, dim, FontWeights.Normal); x.Padding = new Thickness(6, 2, 6, 2); x.Cursor = Cursors.Hand; Grid.SetColumn(x, 2); bool sure = false;
                x.MouseLeftButtonUp += delegate { if (!sure) { sure = true; x.Text = "Quit?"; x.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A)); return; } foreach (Process p in rr.Procs) { try { p.Kill(); } catch { } } x.Text = "done"; x.Foreground = dim; };
                g.Children.Add(n); g.Children.Add(mb); g.Children.Add(x);
                sp.Children.Add(new Border { Child = g, Padding = new Thickness(10, 5, 8, 5), Margin = new Thickness(0, 2, 0, 0), CornerRadius = new CornerRadius(8), Background = tile });
            }
            List<Entry> idle = Sh.Dock.PinnedIdle(); if (idle.Count > 0)
            {
                TextBlock h = T("Not running", 12, dim, FontWeights.SemiBold); h.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(h);
                foreach (Entry e in idle)
                {
                    Entry ee = e; TextBlock n = T(e.Name, 13, fg, FontWeights.Normal); TextBlock o = T("Open", 12, new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF)), FontWeights.Normal); Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(o, 1); g.Children.Add(n); g.Children.Add(o);
                    Border b = new Border { Child = g, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 2, 0, 0), CornerRadius = new CornerRadius(8), Background = tile, Cursor = Cursors.Hand };
                    b.MouseLeftButtonUp += delegate { SafeClose(); Sh.Activate(ee); }; sp.Children.Add(b);
                }
            }
            }
            catch (Exception ex) { Program.LogError("BgPanel " + ex); }
        }
        public void ShowPanel() { Dispatcher.BeginInvoke(new Action(Fill), DispatcherPriority.Background); Soft.Wrap(this); Left = SystemParameters.PrimaryScreenWidth - 360 - 60; Top = 24 + 2 - 14; Show(); Activate(); MenuWin.Pop((FrameworkElement)Content, false); }
    }
    // Cheap soft shadow (a few translucent rounded rects) instead of DropShadowEffect, which is re-rendered in software on every animation frame.
    static class Soft
    {
        public static void Wrap(Window w)
        {
            Border card = w.Content as Border; if (card == null) return; card.Effect = null; Thickness m = card.Margin; double r = card.CornerRadius.TopLeft; Grid g = new Grid(); w.Content = null;
            for (int i = 2; i >= 1; i--) g.Children.Add(new Border { CornerRadius = new CornerRadius(r + i * 3), Background = new SolidColorBrush(Color.FromArgb(15, 0, 0, 0)), IsHitTestVisible = false, Margin = new Thickness(Math.Max(0, m.Left - i * 5), Math.Max(0, m.Top - i * 5 + 4), Math.Max(0, m.Right - i * 5), Math.Max(0, m.Bottom - i * 5 - 4)) });
            g.Children.Add(card); w.Content = g;
        }
    }

    // ------------------------------------------------------------------ updates straight from GitHub releases
    static class Updater
    {
        public const string Ver = "0.5.2"; const string Repo = "Guii28/StruturaOS";
        public static string Latest = "", Url = "", Sha = "", Msg = ""; public static bool Available, Busy;
        static string Stamp { get { return System.IO.Path.Combine(Cfg.Dir, "update-check.txt"); } }
        public static bool DueToday() { try { return !File.Exists(Stamp) || (DateTime.Now - File.GetLastWriteTime(Stamp)).TotalHours > 24; } catch { return true; } }
        public static void Check(Action done)
        {
            if (Busy) return; Busy = true; Msg = "Checking…";
            Thread t = new Thread(delegate ()
            {
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2
                    System.Net.HttpWebRequest r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest"); r.UserAgent = "StruturaOS-updater"; r.Timeout = 10000;
                    string txt; using (System.Net.WebResponse w = r.GetResponse()) using (StreamReader sr = new StreamReader(w.GetResponseStream())) txt = sr.ReadToEnd();
                    System.Text.RegularExpressions.Match tag = System.Text.RegularExpressions.Regex.Match(txt, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
                    System.Text.RegularExpressions.Match a = System.Text.RegularExpressions.Regex.Match(txt, "\"name\"\\s*:\\s*\"StruturaOS\\.exe\".*?(?:\"digest\"\\s*:\\s*\"sha256:([0-9a-fA-F]+)\".*?)?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"", System.Text.RegularExpressions.RegexOptions.Singleline);
                    if (!tag.Success || !a.Success) throw new Exception("no release asset");
                    Latest = tag.Groups[1].Value; Sha = a.Groups[1].Value; Url = a.Groups[2].Value; Available = new Version(Latest) > new Version(Ver);
                    Msg = Available ? "Version " + Latest + " is available" : "You have the latest version"; try { File.WriteAllText(Stamp, Latest); } catch { }
                }
                catch (Exception ex) { Msg = "Could not reach GitHub"; Program.LogError("update check " + ex.Message); }
                Busy = false; if (done != null) Application.Current.Dispatcher.BeginInvoke(done);
            }); t.IsBackground = true; t.Start();
        }
        // Updates are never downloaded or run by the app itself: it only opens the release page, you download and replace the exe.
        public static void Install(Action fail)
        {
            try { if (Url.Length == 0 || !Url.StartsWith("https://github.com/" + Repo + "/", StringComparison.OrdinalIgnoreCase)) throw new Exception("unexpected url"); Process.Start(new ProcessStartInfo("https://github.com/" + Repo + "/releases/latest") { UseShellExecute = true }); Msg = "Opened the download page"; }
            catch (Exception ex) { Msg = "Could not open the download page"; Program.LogError("update " + ex.Message); }
            if (fail != null) fail();
        }
        public static void Cleanup() { }
    }

    // ------------------------------------------------------------------ the app window (own chrome, sidebar), shows up under "Apps" in Task Manager
    class AppWin : Window
    {
        public static AppWin Cur;
        public static void ShowIt() { if (Cur == null) Cur = new AppWin(); Cur.Show(); if (Cur.WindowState == WindowState.Minimized) Cur.WindowState = WindowState.Normal; Cur.Activate(); Cur.Sync(); }
        static readonly Color Orange = Color.FromRgb(0xFF, 0x8A, 0x3D);
        Brush fg, dim, panel, side, line, accent = new SolidColorBrush(Orange); TextBlock status; List<Action> syncs = new List<Action>(); ContentControl page; List<Border> nav = new List<Border>(); DateTime started = DateTime.Now; DispatcherTimer tick;
        static Brush B(byte a, byte r, byte g, byte b) { return new SolidColorBrush(Color.FromArgb(a, r, g, b)); }
        TextBlock T(string t, double size, Brush b, FontWeight w) { return new TextBlock { Text = t, FontSize = size, Foreground = b, FontWeight = w }; }
        Border Switch(Func<bool> get, Action<bool> set)
        {
            Border track = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            Border knob = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = Brushes.White, Margin = new Thickness(3) }; track.Child = knob;
            Action paint = delegate { bool on = get(); track.Background = on ? accent : B(0x40, 160, 160, 170); knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; };
            track.MouseLeftButtonUp += delegate { set(!get()); Sync(); }; syncs.Add(paint); paint(); return track;
        }
        Border Row(string title, string sub, UIElement right, bool last)
        {
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(T(title, 13.5, fg, FontWeights.Normal));
            if (sub.Length > 0) { TextBlock s = T(sub, 11.5, dim, FontWeights.Normal); s.Margin = new Thickness(0, 2, 12, 0); s.TextWrapping = TextWrapping.Wrap; t.Children.Add(s); }
            Grid.SetColumn(right, 1); g.Children.Add(t); g.Children.Add(right);
            return new Border { Child = g, Padding = new Thickness(16, 11, 16, 11), BorderBrush = line, BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1) };
        }
        Border Group(params Border[] rows) { StackPanel sp = new StackPanel(); foreach (Border r in rows) sp.Children.Add(r); return new Border { Child = sp, Background = panel, CornerRadius = new CornerRadius(12), BorderBrush = line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 14) }; }
        Border Chip(string t, Action a, bool hot) { Border b = new Border { Child = T(t, 12.5, hot ? Brushes.White : fg, FontWeights.SemiBold), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0), CornerRadius = new CornerRadius(8), Background = hot ? B(0xFF, 0xE0, 0x5A, 0x2B) : panel, BorderBrush = line, BorderThickness = new Thickness(1), Cursor = Cursors.Hand }; b.MouseLeftButtonUp += delegate { a(); }; return b; }
        Border Tile(string label, Func<string> val) { TextBlock v = T("", 22, fg, FontWeights.SemiBold); syncs.Add(delegate { v.Text = val(); }); StackPanel sp = new StackPanel(); sp.Children.Add(T(label.ToUpper(), 10, dim, FontWeights.SemiBold)); v.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(v); return new Border { Child = sp, Background = panel, CornerRadius = new CornerRadius(12), BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 10, 0), Width = 132 }; }
        UIElement Heading(string t, string sub) { StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 16) }; sp.Children.Add(T(t, 22, fg, FontWeights.SemiBold)); if (sub.Length > 0) { TextBlock s = T(sub, 12.5, dim, FontWeights.Normal); s.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(s); } return sp; }
        UIElement Overview()
        {
            StackPanel sp = new StackPanel(); sp.Children.Add(Heading("Overview", "A calmer desktop for Windows."));
            sp.Children.Add(Group(Row("StruturaOS", "Top bar and Dock replace the Windows taskbar", Switch(delegate { return !Sh.Disabled; }, delegate (bool v) { Sh.SetEnabled(v); }), true)));
            StackPanel tiles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            tiles.Children.Add(Tile("Memory", delegate { return (int)(Process.GetCurrentProcess().WorkingSet64 / 1048576) + " MB"; })); tiles.Children.Add(Tile("Running for", delegate { TimeSpan d = DateTime.Now - started; return d.TotalHours >= 1 ? (int)d.TotalHours + "h " + d.Minutes + "m" : d.Minutes + "m " + d.Seconds + "s"; })); tiles.Children.Add(Tile("State", delegate { return Sh.Disabled ? "Paused" : "Active"; }));
            sp.Children.Add(tiles);
            Border ub = Chip("Check for updates", delegate { }, false); TextBlock ut = (TextBlock)ub.Child;
            ub.MouseLeftButtonUp += delegate { if (Updater.Busy) return; if (Updater.Available) { ut.Text = "Opening\u2026"; Updater.Install(delegate { Go(0); }); } else Updater.Check(delegate { Go(0); }); };
            syncs.Add(delegate { ut.Text = Updater.Available ? "Download v" + Updater.Latest : "Check for updates"; });
            sp.Children.Add(Group(Row("Version " + Updater.Ver, Updater.Msg.Length > 0 ? Updater.Msg : "Updates come from GitHub releases", ub, true)));
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal }; btns.Children.Add(Chip("Spotlight  Alt+Space", delegate { Sh.Spot.Toggle(); }, false)); btns.Children.Add(Chip("Running apps", delegate { BgPanel.Toggle(); }, false)); sp.Children.Add(btns);
            return sp;
        }
        UIElement DockPage()
        {
            StackPanel sp = new StackPanel(); sp.Children.Add(Heading("Dock", "Size, behaviour and glass."));
            StackPanel sizes = new StackPanel { Orientation = Orientation.Horizontal }; int[] sz = { 32, 38, 44, 52, 60 }; string[] nm = { "XS", "S", "M", "L", "XL" };
            for (int i = 0; i < sz.Length; i++) { int v = sz[i]; Border b = new Border { Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Child = new TextBlock { Text = nm[i], FontSize = 12, FontWeight = FontWeights.SemiBold } }; b.MouseLeftButtonUp += delegate { Sh.Dock.SetSize(v); Sync(); };
                syncs.Add(delegate { bool on = Cfg.Size == v; b.Background = on ? accent : Brushes.Transparent; ((TextBlock)b.Child).Foreground = on ? Brushes.White : fg; }); sizes.Children.Add(b); }
            StackPanel anim = new StackPanel { Orientation = Orientation.Horizontal }; string[] av = { "off", "fast", "normal", "slow" }; string[] an = { "Off", "Fast", "Normal", "Slow" };
            for (int i = 0; i < av.Length; i++) { string v = av[i]; Border b = new Border { Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Child = new TextBlock { Text = an[i], FontSize = 12, FontWeight = FontWeights.SemiBold } }; b.MouseLeftButtonUp += delegate { Cfg.Anim = v; Cfg.SaveConfig(); Cfg.ApplyAnim(); Sh.Dock.Refresh(false); Sync(); };
                syncs.Add(delegate { bool on = Cfg.Anim == v; b.Background = on ? accent : Brushes.Transparent; ((TextBlock)b.Child).Foreground = on ? Brushes.White : fg; }); anim.Children.Add(b); }
            sp.Children.Add(Group(Row("Icon size", "", sizes, false), Row("Minimize animation", "Genie into the Dock, also from the window's own button", anim, false), Row("Hide automatically", "Slides away when you are not using it  (Win+Alt+D)", Switch(delegate { return Cfg.AutoHide; }, delegate (bool v) { if (v != Cfg.AutoHide) Sh.Dock.ToggleAutoHide(); }), true)));
            sp.Children.Add(T("Tip: drag any file, folder, shortcut or link onto the Dock to pin it. Drag an icon out to remove it.", 12, dim, FontWeights.Normal)); ((TextBlock)sp.Children[sp.Children.Count - 1]).TextWrapping = TextWrapping.Wrap;
            return sp;
        }
        UIElement SystemPage()
        {
            StackPanel sp = new StackPanel(); sp.Children.Add(Heading("System", "How StruturaOS lives inside Windows."));
            sp.Children.Add(Group(
                Row("Open at Windows startup", "Starts quietly in the background", Switch(delegate { return Sh.AutoStart; }, delegate (bool v) { Sh.SetAutoStart(v); }), false),
                Row("Hide the Windows taskbar", "Turn off to keep both bars (Win+Alt+T)", Switch(delegate { return Cfg.HideTaskbar; }, delegate (bool v) { Cfg.HideTaskbar = v; Cfg.SaveConfig(); if (!Sh.Disabled) { if (v) Taskbar.Hide(); else Taskbar.Restore(); } }), false),
                Row("Notch in the top bar", "Applies after restarting StruturaOS", Switch(delegate { return Cfg.Notch; }, delegate (bool v) { Cfg.Notch = v; Cfg.SaveConfig(); }), true)));
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal }; btns.Children.Add(Chip("Open settings folder", delegate { Sh.Run("explorer.exe", "\"" + Cfg.Dir + "\""); }, false)); btns.Children.Add(Chip("Quit StruturaOS", delegate { Sh.Exit(); }, true)); sp.Children.Add(btns);
            return sp;
        }
        UIElement About()
        {
            StackPanel sp = new StackPanel(); sp.Children.Add(Heading("About", "StruturaOS · open source (MIT)"));
            StackPanel cr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) }; cr.Children.Add(new Image { Source = Logo.Render(96), Width = 46, Height = 46 });
            StackPanel crt = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; crt.Children.Add(T("by Guilherme José Taborda", 15, fg, FontWeights.SemiBold)); TextBlock ig = T("@guijtaborda on Instagram", 11, accent, FontWeights.Normal); ig.Cursor = Cursors.Hand; ig.MouseLeftButtonUp += delegate { try { Process.Start(new ProcessStartInfo("https://instagram.com/guijtaborda") { UseShellExecute = true }); } catch { } }; crt.Children.Add(ig); cr.Children.Add(crt); sp.Children.Add(cr);
            sp.Children.Add(Group(Row("Spotlight", "Search apps, files and do quick math", T("Alt + Space", 12.5, dim, FontWeights.SemiBold), false), Row("Auto-hide the Dock", "", T("Win + Alt + D", 12.5, dim, FontWeights.SemiBold), false), Row("Toggle Windows taskbar", "", T("Win + Alt + T", 12.5, dim, FontWeights.SemiBold), false), Row("Emergency quit", "Restores the Windows taskbar", T("Ctrl + Alt + Shift + Q", 12.5, dim, FontWeights.SemiBold), true)));
            TextBlock n = T("If something ever goes wrong, run  StruturaOS.exe --restore  to bring the Windows taskbar back.", 12, dim, FontWeights.Normal); n.TextWrapping = TextWrapping.Wrap; sp.Children.Add(n); return sp;
        }
        void Go(int i) { Func<UIElement>[] pages = { Overview, DockPage, SystemPage, About }; syncs.Clear(); page.Content = new ScrollViewer { Content = pages[i](), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new Thickness(0, 0, 4, 0) }; for (int k = 0; k < nav.Count; k++) { bool on = k == i; nav[k].Background = on ? B(0x2E, 0xFF, 0x8A, 0x3D) : Brushes.Transparent; ((TextBlock)nav[k].Child).Foreground = on ? accent : fg; } Sync(); }
        Border Dot(byte r, byte g, byte b, Action a) { Border d = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = B(0xFF, r, g, b), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand }; d.MouseLeftButtonUp += delegate { a(); }; return d; }
        public AppWin()
        {
            bool light = Sh.Light; Title = "StruturaOS"; Width = 660; Height = 440; ResizeMode = ResizeMode.NoResize; WindowStyle = WindowStyle.None; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); Icon = Logo.Render(64);
            fg = light ? B(0xFF, 0x1D, 0x1D, 0x1F) : B(0xFF, 0xF2, 0xF2, 0xF5); dim = B(0xA0, 140, 140, 150); line = light ? B(0x22, 0, 0, 0) : B(0x1E, 255, 255, 255);
            panel = light ? B(0xFF, 0xFF, 0xFF, 0xFF) : B(0xFF, 0x26, 0x26, 0x2C); side = light ? B(0xFF, 0xE9, 0xE9, 0xEE) : B(0xFF, 0x14, 0x14, 0x18); Background = light ? B(0xFF, 0xF4, 0xF4, 0xF7) : B(0xFF, 0x1B, 0x1B, 0x20);
            BorderBrush = line; BorderThickness = new Thickness(1);
            Grid root = new Grid(); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) }); root.ColumnDefinitions.Add(new ColumnDefinition());
            Border sb = new Border { Background = side, BorderBrush = line, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(12, 14, 12, 12) }; StackPanel ss = new StackPanel();
            StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 18) }; dots.Children.Add(Dot(0xFF, 0x5F, 0x57, delegate { Hide(); Program.TrimSoon(); })); dots.Children.Add(Dot(0xFE, 0xBC, 0x2E, delegate { WindowState = WindowState.Minimized; })); dots.Children.Add(Dot(0x70, 0x70, 0x78, delegate { })); ss.Children.Add(dots);
            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 18) }; brand.Children.Add(new Image { Source = Logo.Render(64), Width = 26, Height = 26 }); TextBlock bn = T("StruturaOS", 15, fg, FontWeights.SemiBold); bn.Margin = new Thickness(9, 0, 0, 0); bn.VerticalAlignment = VerticalAlignment.Center; brand.Children.Add(bn); ss.Children.Add(brand);
            string[] names = { "Overview", "Dock", "System", "About" };
            for (int i = 0; i < names.Length; i++) { int k = i; Border n = new Border { Child = T(names[i], 13.5, fg, FontWeights.Medium), Padding = new Thickness(10, 7, 10, 7), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand }; n.MouseLeftButtonUp += delegate { Go(k); }; nav.Add(n); ss.Children.Add(n); }
            sb.Child = ss; Grid.SetColumn(sb, 0); root.Children.Add(sb);
            page = new ContentControl { Margin = new Thickness(26, 24, 22, 18) }; Grid.SetColumn(page, 1); root.Children.Add(page);
            Content = root; MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e) { DependencyObject d = e.OriginalSource as DependencyObject; while (d != null) { FrameworkElement fe = d as FrameworkElement; if (fe != null && fe.Cursor == Cursors.Hand) return; d = (d is Visual) ? VisualTreeHelper.GetParent(d) : null; } if (e.GetPosition(this).Y < 44 || e.GetPosition(this).X < 176) { try { DragMove(); } catch { } } };
            Closing += delegate (object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Hide(); Program.TrimSoon(); };
            tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; tick.Tick += delegate { Sync(); }; IsVisibleChanged += delegate { if (IsVisible) tick.Start(); else tick.Stop(); };
            Go(0);
        }
        public void Sync() { foreach (Action a in syncs) a(); }
    }

    // ------------------------------------------------------------------ logo + tray icon
    static class Logo
    {
        public static BitmapSource Render(int px)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(px / 64.0, px / 64.0));
                // a graphite tile with a block "S" built from stacked bars (a structure), in an ember-to-magenta gradient
                LinearGradientBrush body = new LinearGradientBrush(Color.FromRgb(0x32, 0x36, 0x4A), Color.FromRgb(0x0B, 0x0D, 0x15), 90);
                dc.DrawRoundedRectangle(body, new Pen(new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90), 1.0), new Rect(2, 2, 60, 60), 15, 15);
                Geometry sg = new RectangleGeometry(new Rect(19, 14, 27, 9), 4.5, 4.5);
                Rect[] parts = { new Rect(19, 14, 9, 22), new Rect(19, 27, 27, 9), new Rect(37, 27, 9, 23), new Rect(19, 41, 27, 9) };
                foreach (Rect r in parts) sg = new CombinedGeometry(GeometryCombineMode.Union, sg, new RectangleGeometry(r, 4.5, 4.5));
                dc.PushTransform(new TranslateTransform(0.8, 2.2)); dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), null, sg); dc.Pop();
                LinearGradientBrush ember = new LinearGradientBrush(); ember.StartPoint = new Point(0, 0); ember.EndPoint = new Point(1, 1);
                ember.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0xC0, 0x4D), 0)); ember.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x5A, 0x2E), 0.55)); ember.GradientStops.Add(new GradientStop(Color.FromRgb(0xD6, 0x2E, 0x8C), 1));
                dc.DrawGeometry(ember, null, sg);
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 0.8), new Point(23, 15), new Point(42, 15)); // top highlight
                dc.Pop();
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        public static void WriteIco(string file)
        {
            BitmapSource b = Render(256); PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); byte[] png; using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); png = ms.ToArray(); }
            using (BinaryWriter w = new BinaryWriter(File.Create(file)))
            { w.Write((short)0); w.Write((short)1); w.Write((short)1); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32); w.Write(png.Length); w.Write(22); w.Write(png); }
        }
    }
    static class Wall
    {
        static Brush Gr(string a, string b) { LinearGradientBrush g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), new Point(0, 0), new Point(1, 1)); g.Freeze(); return g; }
        static Shapes.Path P(string d, Brush fill, Brush stroke, double sw, double blur, double op)
        {
            Shapes.Path p = new Shapes.Path { Data = Geometry.Parse(d), Fill = fill, Stroke = stroke, StrokeThickness = sw, Opacity = op, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            if (blur > 0) p.Effect = new BlurEffect { Radius = blur * 2, KernelType = KernelType.Gaussian }; return p;
        }
        // graphite + indigo waves with one ember-orange ribbon, matching a black laptop with orange backlight
        public static void Make(string file, int w, int h)
        {
            Canvas c = new Canvas { Width = 1600, Height = 900, ClipToBounds = true };
            c.Children.Add(new Shapes.Rectangle { Width = 1600, Height = 900, Fill = Gr("#0a0d18", "#161d3a") });
            string rib = "M-60 520 C240 330 600 790 960 600 C1270 440 1440 540 1700 410";
            LinearGradientBrush rb = new LinearGradientBrush(); rb.StartPoint = new Point(0, 0); rb.EndPoint = new Point(1, 0);
            rb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0xD9, 0x3A, 0x0F), 0)); rb.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x9A, 0x3A), 0.35)); rb.GradientStops.Add(new GradientStop(Color.FromRgb(0xD9, 0x3A, 0x0F), 0.7)); rb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0xFF, 0x9A, 0x3A), 1)); rb.Freeze();
            c.Children.Add(P("M-60 300 C240 40 470 540 830 470 C1190 400 1290 90 1700 300 L1700 1000 L-60 1000Z", Gr("#222f5c", "#101734"), null, 0, 5, 1));
            c.Children.Add(P(rib, null, rb, 46, 22, 0.55)); c.Children.Add(P(rib, null, rb, 7, 5, 1));
            c.Children.Add(P("M-60 600 C220 430 560 850 940 670 C1260 520 1440 590 1700 480 L1700 1000 L-60 1000Z", Gr("#18204a", "#0a0e24"), null, 0, 5, 1));
            c.Children.Add(P("M-60 800 C300 680 680 950 1080 800 C1340 700 1500 770 1700 700 L1700 1000 L-60 1000Z", Gr("#0e1224", "#05060d"), null, 0, 5, 1));
            Viewbox vb = new Viewbox { Child = c, Stretch = Stretch.UniformToFill, Width = w, Height = h };
            vb.Measure(new Size(w, h)); vb.Arrange(new Rect(0, 0, w, h)); vb.UpdateLayout();
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(vb);
            PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); using (FileStream fs = File.Create(file)) enc.Save(fs);
        }
    }
    static class Tray
    {
        public const int Msg = 0x8001; static IntPtr icon;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct NID { public int cb; public IntPtr hWnd; public int id, flags, cbMsg; public IntPtr hIcon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string tip; }
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool fIcon; public int xH, yH; public IntPtr mask, color; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NID d);
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, int planes, int bpp, byte[] bits);
        static NID Data(IntPtr hwnd) { NID d = new NID(); d.cb = Marshal.SizeOf(typeof(NID)); d.hWnd = hwnd; d.id = 1; d.flags = 1 | 2 | 4; d.cbMsg = Msg; d.hIcon = icon; d.tip = "StruturaOS"; return d; }
        public static void Add(IntPtr hwnd)
        {
            try
            {
                BitmapSource b = Logo.Render(32); byte[] px = new byte[32 * 32 * 4]; b.CopyPixels(px, 128, 0);
                ICONINFO ii = new ICONINFO(); ii.fIcon = true; ii.color = CreateBitmap(32, 32, 1, 32, px); ii.mask = CreateBitmap(32, 32, 1, 1, new byte[32 * 4]); icon = CreateIconIndirect(ref ii);
                NID d = Data(hwnd); Shell_NotifyIcon(0, ref d);
            }
            catch { }
        }
        public static void Remove(IntPtr hwnd) { try { NID d = Data(hwnd); Shell_NotifyIcon(2, ref d); } catch { } }
    }

    // ------------------------------------------------------------------ app

    // ------------------------------------------------------------------ buddy: the face in the top bar that reacts to approvals and notifications
    // Any program (Claude Code hooks, StruturaNotes, StruturaAI...) can drop a small text file "state|message|source" into %APPDATA%\Strutura\bus
    // or run:  StruturaOS.exe --signal ask|ok|error|denied|clear "message"
    static class Buddy
    {
        public static readonly string BusDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Strutura", "bus");
        static FileSystemWatcher fsw; static Dispatcher ui; public static List<string> History = new List<string>();

        public static void Start()
        {
            try
            {
                ui = Dispatcher.CurrentDispatcher; Directory.CreateDirectory(BusDir);
                foreach (string f in Directory.GetFiles(BusDir, "*.sig")) { try { File.Delete(f); } catch { } } // old signals are stale
                fsw = new FileSystemWatcher(BusDir, "*.sig"); fsw.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
                fsw.Created += Got; fsw.Renamed += Got; fsw.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Program.LogError("buddy start " + ex.Message); }
        }
        static void Got(object o, FileSystemEventArgs e)
        {
            string text = null;
            for (int i = 0; i < 6 && text == null; i++) { try { text = File.ReadAllText(e.FullPath, Encoding.UTF8); File.Delete(e.FullPath); } catch { Thread.Sleep(40); } }
            if (text == null) return; string[] p = text.Trim().Split(new char[] { '|' }, 3);
            string st = p[0].Trim().ToLowerInvariant(), m = p.Length > 1 ? p[1].Trim() : "", src = p.Length > 2 ? p[2].Trim() : "";
            ui.BeginInvoke(new Action(delegate { Signal(st, m, src); }));
        }
        public static string DefaultText(string st) { return st == "work" ? "Working…" : st == "ask" ? "Waiting for your approval" : st == "ok" ? "Done" : st == "error" ? "Something went wrong" : st == "denied" ? "Denied" : ""; }
        public static void Signal(string st, string m, string src)
        {
            try
            {
                if (Sh.Disabled || Sh.Snapshot || Sh.Bar == null) return;
                if (st == "clear" || st == "idle") { Sh.Bar.SetBuddy("idle", ""); return; }
                if (st != "ask" && st != "ok" && st != "error" && st != "denied" && st != "work") return;
                if (m.Length == 0) m = DefaultText(st); if (m.Length > 160) m = m.Substring(0, 160);
                string mark = st == "ask" ? "?" : st == "ok" ? "✓" : "✕";
                if (st != "work") History.Insert(0, mark + "  " + DateTime.Now.ToString("HH:mm") + "  " + (src.Length > 0 && src != "cli" ? src + ": " : "") + m); if (History.Count > 12) History.RemoveAt(12);
                Sh.Bar.SetBuddy(st, m);
            }
            catch (Exception ex) { Program.LogError("buddy " + ex.Message); }
        }
        static Shapes.Path P(string d, Brush stroke, double w) { return new Shapes.Path { Data = Geometry.Parse(d), Stroke = stroke, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; }
        static Shapes.Ellipse E(double x, double y, double w, double h, Brush f) { Shapes.Ellipse e = new Shapes.Ellipse { Width = w, Height = h, Fill = f }; Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }
        // draws the note-page mascot on a 32x32 canvas
        public static void Draw(Canvas c, string st)
        {
            c.Children.Clear();
            Color acc = st == "ask" ? Color.FromRgb(0xFF, 0x9F, 0x0A) : st == "ok" ? Color.FromRgb(0x30, 0xD1, 0x58) : st == "work" ? Color.FromRgb(0x0A, 0x84, 0xFF) : Color.FromRgb(0xFF, 0x45, 0x3A);
            Brush ink = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2E)), white = Brushes.White;
            LinearGradientBrush paper = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xD9, 0xD9, 0xE1), 90);
            c.Children.Add(new Shapes.Path { Data = Geometry.Parse("M9,3 L21,3 Q26,3 26,8 L26,22 L20,29 L9,29 Q4,29 4,24 L4,8 Q4,3 9,3 Z"), Fill = paper, Stroke = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), StrokeThickness = 0.8 });
            c.Children.Add(new Shapes.Path { Data = Geometry.Parse("M20,29 L26,22 L20,22 Z"), Fill = new SolidColorBrush(Color.FromRgb(0xB9, 0xB9, 0xC4)) });
            if (st == "idle") { c.Children.Add(E(9.4, 11.4, 3.2, 3.8, ink)); c.Children.Add(E(17.4, 11.4, 3.2, 3.8, ink)); c.Children.Add(P("M11.5,18.5 Q15,22 18.5,18.5", ink, 1.6)); }
            else if (st == "work") { c.Children.Add(P("M9.5,13 L12.5,13", ink, 1.8)); c.Children.Add(P("M17.5,13 L20.5,13", ink, 1.8)); c.Children.Add(P("M12.5,19.5 L17.5,19.5", ink, 1.6)); }
            else if (st == "ask") { c.Children.Add(E(8.8, 10, 4, 5.2, ink)); c.Children.Add(E(17.2, 10, 4, 5.2, ink)); c.Children.Add(E(13.4, 18.2, 3.2, 3.8, ink)); }
            else if (st == "ok") { c.Children.Add(P("M9.3,14 Q11,10.8 12.7,14", ink, 1.7)); c.Children.Add(P("M17.3,14 Q19,10.8 20.7,14", ink, 1.7)); c.Children.Add(P("M11,18 Q15,23.5 19,18", ink, 1.7)); }
            else { c.Children.Add(P("M8.6,9.4 L13,11.6", ink, 1.6)); c.Children.Add(P("M21.4,9.4 L17,11.6", ink, 1.6)); c.Children.Add(E(9.6, 12.6, 3.2, 3.4, ink)); c.Children.Add(E(17.2, 12.6, 3.2, 3.4, ink)); c.Children.Add(P("M11.5,21.2 Q15,17.6 18.5,21.2", ink, 1.6)); }
            if (st == "idle") return;
            c.Children.Add(new Shapes.Ellipse { Width = 11, Height = 11, Fill = new SolidColorBrush(acc), Stroke = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x22)), StrokeThickness = 1.2, Margin = new Thickness(0) });
            Shapes.Ellipse badge = (Shapes.Ellipse)c.Children[c.Children.Count - 1]; Canvas.SetLeft(badge, 20); Canvas.SetTop(badge, 1);
            if (st == "ask") c.Children.Add(P("M25.5,3.6 L25.5,6.5 L27.6,7.7", white, 1.3));
            else if (st == "ok") c.Children.Add(P("M23,6.7 L24.9,8.6 L28.2,4.8", white, 1.5));
            else if (st == "work") { c.Children.Add(E(22.2, 5.6, 1.7, 1.7, white)); c.Children.Add(E(24.7, 5.6, 1.7, 1.7, white)); c.Children.Add(E(27.2, 5.6, 1.7, 1.7, white)); }
            else { c.Children.Add(P("M25.5,3.6 L25.5,7", white, 1.5)); c.Children.Add(E(24.8, 8.2, 1.5, 1.5, white)); }
        }
    }

    static class Program
    {
        static DispatcherTimer debounce, trim; static N.WinEventProc keep, minStart;
        public static void LogError(string m) { try { string f = System.IO.Path.Combine(Cfg.Dir, "error.log"); if (File.Exists(f) && new FileInfo(f).Length > 100000) File.Delete(f); File.AppendAllText(f, DateTime.Now + " " + m + "\r\n"); } catch { } }
        public static void TrimSoon() { if (trim != null && !trim.IsEnabled) trim.Start(); }
        static void Trim()
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            N.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
        }
        internal static void Poke() { if (debounce != null && !debounce.IsEnabled) debounce.Start(); } // throttle: a burst of window events costs one refresh

        public static void UpdateFront()
        {
            IntPtr fg = N.GetForegroundWindow(); uint pid = 0; if (fg != IntPtr.Zero) N.GetWindowThreadProcessId(fg, out pid);
            if (fg == IntPtr.Zero || pid == (uint)Process.GetCurrentProcess().Id) return;
            StringBuilder c = new StringBuilder(256); N.GetClassName(fg, c, 256); string cls = c.ToString(); bool desk = cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd";
            if (desk) { Sh.Front = "Desktop"; Sh.FrontWin = IntPtr.Zero; }
            else
            {
                string exe = Sh.ExeCached(pid), proc = System.IO.Path.GetFileNameWithoutExtension(exe); StringBuilder tt = new StringBuilder(256); N.GetWindowText(fg, tt, 256);
                Sh.Front = proc.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) ? tt.ToString() : Sh.Friendly(exe, proc); Sh.FrontWin = fg;
            }
            Sh.Bar.SetFront(Sh.Front);
            N.RECT r; N.GetWindowRect(fg, out r); bool full = !desk && cls != "Windows.UI.Core.CoreWindow" && cls != "CEF-OSC-WIDGET" && cls != "XamlExplorerHostIslandWindow" && cls != "ApplicationManager_DesktopShellWindow" && N.IsWindowVisible(fg) && !N.IsIconic(fg) && r.L <= 0 && r.T <= 0 && r.R >= N.GetSystemMetrics(0) && r.B >= N.GetSystemMetrics(1);
            if (full != Sh.Hidden && !Sh.Snapshot) { Sh.Hidden = full; if (!Sh.Disabled) Sh.Bar.Visibility = full ? Visibility.Hidden : Visibility.Visible; Sh.Dock.SetVisible(!full); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            Cfg.Load();
            if (args.Contains("--restore")) { Taskbar.Restore(); return 0; }
            if (args.Length >= 2 && args[0] == "--signal") { try { Directory.CreateDirectory(Buddy.BusDir); string tmp = System.IO.Path.Combine(Buddy.BusDir, Guid.NewGuid().ToString("N") + ".tmp"); File.WriteAllText(tmp, args[1] + "|" + (args.Length > 2 ? args[2].Replace("|", "/") : "") + "|" + (args.Length > 3 ? args[3] : "cli"), new UTF8Encoding(false)); File.Move(tmp, System.IO.Path.ChangeExtension(tmp, ".sig")); } catch { } return 0; }
            for (int q = 0; q < args.Length - 1; q++) if (args[q] == "--make-wallpaper") { new Application(); Wall.Make(args[q + 1], 1920, 1080); return 0; }
            for (int q = 0; q < args.Length - 1; q++) if (args[q] == "--make-icon") { new Application(); Logo.WriteIco(args[q + 1]); return 0; }
            string snap = null; for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--snapshot") snap = args[i + 1];
            Sh.Snapshot = snap != null;
            bool created; Mutex mx = new Mutex(true, "StruturaOS.Single", out created);
            if (!created && !Sh.Snapshot) { try { EventWaitHandle.OpenExisting("StruturaOS.TurnOn").Set(); } catch { } return 1; } // opening the app again turns a paused StruturaOS back on
            EventWaitHandle turnOn = new EventWaitHandle(false, EventResetMode.AutoReset, "StruturaOS.TurnOn");
            try { System.Runtime.ProfileOptimization.SetProfileRoot(Cfg.Dir); System.Runtime.ProfileOptimization.StartProfile("startup.prof"); } catch { }
            Application app = new Application(); app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!Sh.Snapshot) Sh.MigratePins();
            if (!Sh.Snapshot) { Badges.Changed += delegate { try { app.Dispatcher.BeginInvoke(new Action(delegate { if (Sh.Dock != null) Sh.Dock.UpdateBadges(); })); } catch { } }; Badges.Start(); }
            Updater.Cleanup();
            DispatcherTimer upT = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) }; upT.Tick += delegate { upT.Stop(); if (Updater.DueToday()) Updater.Check(delegate { if (Updater.Available && AppWin.Cur != null) AppWin.Cur.Sync(); }); }; upT.Start();
            if (!args.Contains("--autostart") && !Sh.Snapshot) app.Dispatcher.BeginInvoke(new Action(delegate { AppWin.ShowIt(); }), DispatcherPriority.ApplicationIdle);
            app.DispatcherUnhandledException += delegate (object s, DispatcherUnhandledExceptionEventArgs e) { LogError(e.Exception.ToString()); e.Handled = true; };
            AppDomain.CurrentDomain.ProcessExit += delegate { if (!Sh.Snapshot) { Sh.UncalmAll(); Taskbar.Restore(); } };

            Sh.Bar = new Bar(); Sh.Dock = new Dock();
            Thread tw = new Thread(delegate () { while (turnOn.WaitOne()) app.Dispatcher.BeginInvoke(new Action(delegate { if (Sh.Disabled) Sh.SetEnabled(true); AppWin.ShowIt(); })); }); tw.IsBackground = true; tw.Start();
            Sh.Bar.Show(); Sh.Dock.Start(); if (!Sh.Snapshot) Buddy.Start();
            if (Cfg.HideTaskbar && !Sh.Snapshot) Taskbar.Hide();
            if (!Sh.Snapshot) Tray.Add(Sh.Bar.Handle);

            debounce = new DispatcherTimer(); debounce.Interval = TimeSpan.FromMilliseconds(70);
            debounce.Tick += delegate { debounce.Stop(); Sh.Dock.Refresh(false); UpdateFront(); };
            trim = new DispatcherTimer(); trim.Interval = TimeSpan.FromSeconds(5); trim.Tick += delegate { trim.Stop(); Trim(); };
            if (!Sh.Snapshot)
            {
                keep = delegate (IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm) { if (hwnd != IntPtr.Zero && obj == 0 && child == 0) Poke(); };
                N.SetWinEventHook(0x3, 0x3, IntPtr.Zero, keep, 0, 0, 2);       // foreground changed
                N.SetWinEventHook(0x16, 0x17, IntPtr.Zero, keep, 0, 0, 2);     // minimize start/end
                N.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, keep, 0, 0, 2); // destroy / show / hide
                N.SetWinEventHook(0x800C, 0x800C, IntPtr.Zero, keep, 0, 0, 2); // name change
                N.SetWinEventHook(0xB, 0xB, IntPtr.Zero, keep, 0, 0, 2);       // move/resize end: the genie needs where windows are
                minStart = delegate (IntPtr hk, uint ev, IntPtr hwnd, int obj, int child, uint th, uint tm) { if (hwnd != IntPtr.Zero && obj == 0 && child == 0) Sh.OnMinimizeStart(hwnd); };
                N.SetWinEventHook(0x16, 0x16, IntPtr.Zero, minStart, 0, 0, 2); // minimize start: genie from the window's own button
            }
            DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(1500);
            t.Tick += delegate
            {
                if (Cfg.HideTaskbar && !Sh.Snapshot && !Sh.Disabled && !Sh.TaskbarOn) Taskbar.Keep();
                bool l = Sh.ReadLight(); if (l != Sh.Light) { Sh.Light = l; Sh.Bar.ApplyTheme(); Sh.Dock.ApplyTheme(); }
                if (!Sh.Hidden && !Sh.Disabled && !Sh.Snapshot) { if (Sh.Bar.Visibility != Visibility.Visible) Sh.Bar.Visibility = Visibility.Visible; if (Sh.Dock.Visibility != Visibility.Visible) Sh.Dock.SetVisible(true); }
                UpdateFront(); Sh.Bar.Reassert();
            };
            t.Start(); trim.Start();

            if (snap != null)
            {
                DispatcherTimer st = new DispatcherTimer(); st.Interval = TimeSpan.FromSeconds(2);
                st.Tick += delegate { st.Stop(); Snapshot(snap); Sh.Exit(); }; st.Start();
            }
            app.Run(); GC.KeepAlive(mx); return 0;
        }

        static void Snapshot(string file)
        {
            try
            {
                Size ds = Sh.Dock.Dip; double w = ds.Width, h = 300; Grid g = (Grid)Sh.Bar.Content;
                RenderTargetBitmap bb = new RenderTargetBitmap((int)(w * 2), 48, 192, 192, PixelFormats.Pbgra32); g.Measure(new Size(w, 24)); g.Arrange(new Rect(0, 0, w, 24)); bb.Render(g);
                RenderTargetBitmap db = new RenderTargetBitmap((int)(ds.Width * 2), (int)(ds.Height * 2), 192, 192, PixelFormats.Pbgra32); db.Render(Sh.Dock.Canvas_);
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    LinearGradientBrush bg = new LinearGradientBrush(); bg.StartPoint = new Point(0, 0); bg.EndPoint = new Point(1, 1);
                    bg.GradientStops.Add(new GradientStop(Color.FromRgb(20, 26, 52), 0)); bg.GradientStops.Add(new GradientStop(Color.FromRgb(120, 60, 30), 0.6)); bg.GradientStops.Add(new GradientStop(Color.FromRgb(15, 20, 40), 1));
                    dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 24, 24, 28)), null, new Rect(0, 0, w, 24));
                    dc.DrawImage(bb, new Rect(0, 0, w, 24)); dc.DrawImage(db, new Rect(0, h - ds.Height - 6, ds.Width, ds.Height));
                }
                RenderTargetBitmap o = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); o.Render(dv);
                PngBitmapEncoder enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(o)); using (FileStream fs = File.Create(file)) enc.Save(fs);
            }
            catch (Exception ex) { File.WriteAllText(file + ".err.txt", ex.ToString()); }
        }
    }

    // ---- notification badges Windows keeps for taskbar buttons (read-only), shown on Dock icons
    // Reads taskbar app badges (unread counts) from the Windows notification database,
    // read-only, via the SQLite that ships with Windows (winsqlite3.dll). Badge rows only.
    static class Badges
    {
        const string Lib = "winsqlite3.dll";
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int nByte, out IntPtr stmt, IntPtr tail);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern long sqlite3_column_int64(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_column_bytes(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_finalize(IntPtr stmt);
    
        const int SQLITE_ROW = 100;
        const int OPEN_FLAGS = 1 | 0x40 | 0x8000; // READONLY | URI | NOMUTEX
    
        public static event Action Changed;
    
        static readonly object sync = new object();
        static Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static Thread thread;
        static volatile bool stop;
    
        public static void Start()
        {
            lock (sync)
            {
                if (thread != null) return;
                stop = false;
                thread = new Thread(Loop);
                thread.IsBackground = true;
                thread.Priority = ThreadPriority.BelowNormal;
                thread.Name = "BadgesWatcher";
                thread.Start();
            }
        }
    
        public static void Stop()
        {
            lock (sync) { stop = true; thread = null; }
        }
    
        // "7", "\u2022" (dot) or null
        public static string Get(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return null;
            lock (sync)
            {
                string v;
                return map.TryGetValue(aumid, out v) ? v : null;
            }
        }
    
        public static Dictionary<string, string> Snapshot()
        {
            lock (sync) { return new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase); }
        }
    
        static void Loop()
        {
            IntPtr db = IntPtr.Zero;
            long lastVersion = -1;
            bool first = true;
            try
            {
                while (!stop)
                {
                    try
                    {
                        if (db == IntPtr.Zero)
                        {
                            db = OpenDb();
                            lastVersion = -1;
                        }
                        if (db != IntPtr.Zero)
                        {
                            long v = DataVersion(db);
                            if (v < 0) { sqlite3_close(db); db = IntPtr.Zero; }
                            else if (v != lastVersion || first)
                            {
                                lastVersion = v;
                                first = false;
                                Refresh(db);
                            }
                        }
                    }
                    catch { try { if (db != IntPtr.Zero) sqlite3_close(db); } catch { } db = IntPtr.Zero; }
                    for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(100);
                }
            }
            finally
            {
                try { if (db != IntPtr.Zero) sqlite3_close(db); } catch { }
            }
        }
    
        static byte[] Utf8Z(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            byte[] r = new byte[b.Length + 1];
            Buffer.BlockCopy(b, 0, r, 0, b.Length);
            return r;
        }
    
        static IntPtr OpenDb()
        {
            string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\Windows\Notifications\wpndatabase.db");
            if (!File.Exists(path)) return IntPtr.Zero;
            string uri = "file:" + path.Replace('\\', '/').Replace("%", "%25").Replace("?", "%3f").Replace("#", "%23").Replace(" ", "%20") + "?mode=ro";
            IntPtr db;
            int rc = sqlite3_open_v2(Utf8Z(uri), out db, OPEN_FLAGS, IntPtr.Zero);
            if (rc != 0) { if (db != IntPtr.Zero) sqlite3_close(db); return IntPtr.Zero; }
            sqlite3_busy_timeout(db, 200);
            IntPtr cs; if (sqlite3_prepare_v2(db, Utf8Z("PRAGMA cache_size=-64"), -1, out cs, IntPtr.Zero) == 0) { sqlite3_step(cs); } if (cs != IntPtr.Zero) sqlite3_finalize(cs); // 64 KB page cache: only a few badge rows are read
            return db;
        }
    
        static long DataVersion(IntPtr db)
        {
            IntPtr st;
            byte[] sql = Utf8Z("PRAGMA data_version");
            if (sqlite3_prepare_v2(db, sql, -1, out st, IntPtr.Zero) != 0) { if (st != IntPtr.Zero) sqlite3_finalize(st); return -1; }
            try { return sqlite3_step(st) == SQLITE_ROW ? sqlite3_column_int64(st, 0) : -1; }
            finally { sqlite3_finalize(st); }
        }
    
        static string ColText(IntPtr st, int col)
        {
            IntPtr p = sqlite3_column_blob(st, col);
            int n = sqlite3_column_bytes(st, col);
            if (p == IntPtr.Zero || n <= 0) return "";
            byte[] b = new byte[n];
            Marshal.Copy(p, b, 0, n);
            // Tolerate UTF-16 payloads (NUL bytes) as well as UTF-8.
            bool wide = n >= 2 && (b[1] == 0 || (b[0] == 0xFF && b[1] == 0xFE));
            string s = wide ? Encoding.Unicode.GetString(b) : Encoding.UTF8.GetString(b);
            return s.TrimStart('\uFEFF');
        }
    
        static readonly System.Text.RegularExpressions.Regex ValueRx = new System.Text.RegularExpressions.Regex("<badge\\b[^>]*?\\bvalue\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    
        static string Parse(string xml)
        {
            System.Text.RegularExpressions.Match m = ValueRx.Match(xml);
            if (!m.Success) return null;
            string v = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
            if (v.Length == 0 || v.Equals("none", StringComparison.OrdinalIgnoreCase)) return null;
            int n;
            if (int.TryParse(v, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out n))
                return n > 0 ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            return "\u2022";
        }
    
        static void Refresh(IntPtr db)
        {
            Dictionary<string, string> fresh = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            IntPtr st;
            byte[] sql = Utf8Z("SELECT h.PrimaryId, n.Payload FROM Notification n JOIN NotificationHandler h ON h.RecordId = n.HandlerId WHERE n.Type = 'badge'");
            if (sqlite3_prepare_v2(db, sql, -1, out st, IntPtr.Zero) != 0)
            {
                if (st != IntPtr.Zero) sqlite3_finalize(st);
                return; // tables missing: no badges
            }
            try
            {
                while (sqlite3_step(st) == SQLITE_ROW)
                {
                    string id = ColText(st, 0);
                    if (id.Length == 0) continue;
                    string val = Parse(ColText(st, 1));
                    if (val != null) fresh[id] = val; // later rows win
                }
            }
            finally { sqlite3_finalize(st); }
    
            bool changed;
            lock (sync)
            {
                changed = fresh.Count != map.Count;
                if (!changed)
                    foreach (KeyValuePair<string, string> kv in fresh)
                    {
                        string old;
                        if (!map.TryGetValue(kv.Key, out old) || old != kv.Value) { changed = true; break; }
                    }
                if (changed) map = fresh;
            }
            if (changed)
            {
                Action h = Changed;
                if (h != null) { try { h(); } catch { } }
            }
        }
    }

    // ---- macOS-style genie minimize / restore for windows the Dock minimizes and restores
    // Genie minimize/restore animation (math from the MIT-licensed Muelle dock, reimplemented).
    // C# 5, references: System, System.Core, WindowsBase, PresentationCore, PresentationFramework, System.Xaml.
    public static class Genie
    {
        // ---------- tunables ----------
        const int MaxStrips = 48;
        const double MinimizeSeconds = 0.45;
        const double RestoreSeconds = 0.40;
        const int MaxSnapWidth = 960;
    
        /// <summary>Stats of the last finished animation (frames, avg build ms, avg/max frame interval ms).</summary>
        public static string LastStats = "";
        public static double Speed = 1.0;
    
        // ---------- public API ----------
    
        public static BitmapSource Capture(IntPtr hwnd)
        {
            IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, oldObj = IntPtr.Zero;
            try
            {
                if (hwnd == IntPtr.Zero) return null;
                RECT wr;
                if (!GetWindowRect(hwnd, out wr)) return null;
                int fullW = wr.Right - wr.Left, fullH = wr.Bottom - wr.Top;
                if (fullW <= 0 || fullH <= 0 || fullW > 16000 || fullH > 16000) return null;
    
                // visible frame (without the invisible resize/shadow border)
                RECT fr;
                if (DwmGetWindowAttribute(hwnd, 9, out fr, Marshal.SizeOf(typeof(RECT))) != 0) fr = wr;
                int cx = Math.Max(0, fr.Left - wr.Left), cy = Math.Max(0, fr.Top - wr.Top);
                int cw = Math.Min(fullW - cx, fr.Right - fr.Left), ch = Math.Min(fullH - cy, fr.Bottom - fr.Top);
                if (cw <= 0 || ch <= 0) { cx = 0; cy = 0; cw = fullW; ch = fullH; }
    
                screenDc = GetDC(IntPtr.Zero);
                memDc = CreateCompatibleDC(screenDc);
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.biSize = 40; bmi.biWidth = fullW; bmi.biHeight = -fullH; // top-down
                bmi.biPlanes = 1; bmi.biBitCount = 32; bmi.biCompression = 0;
                IntPtr bits;
                dib = CreateDIBSection(screenDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || bits == IntPtr.Zero) return null;
                oldObj = SelectObject(memDc, dib);
    
                if (!PrintWindow(hwnd, memDc, 2)) return null; // PW_RENDERFULLCONTENT
                GdiFlush();
    
                int stride = fullW * 4;
                BitmapSource full = BitmapSource.Create(fullW, fullH, 96, 96, PixelFormats.Bgr32, null, bits, stride * fullH, stride);
                BitmapSource part = full;
                if (cx != 0 || cy != 0 || cw != fullW || ch != fullH)
                    part = new CroppedBitmap(full, new Int32Rect(cx, cy, cw, ch));
                return Post(part, cw, true);
            }
            catch { return null; }
            finally
            {
                if (memDc != IntPtr.Zero && oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    
        /// <summary>Common post-processing: downscale to MaxSnapWidth, optional black check, opaque alpha, Win11 rounded corners.
        /// cw = original (pre-scale) width of part. Returns a frozen Pbgra32 bitmap, or null if rejectBlack and the image is empty.</summary>
        static BitmapSource Post(BitmapSource part, int cw, bool rejectBlack)
        {
            if (cw > MaxSnapWidth)
            {
                double k = (double)MaxSnapWidth / cw;
                part = new TransformedBitmap(part, new ScaleTransform(k, k));
            }
            int w = part.PixelWidth, h = part.PixelHeight;
            int st = w * 4;
            byte[] buf = new byte[st * h];
            part.CopyPixels(buf, st, 0);
            int lit = 0, probes = 0; for (int i = 0; i < buf.Length; i += 4 * 97) { probes++; if (buf[i] > 8 || buf[i + 1] > 8 || buf[i + 2] > 8) lit++; }
            if (rejectBlack && probes > 0 && lit * 50 < probes) return null; // nothing came back (GPU-drawn window): let Windows animate it
            for (int i = 3; i < buf.Length; i += 4) buf[i] = 255;
            double rad = 8.0 * w / Math.Max(1, cw); int ri = (int)Math.Ceiling(rad);
            for (int yy = 0; yy < ri && yy < h; yy++) for (int xx = 0; xx < ri && xx < w; xx++)
            {
                double dx = rad - xx - 0.5, dy = rad - yy - 0.5; double dd = Math.Sqrt(dx * dx + dy * dy) - rad; if (dd <= -1) continue;
                byte a = (byte)(dd >= 0 ? 0 : (int)(255 * -dd));
                int[] ys = { yy, h - 1 - yy }, xs = { xx, w - 1 - xx };
                foreach (int y2 in ys) foreach (int x2 in xs) { int o = y2 * st + x2 * 4; buf[o] = (byte)(buf[o] * a / 255); buf[o + 1] = (byte)(buf[o + 1] * a / 255); buf[o + 2] = (byte)(buf[o + 2] * a / 255); buf[o + 3] = a; }
            }
            BitmapSource result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, buf, st);
            result.Freeze();
            return result;
        }

        /// <summary>Copy of what is currently on screen inside framePx (physical pixels, virtual-screen coordinates).
        /// Null on any failure or if the clipped area is smaller than 40x40.</summary>
        public static BitmapSource CaptureScreen(Rect framePx)
        {
            IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, oldObj = IntPtr.Zero;
            try
            {
                if (double.IsNaN(framePx.X) || double.IsNaN(framePx.Y) || double.IsNaN(framePx.Width) || double.IsNaN(framePx.Height)
                    || double.IsInfinity(framePx.Width) || double.IsInfinity(framePx.Height)) return null;
                int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
                if (vw <= 0 || vh <= 0) return null;
                int x0 = (int)Math.Round(framePx.Left), y0 = (int)Math.Round(framePx.Top);
                int x1 = (int)Math.Round(framePx.Right), y1 = (int)Math.Round(framePx.Bottom);
                if (x0 < vx) x0 = vx;
                if (y0 < vy) y0 = vy;
                if (x1 > vx + vw) x1 = vx + vw;
                if (y1 > vy + vh) y1 = vy + vh;
                int w = x1 - x0, h = y1 - y0;
                if (w < 40 || h < 40 || w > 16000 || h > 16000) return null;

                screenDc = GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero) return null;
                memDc = CreateCompatibleDC(screenDc);
                if (memDc == IntPtr.Zero) return null;
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.biSize = 40; bmi.biWidth = w; bmi.biHeight = -h; // top-down
                bmi.biPlanes = 1; bmi.biBitCount = 32; bmi.biCompression = 0;
                IntPtr bits;
                dib = CreateDIBSection(screenDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || bits == IntPtr.Zero) return null;
                oldObj = SelectObject(memDc, dib);

                if (!BitBlt(memDc, 0, 0, w, h, screenDc, x0, y0, 0x00CC0020)) return null; // SRCCOPY
                GdiFlush();

                int stride = w * 4;
                BitmapSource part = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, bits, stride * h, stride);
                return Post(part, w, false);
            }
            catch { return null; }
            finally
            {
                if (memDc != IntPtr.Zero && oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public static void Play(BitmapSource snap, Rect windowPx, Rect slotPx, bool restore, Action done)
        {
            Play(snap, windowPx, slotPx, restore, null, done);
        }
    
        /// <summary>firstFrame (optional) runs once the first frame is on screen: hide the real window (minimize)
        /// or nothing (restore). done runs when finished or on any failure; for restore, show the real window in done.</summary>
        public static void Play(BitmapSource snap, Rect windowPx, Rect slotPx, bool restore, Action firstFrame, Action done)
        {
            GenieRun run = null;
            try
            {
                if (snap == null || windowPx.Width < 2 || windowPx.Height < 2) { Fire(firstFrame); Fire(done); return; }
                run = new GenieRun(snap, windowPx, slotPx, restore, firstFrame, done);
                run.Start();
            }
            catch
            {
                if (run != null) run.Abort(); else { Fire(firstFrame); Fire(done); }
            }
        }
    
        static void Fire(Action a)
        {
            if (a == null) return;
            try { a(); } catch { }
        }
    
        // ---------- math ----------
        static double Clamp(double x) { return x < 0 ? 0 : (x > 1 ? 1 : x); }
        static double Smooth(double x) { x = Clamp(x); return x * x * (3 - 2 * x); }
        static double Bend(double t) { return Smooth(t / 0.5); }
        static double Slide(double t) { double x = Clamp((t - 0.15) / 0.85); return x * x; }
    
        // ---------- run ----------
        sealed class GenieRun
        {
            readonly Rect W, S;
            readonly bool restore;
            readonly double duration;
            Action firstFrame, done;
            BitmapSource snap;
            CroppedBitmap[] strips;
            double[] srcTop, srcBot;
            int n;
            Window win;
            Surface surface;
            Matrix toDip;
            double originX, originY;
            Stopwatch clock = new Stopwatch();
            TimeSpan lastRender = TimeSpan.MinValue;
            bool attached, finished, shownFirst;
            // stats
            int frames; double buildSum, intervalSum, intervalMax; long lastTicks;
    
            public GenieRun(BitmapSource snap, Rect w, Rect s, bool restore, Action firstFrame, Action done)
            {
                this.snap = snap; W = w; S = s; this.restore = restore; this.firstFrame = firstFrame; this.done = done;
                duration = (restore ? RestoreSeconds : MinimizeSeconds) * Speed;
                int ph = snap.PixelHeight;
                n = Math.Max(1, Math.Min(MaxStrips, ph));
                strips = new CroppedBitmap[n];
                srcTop = new double[n]; srcBot = new double[n];
                int pw = snap.PixelWidth;
                for (int i = 0; i < n; i++)
                {
                    int y0 = (int)Math.Round((double)i * ph / n);
                    int y1 = (int)Math.Round((double)(i + 1) * ph / n);
                    if (y1 <= y0) y1 = Math.Min(ph, y0 + 1);
                    if (y0 >= ph) y0 = ph - 1;
                    CroppedBitmap cb = new CroppedBitmap(snap, new Int32Rect(0, y0, pw, Math.Max(1, y1 - y0)));
                    cb.Freeze();
                    strips[i] = cb;
                    srcTop[i] = (double)i / n; srcBot[i] = (double)(i + 1) / n;
                }
            }
    
            public void Start()
            {
                int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
                if (vw <= 0 || vh <= 0) { vx = 0; vy = 0; vw = 1920; vh = 1080; }
                // shrink the overlay to the bounding box of window+slot (less layered-window memory than the whole virtual screen)
                int bx0 = (int)Math.Floor(Math.Min(W.Left, S.Left)) - 16, by0 = (int)Math.Floor(Math.Min(W.Top, S.Top)) - 16;
                int bx1 = (int)Math.Ceiling(Math.Max(W.Right, S.Right)) + 16, by1 = (int)Math.Ceiling(Math.Max(W.Bottom, S.Bottom)) + 16;
                bx0 = Math.Max(bx0, vx); by0 = Math.Max(by0, vy); bx1 = Math.Min(bx1, vx + vw); by1 = Math.Min(by1, vy + vh);
                if (bx1 - bx0 > 8 && by1 - by0 > 8) { vx = bx0; vy = by0; vw = bx1 - bx0; vh = by1 - by0; }
                originX = vx; originY = vy;
                surface = new Surface();
                win = new Window();
                win.WindowStyle = WindowStyle.None;
                win.ResizeMode = ResizeMode.NoResize;
                win.AllowsTransparency = true;
                win.Background = Brushes.Transparent;
                win.Topmost = true;
                win.ShowActivated = false;
                win.ShowInTaskbar = false;
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.UseLayoutRounding = false;
                win.SnapsToDevicePixels = false;
                win.Content = surface;
                RenderOptions.SetBitmapScalingMode(surface, BitmapScalingMode.Linear);
                RenderOptions.SetEdgeMode(surface, EdgeMode.Aliased);
    
                win.SourceInitialized += delegate
                {
                    try
                    {
                        WindowInteropHelper wih = new WindowInteropHelper(win);
                        IntPtr h = wih.Handle;
                        HwndSource src = HwndSource.FromHwnd(h);
                        toDip = src.CompositionTarget.TransformFromDevice;
                        Point p0 = toDip.Transform(new Point(0, 0));
                        Point sz = toDip.Transform(new Point(vw, vh));
                        win.Left = p0.X + toDip.Transform(new Point(vx, vy)).X;
                        win.Top = toDip.Transform(new Point(vx, vy)).Y;
                        win.Width = sz.X; win.Height = sz.Y;
                        long ex = GetStyle(h, -20).ToInt64();
                        ex |= 0x20L | 0x80000L | 0x08000000L | 0x80L; // TRANSPARENT|LAYERED|NOACTIVATE|TOOLWINDOW
                        SetStyle(h, -20, new IntPtr(ex));
                        SetWindowPos(h, new IntPtr(-1), vx, vy, vw, vh, 0x0010 | 0x0040); // NOACTIVATE|SHOWWINDOW
                    }
                    catch { }
                };
    
                // matrix: pixel (screen) -> overlay DIP
                toDip = Matrix.Identity;
                win.Loaded += delegate
                {
                    try
                    {
                        HwndSource src = HwndSource.FromHwnd(new WindowInteropHelper(win).Handle);
                        if (src != null && src.CompositionTarget != null) toDip = src.CompositionTarget.TransformFromDevice;
                    }
                    catch { }
                };
    
                // Prime matrix from the system DPI so the very first frame is already right.
                try
                {
                    IntPtr dc = GetDC(IntPtr.Zero);
                    int dpi = GetDeviceCaps(dc, 88);
                    ReleaseDC(IntPtr.Zero, dc);
                    if (dpi > 0) { double k = 96.0 / dpi; toDip = new Matrix(k, 0, 0, k, 0, 0); }
                }
                catch { }
    
                Draw(restore ? 1.0 : 0.0);
                win.Show();
                // refresh matrix with the real one and redraw the initial state
                try
                {
                    HwndSource src = HwndSource.FromHwnd(new WindowInteropHelper(win).Handle);
                    if (src != null && src.CompositionTarget != null) toDip = src.CompositionTarget.TransformFromDevice;
                }
                catch { }
                Draw(restore ? 1.0 : 0.0);
    
                clock.Start();
                CompositionTarget.Rendering += OnRendering;
                attached = true;
            }
    
            int holdTicks;
            void OnRendering(object sender, EventArgs e)
            {
                if (finished) return;
                try
                {
                    RenderingEventArgs ra = e as RenderingEventArgs;
                    if (ra != null)
                    {
                        if (ra.RenderingTime == lastRender) return; // same frame, skip duplicate
                        lastRender = ra.RenderingTime;
                    }
                    if (!shownFirst)
                    {
                        // hold the still copy over the real window for a few frames: the layered overlay is only on screen
                        // a frame or two after the first tick, and hiding the real window earlier flashes the desktop
                        if (++holdTicks < 4) return;
                        shownFirst = true;
                        Action f = firstFrame; firstFrame = null; Fire(f);
                        clock.Restart();
                        lastTicks = Stopwatch.GetTimestamp();
                        return;
                    }
                    double p = clock.Elapsed.TotalSeconds / duration;
                    bool last = p >= 1.0;
                    if (p > 1.0) p = 1.0;
                    double t = restore ? 1.0 - p : p;
    
                    long now = Stopwatch.GetTimestamp();
                    double iv = (now - lastTicks) * 1000.0 / Stopwatch.Frequency;
                    lastTicks = now;
                    if (frames > 0) { intervalSum += iv; if (iv > intervalMax) intervalMax = iv; }
    
                    long a = Stopwatch.GetTimestamp();
                    Draw(t);
                    buildSum += (Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency;
                    frames++;
    
                    if (last) Finish();
                }
                catch { Abort(); }
            }
    
            void Draw(double t)
            {
                double bend = Bend(t);
                double shift = Slide(t) * Math.Max(0, S.Bottom - W.Top);
                double height = W.Bottom - W.Top;
                double denom = S.Top - W.Top;
                using (DrawingContext dc = surface.Visual.RenderOpen())
                {
                    Matrix m = Matrix.Identity;
                    m.Translate(-originX, -originY);
                    m.Append(toDip);
                    dc.PushTransform(new MatrixTransform(m));
                    for (int i = 0; i < n; i++)
                    {
                        double top = W.Top + srcTop[i] * height + shift;
                        double bottom = Math.Min(W.Top + srcBot[i] * height + shift, S.Bottom);
                        if (top >= S.Bottom) continue; // hidden
                        double y = (top + bottom) * 0.5;
                        double along = denom > 1 ? Clamp((y - W.Top) / denom) : 1.0;
                        double curve = (1 - Math.Cos(Math.PI * along)) * 0.5 * bend;
                        double left = W.Left + (S.Left - W.Left) * curve;
                        double right = W.Right + (S.Right - W.Right) * curve;
                        double h = bottom - top;
                        if (h <= 0 || right - left <= 0) continue;
                        dc.DrawImage(strips[i], new Rect(left, top, right - left, h + 0.6));
                    }
                    dc.Pop();
                }
            }
    
            void Finish()
            {
                if (finished) return;
                finished = true;
                Detach();
                if (frames > 0)
                    LastStats = string.Format("{0} frames={1} build_avg={2:F3}ms interval_avg={3:F2}ms interval_max={4:F2}ms strips={5}",
                        restore ? "restore" : "minimize", frames, buildSum / frames, frames > 1 ? intervalSum / (frames - 1) : 0, intervalMax, n);
                Action d = done; done = null;
                Fire(d); // caller shows/hides the real window first; the overlay stays a moment so the window can paint under it (no flash)
                DispatcherTimer late = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(restore ? 110 : 40) };
                late.Tick += delegate { late.Stop(); Cleanup(); }; late.Start();
            }
    
            public void Abort()
            {
                if (finished) return;
                finished = true;
                Detach();
                Action f = firstFrame; firstFrame = null; Fire(f);
                Action d = done; done = null; Fire(d);
                Cleanup();
            }
    
            void Detach()
            {
                if (attached) { CompositionTarget.Rendering -= OnRendering; attached = false; }
            }
    
            void Cleanup()
            {
                try
                {
                    Detach();
                    if (surface != null) { using (DrawingContext dc = surface.Visual.RenderOpen()) { } }
                    if (win != null) { win.Content = null; win.Close(); }
                }
                catch { }
                win = null; surface = null; strips = null; snap = null;
            }
        }
    
        // One DrawingVisual hosted in a lightweight element: no layout pass per frame.
        sealed class Surface : FrameworkElement
        {
            public readonly DrawingVisual Visual = new DrawingVisual();
            public Surface()
            {
                IsHitTestVisible = false;
                AddVisualChild(Visual);
            }
            protected override int VisualChildrenCount { get { return 1; } }
            protected override Visual GetVisualChild(int index) { return Visual; }
        }
    
        // ---------- interop ----------
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }
    
        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFO
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
            public int bmiColors;
        }
    
        static IntPtr GetStyle(IntPtr h, int idx)
        {
            return IntPtr.Size == 8 ? GetWindowLongPtr64(h, idx) : new IntPtr(GetWindowLong32(h, idx));
        }
        static void SetStyle(IntPtr h, int idx, IntPtr v)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, idx, v); else SetWindowLong32(h, idx, v.ToInt32());
        }
    
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong32(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong32(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int i);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    }
}
