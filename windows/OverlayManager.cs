using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EyeBreak
{
    /// <summary>Covers every screen for 30 seconds, then closes itself.</summary>
    sealed class OverlayManager
    {
        const double RestSeconds = 30.0;
        static readonly Color Brown = Color.FromArgb(34, 20, 10);

        readonly bool english;
        readonly double opacity;
        readonly Action done;
        readonly List<Form> forms = new List<Form>();
        readonly List<ContentForm> contents = new List<ContentForm>();
        readonly Timer timer = new Timer { Interval = 50 };
        DateTime start;
        bool closed;

        public OverlayManager(bool english, double opacity, Action done)
        {
            this.english = english;
            this.opacity = opacity;
            this.done = done;
        }

        public void Show()
        {
            FontFamily family = Fonts.ForOverlay(english);
            string title = english ? "Rest your eyes" : "讓眼睛休息一下";
            foreach (Screen screen in Screen.AllScreens)
            {
                var back = new BackdropForm(screen.Bounds, Brown, opacity);
                var content = new ContentForm(screen.Bounds, family, title, english);
                back.Show();
                content.Show(back);
                forms.Add(back);
                forms.Add(content);
                contents.Add(content);
            }
            start = DateTime.UtcNow;
            timer.Tick += (s, e) => Step();
            timer.Start();
        }

        void Step()
        {
            double elapsed = (DateTime.UtcNow - start).TotalSeconds;
            double left = RestSeconds - elapsed;
            if (left <= 0)
            {
                CloseAll();
                return;
            }
            foreach (var c in contents) c.SetProgress((float)(left / RestSeconds), (int)Math.Ceiling(left));
        }

        public void CloseAll()
        {
            if (closed) return;
            closed = true;
            timer.Stop();
            timer.Dispose();
            foreach (var f in forms)
            {
                if (f is BackdropForm b) b.AllowClose = true;
                if (f is ContentForm c) c.AllowClose = true;
            }
            foreach (var f in forms)
            {
                try { f.Close(); f.Dispose(); } catch { }
            }
            forms.Clear();
            contents.Clear();
            done?.Invoke();
        }

        /// <summary>The semi-transparent warm-brown layer that blocks clicks.</summary>
        sealed class BackdropForm : Form
        {
            public bool AllowClose;

            public BackdropForm(Rectangle bounds, Color color, double opacity)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                Bounds = bounds;
                BackColor = color;
                Opacity = opacity;
                Cursor = Cursors.Default;
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: keep out of Alt+Tab
                    return cp;
                }
            }

            protected override void OnFormClosing(FormClosingEventArgs e)
            {
                if (!AllowClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
                base.OnFormClosing(e);
            }
        }

        /// <summary>Fully opaque ring and text on a colour-keyed (see-through) window.</summary>
        sealed class ContentForm : Form
        {
            static readonly Color Key = Color.FromArgb(34, 20, 11);
            static readonly Color Track = Color.FromArgb(72, 56, 46);
            static readonly Color Accent = Color.FromArgb(232, 145, 74);

            public bool AllowClose;
            readonly FontFamily family;
            readonly string title;
            readonly bool english;
            float fraction = 1f;
            int seconds = 30;

            public ContentForm(Rectangle bounds, FontFamily family, string title, bool english)
            {
                this.family = family;
                this.title = title;
                this.english = english;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                Bounds = bounds;
                BackColor = Key;
                TransparencyKey = Key;
                DoubleBuffered = true;
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                    return cp;
                }
            }

            protected override bool ShowWithoutActivation => true;

            public void SetProgress(float f, int s)
            {
                fraction = f;
                seconds = s;
                Invalidate();
            }

            protected override void OnFormClosing(FormClosingEventArgs e)
            {
                if (!AllowClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
                base.OnFormClosing(e);
            }

            static FontStyle PickStyle(FontFamily f, bool preferBold)
            {
                if (preferBold && f.IsStyleAvailable(FontStyle.Bold)) return FontStyle.Bold;
                foreach (FontStyle s in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
                {
                    if (f.IsStyleAvailable(s)) return s;
                }
                return FontStyle.Regular;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                float scale = DeviceDpi / 96f;
                float size = 200 * scale;
                float pen = 8 * scale;
                float cx = ClientSize.Width / 2f;
                float cy = ClientSize.Height / 2f - 50 * scale;
                var ring = new RectangleF(cx - size / 2f, cy - size / 2f, size, size);
                ring.Inflate(-pen / 2f, -pen / 2f);

                using (var track = new Pen(Track, pen)) g.DrawEllipse(track, ring);
                if (fraction > 0)
                {
                    using (var arc = new Pen(Accent, pen) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(arc, ring, -90f, 360f * fraction);
                    }
                }

                FontStyle style = PickStyle(family, english);

                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var numFont = new Font(family, 76 * scale, style, GraphicsUnit.Pixel))
                {
                    g.DrawString(seconds.ToString(), numFont, Brushes.White, ring, sf);
                }

                var titleRect = new RectangleF(0, cy + size / 2f + 28 * scale, ClientSize.Width, 120 * scale);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                using (var titleFont = new Font(family, (english ? 64 : 68) * scale, style, GraphicsUnit.Pixel))
                {
                    g.DrawString(title, titleFont, Brushes.White, titleRect, sf);
                }
            }
        }
    }

    static class Fonts
    {
        static PrivateFontCollection collection;
        static IntPtr fontMemory = IntPtr.Zero;

        public static FontFamily ForOverlay(bool english)
        {
            if (english)
            {
                foreach (string name in new[] { "Ink Free", "Segoe Script", "Segoe Print" })
                {
                    try { return new FontFamily(name); } catch (ArgumentException) { }
                }
                return FontFamily.GenericSansSerif;
            }
            FontFamily zh = LoadChinese();
            if (zh != null) return zh;
            try { return new FontFamily("Microsoft JhengHei UI"); } catch (ArgumentException) { }
            return FontFamily.GenericSansSerif;
        }

        static FontFamily LoadChinese()
        {
            try
            {
                if (collection == null)
                {
                    using (Stream s = typeof(Fonts).Assembly.GetManifestResourceStream("EyeBreak.chenyu.ttf"))
                    {
                        if (s == null) return null;
                        var bytes = new byte[s.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int n = s.Read(bytes, read, bytes.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        fontMemory = Marshal.AllocCoTaskMem(bytes.Length);
                        Marshal.Copy(bytes, 0, fontMemory, bytes.Length);
                        collection = new PrivateFontCollection();
                        collection.AddMemoryFont(fontMemory, bytes.Length);
                    }
                }
                return collection.Families.Length > 0 ? collection.Families[0] : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
