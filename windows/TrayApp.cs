using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EyeBreak
{
    /// <summary>
    /// Runs in the system tray. Counts continuous screen-on time; after the chosen
    /// interval shows a 30-second overlay. Screen off (display off, locked or asleep)
    /// for 3 minutes resets the count.
    /// </summary>
    sealed class TrayApp : ApplicationContext
    {
        internal static TrayApp Current;
        static readonly TimeSpan ResetAfterOff = TimeSpan.FromMinutes(3);

        readonly NotifyIcon tray;
        readonly MessageWindow messages;
        readonly Timer timer;
        readonly WindowsFormsSynchronizationContext ui;
        readonly Icon appIcon;

        internal long UsedMs;
        bool displayOn = true;
        bool locked;
        DateTime lastTick = DateTime.UtcNow;
        DateTime? offSince;
        OverlayManager overlay;
        SettingsForm settings;

        public TrayApp(bool showSettings)
        {
            Current = this;
            ui = new WindowsFormsSynchronizationContext();
            appIcon = LoadIcon();

            messages = new MessageWindow(this);

            tray = new NotifyIcon { Icon = appIcon, Visible = true, Text = "護眼提醒 Eye Break" };
            tray.DoubleClick += (s, e) => ShowSettings();
            BuildMenu();

            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            timer = new Timer { Interval = 1000 };
            timer.Tick += (s, e) => Tick();
            timer.Start();

            if (showSettings) ShowSettings();
        }

        internal Icon AppIcon => appIcon;

        static Icon LoadIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; }
            catch { return SystemIcons.Application; }
        }

        internal bool ScreenOn => displayOn && !locked;
        internal bool Running => Prefs.Enabled;

        internal void BuildMenu()
        {
            bool en = Prefs.English;
            var menu = new ContextMenuStrip();
            menu.Items.Add(en ? "Settings" : "設定", null, (s, e) => ShowSettings());
            menu.Items.Add(en ? "Preview overlay" : "預覽遮罩", null, (s, e) => ShowOverlay());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(en ? "Uninstall" : "解除安裝", null, (s, e) => UninstallClicked());
            menu.Items.Add(en ? "Quit" : "結束", null, (s, e) => Quit());
            var old = tray.ContextMenuStrip;
            tray.ContextMenuStrip = menu;
            old?.Dispose();
        }

        internal void ShowSettings()
        {
            if (settings == null || settings.IsDisposed)
            {
                settings = new SettingsForm(this);
            }
            settings.Show();
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.Activate();
        }

        // ---------- screen state ----------

        void UpdateScreen(Action change)
        {
            bool before = ScreenOn;
            Accumulate();
            change();
            bool after = ScreenOn;
            if (before && !after)
            {
                offSince = DateTime.UtcNow;
            }
            else if (!before && after)
            {
                if (offSince.HasValue && DateTime.UtcNow - offSince.Value >= ResetAfterOff) UsedMs = 0;
                offSince = null;
                lastTick = DateTime.UtcNow;
            }
        }

        internal void OnDisplayState(bool on) => UpdateScreen(() => displayOn = on);

        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            ui.Post(_ =>
            {
                if (e.Reason == SessionSwitchReason.SessionLock) UpdateScreen(() => locked = true);
                else if (e.Reason == SessionSwitchReason.SessionUnlock) UpdateScreen(() => locked = false);
            }, null);
        }

        void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            ui.Post(_ =>
            {
                if (e.Mode == PowerModes.Suspend) UpdateScreen(() => displayOn = false);
                else if (e.Mode == PowerModes.Resume) UpdateScreen(() => displayOn = true);
            }, null);
        }

        // ---------- timing ----------

        void Accumulate()
        {
            DateTime now = DateTime.UtcNow;
            if (ScreenOn && overlay == null && Prefs.Enabled)
            {
                double d = (now - lastTick).TotalMilliseconds;
                if (d > 0 && d < 10 * 60 * 1000) UsedMs += (long)d; // ignore jumps such as sleep
            }
            lastTick = now;
        }

        void Tick()
        {
            Accumulate();
            if (overlay == null && ScreenOn && Prefs.Enabled && UsedMs >= Prefs.Interval * 60000L)
            {
                ShowOverlay();
            }
            if (settings != null && !settings.IsDisposed && settings.Visible) settings.RefreshStatus();
            UpdateTrayText();
        }

        void UpdateTrayText()
        {
            bool en = Prefs.English;
            string t;
            if (!Prefs.Enabled)
            {
                t = en ? "Eye Break: off" : "護眼提醒：已關閉";
            }
            else
            {
                long left = Math.Max(0, Prefs.Interval * 60000L - UsedMs);
                int min = (int)Math.Ceiling(left / 60000.0);
                t = en ? "Eye Break: next break in " + min + " min" : "護眼提醒：約 " + min + " 分鐘後休息";
            }
            if (tray.Text != t) tray.Text = t;
        }

        internal void ShowOverlay()
        {
            if (overlay != null) return;
            overlay = new OverlayManager(Prefs.English, Prefs.Opacity / 100.0, OverlayDone);
            overlay.Show();
        }

        void OverlayDone()
        {
            overlay = null;
            UsedMs = 0;
            lastTick = DateTime.UtcNow;
        }

        internal void ResetCount()
        {
            UsedMs = 0;
            lastTick = DateTime.UtcNow;
        }

        // ---------- exit ----------

        void UninstallClicked()
        {
            bool en = Prefs.English;
            var r = MessageBox.Show(
                en ? "Remove Eye Break from this computer?" : "要從這台電腦移除護眼提醒嗎？",
                en ? "Uninstall" : "解除安裝",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (r != DialogResult.OK) return;
            Installer.Uninstall();
            Quit();
        }

        internal void Quit()
        {
            timer.Stop();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            overlay?.CloseAll();
            messages.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (settings != null && !settings.IsDisposed) settings.ForceClose();
            ExitThread();
        }

        /// <summary>Hidden top-level window: display on/off notifications and the "show me" broadcast.</summary>
        sealed class MessageWindow : NativeWindow, IDisposable
        {
            readonly TrayApp app;
            IntPtr powerHandle;

            public MessageWindow(TrayApp app)
            {
                this.app = app;
                CreateHandle(new CreateParams { Caption = "EyeBreakMessageWindow" });
                Guid g = NativeMethods.GUID_CONSOLE_DISPLAY_STATE;
                powerHandle = NativeMethods.RegisterPowerSettingNotification(Handle, ref g, 0);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_POWERBROADCAST && m.WParam.ToInt32() == NativeMethods.PBT_POWERSETTINGCHANGE)
                {
                    var s = (NativeMethods.POWERBROADCAST_SETTING)Marshal.PtrToStructure(
                        m.LParam, typeof(NativeMethods.POWERBROADCAST_SETTING));
                    if (s.PowerSetting == NativeMethods.GUID_CONSOLE_DISPLAY_STATE)
                    {
                        // 0 = off, 1 = on, 2 = dimmed (still counts as on)
                        app.OnDisplayState(s.Data != 0);
                    }
                }
                else if (m.Msg == NativeMethods.WM_SHOWME && NativeMethods.WM_SHOWME != 0)
                {
                    app.ShowSettings();
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                if (powerHandle != IntPtr.Zero)
                {
                    NativeMethods.UnregisterPowerSettingNotification(powerHandle);
                    powerHandle = IntPtr.Zero;
                }
                DestroyHandle();
            }
        }
    }
}
