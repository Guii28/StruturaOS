// StruturaOS installer / uninstaller: one small exe (C# 5, WPF), no extra tools needed.
// Installs per user (no admin): %LOCALAPPDATA%\Programs\StruturaOS, Start Menu shortcut, "Apps > Installed apps" entry with Uninstall.
// Silent switches: /S install without UI, /U uninstall without UI, /D=folder install folder, /AUTOSTART start with Windows, /NOLAUNCH do not start it.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace StruturaSetup
{
    static class Program
    {
        public const string Ver = "0.5.0";
        const string UKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\StruturaOS", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool MoveFileEx(string a, string b, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string win);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string win);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("shell32.dll")] static extern uint SHAppBarMessage(uint msg, ref APPBARDATA d);
        [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public int L, T, R, B; public IntPtr lParam; }

        static string DefaultDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\StruturaOS"); } }
        static string StartMenu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "StruturaOS.lnk"); } }
        static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "StruturaOS.lnk"); } }

        [STAThread]
        static int Main(string[] args)
        {
            string self = Process.GetCurrentProcess().MainModule.FileName, dir = DefaultDir; bool silent = false, uninstall = false, auto = false, launch = true;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase)) dir = a.Substring(3).Trim('"');
                else if (a.Equals("/S", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (a.Equals("/U", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (a.Equals("/AUTOSTART", StringComparison.OrdinalIgnoreCase)) auto = true;
                else if (a.Equals("/NOLAUNCH", StringComparison.OrdinalIgnoreCase)) launch = false;
            }
            bool fromInstalled = Path.GetFileName(self).Equals("Uninstall.exe", StringComparison.OrdinalIgnoreCase);
            if (args.Length > 1 && args[0] == "--uninstall-run") return UninstallRun(args[1], silent || args.Contains("/S"));
            if (fromInstalled || uninstall)
            {
                if (fromInstalled) dir = Path.GetDirectoryName(self);
                // run the real uninstall from a temp copy, so the install folder (and this exe) can be deleted
                string tmp = Path.Combine(Path.GetTempPath(), "StruturaOS-uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                File.Copy(self, tmp, true);
                Process.Start(new ProcessStartInfo(tmp, "--uninstall-run \"" + dir + "\"" + (silent ? " /S" : "")) { UseShellExecute = false });
                return 0;
            }
            Application app = new Application();
            if (silent) { Install(dir, auto, false, launch); return 0; }
            app.Run(new SetupWindow(dir)); return 0;
        }

        static void StopApp() { foreach (Process p in Process.GetProcessesByName("StruturaOS")) { try { p.Kill(); p.WaitForExit(3000); } catch { } } }
        static void Extract(string res, string file) { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res)) using (FileStream f = File.Create(file)) s.CopyTo(f); }
        public static Stream Resource(string res) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(res); }

        static void Shortcut(string lnk, string target, string dir, string icon)
        {
            object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); BindingFlags set = BindingFlags.SetProperty;
            object l = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            l.GetType().InvokeMember("TargetPath", set, null, l, new object[] { target }); l.GetType().InvokeMember("WorkingDirectory", set, null, l, new object[] { dir });
            l.GetType().InvokeMember("IconLocation", set, null, l, new object[] { icon }); l.GetType().InvokeMember("Description", set, null, l, new object[] { "StruturaOS" });
            l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }

        public static void Install(string dir, bool autostart, bool desktop, bool launch)
        {
            StopApp(); Thread.Sleep(400);
            Directory.CreateDirectory(dir);
            string exe = Path.Combine(dir, "StruturaOS.exe"), ico = Path.Combine(dir, "StruturaOS.ico"), un = Path.Combine(dir, "Uninstall.exe");
            Extract("StruturaOS.exe", exe); Extract("StruturaOS.ico", ico);
            File.Copy(Process.GetCurrentProcess().MainModule.FileName, un, true);
            Shortcut(StartMenu, exe, dir, ico); if (desktop) Shortcut(Desktop, exe, dir, ico);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UKey))
            {
                k.SetValue("DisplayName", "StruturaOS"); k.SetValue("DisplayVersion", Ver); k.SetValue("Publisher", "Guilherme José Taborda"); k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", ico); k.SetValue("UninstallString", "\"" + un + "\""); k.SetValue("QuietUninstallString", "\"" + un + "\" /U /S");
                k.SetValue("URLInfoAbout", "https://github.com/Guii28/StruturaOS"); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024 + new FileInfo(un).Length / 1024), RegistryValueKind.DWord);
            }
            using (RegistryKey r = Registry.CurrentUser.CreateSubKey(RunKey)) { if (autostart) r.SetValue("StruturaOS", "\"" + exe + "\" --autostart"); else r.DeleteValue("StruturaOS", false); }
            if (launch) Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false });
        }

        // Shows the Windows taskbar (primary + secondary) and clears the auto-hide flag the app sets, mirroring StruturaOS.cs Taskbar.Restore.
        static void RestoreTaskbar()
        {
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero)
            {
                ShowWindow(tray, 5); // SW_SHOW
                APPBARDATA d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); d.hWnd = tray;
                uint cur = SHAppBarMessage(4, ref d); // ABM_GETSTATE
                if ((cur & 1u) != 0) { d.lParam = new IntPtr(cur & ~1u); SHAppBarMessage(10, ref d); } // ABM_SETSTATE: drop ABS_AUTOHIDE
            }
            IntPtr sec = IntPtr.Zero;
            while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) ShowWindow(sec, 5);
        }

        static int UninstallRun(string dir, bool silent)
        {
            Thread.Sleep(600);
            bool wipe = false;
            if (!silent)
            {
                if (MessageBox.Show("Remove StruturaOS from this PC?\nThe Windows taskbar will come back.", "Uninstall StruturaOS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 0;
                wipe = MessageBox.Show("Also delete your StruturaOS settings and pinned Dock items?", "Uninstall StruturaOS", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
            }
            string exe = Path.Combine(dir, "StruturaOS.exe");
            StopApp();
            if (File.Exists(exe)) { try { Process p = Process.Start(new ProcessStartInfo(exe, "--restore") { UseShellExecute = false }); if (p != null) p.WaitForExit(8000); } catch { } } // brings the Windows taskbar back
            RestoreTaskbar(); // the installer does it itself too, in case the app was killed or --restore did not run
            foreach (string f in new string[] { StartMenu, Desktop }) { try { File.Delete(f); } catch { } }
            try { Registry.CurrentUser.DeleteSubKeyTree(UKey, false); } catch { }
            try { using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RunKey, true)) { if (r != null) r.DeleteValue("StruturaOS", false); } } catch { }
            for (int i = 0; i < 10 && Directory.Exists(dir); i++) { try { Directory.Delete(dir, true); } catch { Thread.Sleep(400); } }
            if (wipe) { try { Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StruturaOS"), true); } catch { } }
            try { MoveFileEx(Process.GetCurrentProcess().MainModule.FileName, null, 4); } catch { } // delete this temp copy on next restart
            if (!silent) MessageBox.Show("StruturaOS was removed.", "Uninstall StruturaOS", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
    }

    class SetupWindow : Window
    {
        public SetupWindow(string dir)
        {
            Title = "StruturaOS Setup"; Width = 470; Height = 400; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x20)); Brush fg = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF5)), dim = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6)), orange = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x3D));
            BitmapSource logo = null;
            try { using (Stream s = Program.Resource("StruturaOS.ico")) { IconBitmapDecoder d = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); logo = d.Frames.OrderByDescending(delegate (BitmapFrame f) { return f.PixelWidth; }).First(); logo.Freeze(); } Icon = logo; } catch { }
            StackPanel sp = new StackPanel { Margin = new Thickness(34, 26, 34, 20) };
            if (logo != null) sp.Children.Add(new Image { Source = logo, Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left });
            sp.Children.Add(new TextBlock { Text = "StruturaOS", FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = fg, Margin = new Thickness(0, 10, 0, 0) });
            sp.Children.Add(new TextBlock { Text = "A macOS-style top bar, Dock and Spotlight for Windows. Version " + Program.Ver, FontSize = 12.5, Foreground = dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) });
            CheckBox auto = new CheckBox { Content = "Start StruturaOS with Windows", IsChecked = true, Foreground = fg, Margin = new Thickness(0, 0, 0, 6) };
            CheckBox desk = new CheckBox { Content = "Create a desktop shortcut", IsChecked = false, Foreground = fg, Margin = new Thickness(0, 0, 0, 6) };
            CheckBox run = new CheckBox { Content = "Open StruturaOS when finished", IsChecked = true, Foreground = fg, Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(auto); sp.Children.Add(desk); sp.Children.Add(run);
            sp.Children.Add(new TextBlock { Text = "Installs for your user only, no administrator needed:\n" + dir, FontSize = 11.5, Foreground = dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            TextBlock msg = new TextBlock { FontSize = 12.5, Foreground = orange, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            Button go = new Button { Content = "Install", Padding = new Thickness(22, 8, 22, 8), HorizontalAlignment = HorizontalAlignment.Left, FontSize = 13, FontWeight = FontWeights.SemiBold, Background = orange, Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            go.Click += delegate
            {
                if (go.Content.ToString() == "Close") { Close(); return; }
                go.IsEnabled = false; msg.Text = "Installing\u2026";
                try { Program.Install(dir, auto.IsChecked == true, desk.IsChecked == true, run.IsChecked == true); msg.Text = "StruturaOS is installed. To remove it: Settings > Apps > Installed apps > StruturaOS > Uninstall."; go.Content = "Close"; }
                catch (Exception ex) { msg.Text = "Could not install: " + ex.Message; go.Content = "Close"; }
                go.IsEnabled = true;
            };
            sp.Children.Add(msg); sp.Children.Add(go); Content = sp;
        }
    }
}
