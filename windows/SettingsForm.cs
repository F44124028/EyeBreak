using System;
using System.Drawing;
using System.Windows.Forms;

namespace EyeBreak
{
    /// <summary>Settings window in the warm orange / brown palette.</summary>
    sealed class SettingsForm : Form
    {
        static readonly Color BG = Color.FromArgb(0xFB, 0xF5, 0xEE);
        static readonly Color DARK = Color.FromArgb(0x3A, 0x26, 0x18);
        static readonly Color ORANGE = Color.FromArgb(0xE8, 0x91, 0x4A);
        static readonly Color BURNT = Color.FromArgb(0xB5, 0x54, 0x1F);
        static readonly Color DEEP = Color.FromArgb(0x8A, 0x3E, 0x15);
        static readonly Color PALE = Color.FromArgb(0xFB, 0xE7, 0xD6);
        static readonly Color BORDER = Color.FromArgb(0xE3, 0xCD, 0xB8);
        static readonly Color DIVIDER = Color.FromArgb(0xF3, 0xE8, 0xDC);
        static readonly Color TEXT = Color.FromArgb(0x2B, 0x1D, 0x14);
        static readonly Color MUTED = Color.FromArgb(0x7A, 0x5E, 0x4A);
        static readonly Color ON_ORANGE = Color.FromArgb(0x2B, 0x1A, 0x0E);
        static readonly Color SOFT_WHITE = Color.FromArgb(0xE6, 0xD9, 0xCC);

        readonly TrayApp app;
        bool forceClose;
        bool en;
        float k = 1f;

        Label countdown;
        Label used;
        Button btn30, btn60, btnZh, btnEn;

        public SettingsForm(TrayApp app)
        {
            this.app = app;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BG;
            Icon = app.AppIcon;
            ShowInTaskbar = true;
            Build();
        }

        int S(int v) => (int)Math.Round(v * k);
        Rectangle R(int x, int y, int w, int h) => new Rectangle(S(x), S(y), S(w), S(h));

        void Build()
        {
            SuspendLayout();
            var old = new Control[Controls.Count];
            Controls.CopyTo(old, 0);
            Controls.Clear();
            foreach (Control c in old) c.Dispose();

            en = Prefs.English;
            k = DeviceDpi / 96f;
            string fontName = en ? "Segoe UI" : "Microsoft JhengHei UI";
            Font = new Font(fontName, 10f);
            Text = en ? "Eye Break" : "護眼提醒";
            ClientSize = new Size(S(460), S(530));

            // ----- dark status card -----
            var dark = new Panel { Bounds = R(20, 20, 420, 108), BackColor = DARK };
            dark.Controls.Add(new Label
            {
                Text = en ? "Next break in" : "距離下次休息",
                ForeColor = SOFT_WHITE,
                AutoSize = true,
                Location = new Point(S(18), S(14))
            });
            countdown = new Label
            {
                Text = "--:--",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 24f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(14), S(34))
            };
            dark.Controls.Add(countdown);
            used = new Label
            {
                ForeColor = SOFT_WHITE,
                Font = new Font(fontName, 9f),
                AutoSize = true,
                Location = new Point(S(18), S(80))
            };
            dark.Controls.Add(used);
            var preview = new Button
            {
                Text = en ? "Preview" : "預覽遮罩",
                Bounds = R(276, 34, 126, 42),
                FlatStyle = FlatStyle.Flat,
                BackColor = ORANGE,
                ForeColor = ON_ORANGE,
                Font = new Font(fontName, 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            preview.FlatAppearance.BorderSize = 0;
            preview.Click += (s, e) => app.ShowOverlay();
            dark.Controls.Add(preview);
            Controls.Add(dark);

            // ----- settings card -----
            var card = new Panel { Bounds = R(20, 144, 420, 304), BackColor = Color.White };

            var enabled = new CheckBox
            {
                Text = en ? "Reminders on" : "啟用提醒",
                Checked = Prefs.Enabled,
                ForeColor = TEXT,
                Font = new Font(fontName, 10.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(16), S(14))
            };
            enabled.CheckedChanged += (s, e) =>
            {
                Prefs.Enabled = enabled.Checked;
                RefreshStatus();
            };
            card.Controls.Add(enabled);
            card.Controls.Add(Divider(48));

            card.Controls.Add(Heading(en ? "Remind me after" : "使用多久後提醒", 60, fontName));
            string nl = Environment.NewLine;
            btn30 = Option((en ? "30 min" : "30 分鐘") + nl + (en ? "of screen use" : "連續使用"), R(16, 88, 186, 54), fontName);
            btn60 = Option((en ? "60 min" : "60 分鐘") + nl + (en ? "of screen use" : "連續使用"), R(218, 88, 186, 54), fontName);
            btn30.Click += (s, e) => { Prefs.Interval = 30; StyleOptions(); RefreshStatus(); };
            btn60.Click += (s, e) => { Prefs.Interval = 60; StyleOptions(); RefreshStatus(); };
            card.Controls.Add(btn30);
            card.Controls.Add(btn60);
            card.Controls.Add(Divider(156));

            card.Controls.Add(Heading(en ? "Overlay opacity" : "遮罩不透明度", 168, fontName));
            var opValue = new Label
            {
                Text = Prefs.Opacity + "%",
                ForeColor = MUTED,
                TextAlign = ContentAlignment.MiddleRight,
                Bounds = R(330, 166, 74, 24)
            };
            card.Controls.Add(opValue);
            var track = new TrackBar
            {
                Minimum = 40,
                Maximum = 95,
                Value = Prefs.Opacity,
                TickStyle = TickStyle.None,
                BackColor = Color.White,
                Bounds = R(10, 196, 400, 40)
            };
            track.ValueChanged += (s, e) =>
            {
                Prefs.Opacity = track.Value;
                opValue.Text = track.Value + "%";
            };
            card.Controls.Add(track);
            card.Controls.Add(Divider(244));

            card.Controls.Add(Heading(en ? "Language" : "語言", 262, fontName));
            btnZh = Option("中文", R(246, 256, 76, 36), "Microsoft JhengHei UI");
            btnEn = Option("English", R(328, 256, 76, 36), "Segoe UI");
            btnZh.Click += (s, e) => SetLanguage(false);
            btnEn.Click += (s, e) => SetLanguage(true);
            card.Controls.Add(btnZh);
            card.Controls.Add(btnEn);
            Controls.Add(card);

            // ----- footnote -----
            Controls.Add(new Label
            {
                Text = en
                    ? "Screen off for 3+ min resets the timer" + nl + "Closing this window keeps Eye Break running in the tray"
                    : "螢幕關閉超過 3 分鐘，計時自動歸零" + nl + "關閉這個視窗後，會繼續在右下角系統匣運作",
                ForeColor = MUTED,
                Font = new Font(fontName, 9f),
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = R(20, 460, 420, 52)
            });

            StyleOptions();
            RefreshStatus();
            ResumeLayout(false);
        }

        Label Heading(string text, int y, string fontName) => new Label
        {
            Text = text,
            ForeColor = TEXT,
            Font = new Font(fontName, 10.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(S(16), S(y))
        };

        Panel Divider(int y) => new Panel { Bounds = new Rectangle(S(16), S(y), S(388), Math.Max(1, S(1))), BackColor = DIVIDER };

        Button Option(string text, Rectangle bounds, string fontName)
        {
            var b = new Button
            {
                Text = text,
                Bounds = bounds,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(fontName, 10f),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        void ApplyStyle(Button b, bool selected)
        {
            b.BackColor = selected ? PALE : Color.White;
            b.ForeColor = selected ? DEEP : TEXT;
            b.FlatAppearance.BorderColor = selected ? BURNT : BORDER;
            b.Font = new Font(b.Font.FontFamily, 10f, selected ? FontStyle.Bold : FontStyle.Regular);
        }

        void StyleOptions()
        {
            int interval = Prefs.Interval;
            ApplyStyle(btn30, interval == 30);
            ApplyStyle(btn60, interval == 60);
            ApplyStyle(btnZh, !en);
            ApplyStyle(btnEn, en);
        }

        void SetLanguage(bool english)
        {
            if (english == en) return;
            Prefs.English = english;
            app.BuildMenu();
            Build();
        }

        internal void RefreshStatus()
        {
            if (countdown == null || countdown.IsDisposed) return;
            if (!Prefs.Enabled)
            {
                countdown.Text = "--:--";
                used.Text = en ? "Reminders are off" : "提醒已關閉";
                return;
            }
            long u = app.UsedMs;
            long left = Math.Max(0, Prefs.Interval * 60000L - u);
            long sec = (left + 999) / 1000;
            countdown.Text = string.Format("{0:00}:{1:00}", sec / 60, sec % 60);
            long min = u / 60000;
            used.Text = en ? "Screen time so far: " + min + " min" : "已連續使用螢幕 " + min + " 分鐘";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!forceClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        internal void ForceClose()
        {
            forceClose = true;
            Close();
        }
    }
}
