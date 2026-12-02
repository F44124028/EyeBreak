using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EyeBreak
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // First run from anywhere else: copy to the install folder, register auto-start, relaunch.
            if (Installer.EnsureInstalled()) return;

            bool createdNew;
            using (var mutex = new Mutex(true, "EyeBreak_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    // Already running: ask that copy to show its settings window.
                    NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, NativeMethods.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool trayOnly = Array.IndexOf(args, "--tray") >= 0;
                Application.Run(new TrayApp(!trayOnly));
                GC.KeepAlive(mutex);
            }
        }
    }

    static class Installer
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        internal static string InstallDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EyeBreak");

        internal static string InstalledExe => Path.Combine(InstallDir, "EyeBreak.exe");

        /// <summary>Returns true when this process should exit because the installed copy was started.</summary>
        internal static bool EnsureInstalled()
        {
            string self = Path.GetFullPath(Application.ExecutablePath);
            if (string.Equals(self, Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase))
            {
                SetAutoStart();
                return false;
            }
            try
            {
                Directory.CreateDirectory(InstallDir);
                try
                {
                    File.Copy(self, InstalledExe, true);
                }
                catch (IOException)
                {
                    // The installed copy is running and locked; keep using it.
                    if (!File.Exists(InstalledExe)) return false;
                }
                SetAutoStart();
                CreateStartMenuShortcut();
                Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false; // fall back to running from the current location
            }
        }

        internal static void SetAutoStart()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    k.SetValue("EyeBreak", "\"" + InstalledExe + "\" --tray");
                }
            }
            catch { }
        }

        static string ShortcutPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "護眼提醒 Eye Break.lnk");

        static void CreateStartMenuShortcut()
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return;
                dynamic shell = Activator.CreateInstance(t);
                dynamic lnk = shell.CreateShortcut(ShortcutPath);
                lnk.TargetPath = InstalledExe;
                lnk.WorkingDirectory = InstallDir;
                lnk.Description = "護眼提醒 Eye Break";
                lnk.Save();
                Marshal.FinalReleaseComObject(lnk);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { }
        }

        internal static void Uninstall()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue("EyeBreak", false);
            }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\EyeBreak", false); } catch { }
            try { if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath); } catch { }
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + InstallDir + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }
        }
    }

    static class Prefs
    {
        const string Key = @"Software\EyeBreak";

        static int GetInt(string name, int def)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    object v = k?.GetValue(name);
                    return v is int i ? i : def;
                }
            }
            catch { return def; }
        }

        static void SetInt(string name, int value)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    k.SetValue(name, value, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static bool Enabled { get => GetInt("Enabled", 1) != 0; set => SetInt("Enabled", value ? 1 : 0); }
        public static int Interval { get => GetInt("Interval", 30) == 60 ? 60 : 30; set => SetInt("Interval", value); }
        public static int Opacity { get => Math.Max(40, Math.Min(95, GetInt("Opacity", 72))); set => SetInt("Opacity", value); }
        public static bool English { get => GetInt("English", 0) != 0; set => SetInt("English", value ? 1 : 0); }
    }

    static class NativeMethods
    {
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        public static readonly int WM_SHOWME = RegisterWindowMessage("EYEBREAK_SHOWME");
        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public static Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct POWERBROADCAST_SETTING
        {
            public Guid PowerSetting;
            public uint DataLength;
            public byte Data;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid powerSettingGuid, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string message);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
