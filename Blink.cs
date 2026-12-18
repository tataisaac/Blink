// Blink: 20-20-20 eye break reminder that lives in the system tray.
// Built with the C# 5 compiler that ships with Windows (see build.ps1).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Blink
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int width, int height, uint flags);

        // Each monitor keeps its own scaling, so a break covers every screen exactly
        // even when a laptop (150%) and an external monitor (100%) differ.
        public static void SetPerMonitorDpiAware()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }   // per-monitor v2 (Windows 10 1703+)
            catch (EntryPointNotFoundException) { }
            SetProcessDPIAware();
        }

        // Puts a window at exact screen pixels, above everything, without activating it.
        public static void PlaceTopmost(IntPtr window, Rectangle bounds)
        {
            SetWindowPos(window, new IntPtr(-1), bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0010 /* NOACTIVATE */);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern IntPtr LoadImage(IntPtr module, IntPtr name, uint type, int width, int height, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        public static void BringToFront(string title)
        {
            var window = FindWindow(null, title);
            if (window == IntPtr.Zero) return;
            ShowWindow(window, 9);   // restore
            SetForegroundWindow(window);
        }

        public static int IdleSeconds()
        {
            var info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(info);
            if (!GetLastInputInfo(ref info)) return 0;
            return (int)(unchecked((uint)Environment.TickCount - info.dwTime) / 1000);
        }

        // Full-screen app, full-screen game or presentation mode.
        public static bool IsFullScreen()
        {
            int state;
            if (SHQueryUserNotificationState(out state) != 0) return false;
            return state == 2 || state == 3 || state == 4;
        }
    }

    // Saved choices, shared by the tray app and the settings window.
    static class Config
    {
        const string SettingsKey = @"Software\Blink";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static int WorkMinutes { get { return Get("WorkMinutes", 20, 1, 240); } set { Set("WorkMinutes", value); } }
        public static int BreakSeconds { get { return Get("BreakSeconds", 20, 5, 600); } set { Set("BreakSeconds", value); } }
        public static int SnoozeMinutes { get { return Get("SnoozeMinutes", 5, 1, 60); } set { Set("SnoozeMinutes", value); } }
        public static bool Chime { get { return Get("Chime", 1, 0, 1) == 1; } set { Set("Chime", value ? 1 : 0); } }
        public static bool StartSound { get { return Get("StartSound", 0, 0, 1) == 1; } set { Set("StartSound", value ? 1 : 0); } }
        // Quiet hours: Blink stays silent between two times of day, kept as half-hour slots (0-47).
        public static bool QuietOn { get { return Get("QuietOn", 0, 0, 1) == 1; } set { Set("QuietOn", value ? 1 : 0); } }
        public static int QuietFrom { get { return Get("QuietFrom", 44, 0, 47); } set { Set("QuietFrom", value); } }   // 22:00
        public static int QuietTo { get { return Get("QuietTo", 14, 0, 47); } set { Set("QuietTo", value); } }         // 07:00

        public static string SlotText(int slot) { return (slot / 2).ToString("00") + ":" + (slot % 2 == 0 ? "00" : "30"); }

        public static bool InQuietHours(DateTime now)
        {
            if (!QuietOn) return false;
            int slot = now.Hour * 2 + (now.Minute >= 30 ? 1 : 0), from = QuietFrom, to = QuietTo;
            if (from == to) return false;
            return from < to ? slot >= from && slot < to : slot >= from || slot < to;
        }

        public static bool CheckUpdates { get { return Get("CheckUpdates", 1, 0, 1) == 1; } set { Set("CheckUpdates", value ? 1 : 0); } }

        // Breaks finished today. The day is stored with the count, so it starts again at midnight.
        public static int BreaksToday
        {
            get { return Get("StatsDay", 0, 0, int.MaxValue) == Today() ? Get("BreaksToday", 0, 0, 100000) : 0; }
        }

        public static void AddBreak()
        {
            int count = BreaksToday + 1;
            Set("StatsDay", Today());
            Set("BreaksToday", count);
        }

        static int Today() { var d = DateTime.Now; return d.Year * 10000 + d.Month * 100 + d.Day; }

        // The newest version the update check has seen, e.g. "1.0.2"; null unless it is newer than this one.
        public static string NewerVersion
        {
            get
            {
                string latest = GetText("LatestVersion");
                Version found;
                if (latest == null || !Version.TryParse(latest, out found)) return null;
                return found > typeof(Config).Assembly.GetName().Version ? latest : null;
            }
        }

        public static void SetLatestVersion(string version) { SetText("LatestVersion", version); }
        public static string NotifiedVersion { get { return GetText("NotifiedVersion"); } set { SetText("NotifiedVersion", value); } }

        public static bool WaitFullScreen { get { return Get("WaitFullScreen", 1, 0, 1) == 1; } set { Set("WaitFullScreen", value ? 1 : 0); } }

        public static bool StartsWithWindows
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue("Blink") != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("Blink", "\"" + Application.ExecutablePath + "\" --background");
                    else key.DeleteValue("Blink", false);
                }
            }
        }

        static int Get(string name, int fallback, int min, int max)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
            {
                object value = key == null ? null : key.GetValue(name);
                return value is int ? Math.Max(min, Math.Min(max, (int)value)) : fallback;
            }
        }

        static string GetText(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                return key == null ? null : key.GetValue(name) as string;
        }

        static void SetText(string name, string value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                key.SetValue(name, value ?? "");
        }

        static void Set(string name, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                key.SetValue(name, value);
        }
    }

    // Once a day Blink asks GitHub for the newest release. It sends nothing about you
    // and only reads the public release page of the project.
    static class Updates
    {
        public const string ReleasesPage = "https://github.com/tataisaac/Blink/releases/latest";
        const string Api = "https://api.github.com/repos/tataisaac/Blink/releases/latest";
        static volatile string found;

        public static void Check()
        {
            var worker = new Thread(delegate()
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2
                    using (var web = new WebClient())
                    {
                        web.Headers["User-Agent"] = "Blink-update-check";
                        var match = Regex.Match(web.DownloadString(Api), "\"tag_name\"\\s*:\\s*\"v?([0-9]+(?:\\.[0-9]+){1,3})\"");
                        if (match.Success) found = match.Groups[1].Value;
                    }
                }
                catch { }   // offline or blocked: try again tomorrow
            });
            worker.IsBackground = true;
            worker.Start();
        }

        // The version the last check found, once; null while there is nothing new to report.
        public static string Take() { var v = found; found = null; return v; }
    }

    // How the settings window talks to the tray app: commands go one way, the countdown the other.
    static class Link
    {
        public const string BreakCommand = "Blink.Break";
        public const string PauseCommand = "Blink.Pause";
        const string StatusName = "Blink.Status";

        public static EventWaitHandle Command(string name) { return new EventWaitHandle(false, EventResetMode.AutoReset, name); }

        public static void Send(string name) { using (var e = Command(name)) e.Set(); }

        public static MemoryMappedFile CreateStatus() { return MemoryMappedFile.CreateOrOpen(StatusName, 16); }

        public static void WriteStatus(MemoryMappedFile file, int left, int total, bool paused, bool quiet)
        {
            using (var view = file.CreateViewAccessor())
            {
                view.Write(0, left);
                view.Write(4, total);
                view.Write(8, paused ? 1 : 0);
                view.Write(12, quiet ? 1 : 0);
            }
        }

        public static bool ReadStatus(out int left, out int total, out bool paused, out bool quiet)
        {
            left = total = 0;
            paused = quiet = false;
            try
            {
                using (var file = MemoryMappedFile.OpenExisting(StatusName))
                using (var view = file.CreateViewAccessor())
                {
                    left = view.ReadInt32(0);
                    total = view.ReadInt32(4);
                    paused = view.ReadInt32(8) == 1;
                    quiet = view.ReadInt32(12) == 1;
                    return total > 0;
                }
            }
            catch (FileNotFoundException) { return false; }
        }
    }

    class BreakForm : Form
    {
        public event Action Skip;
        public event Action Snooze;

        static readonly Color SkyTop = Color.FromArgb(14, 30, 44);
        static readonly Color SkyBottom = Color.FromArgb(18, 52, 48);
        static readonly Color Accent = Color.FromArgb(128, 230, 184);
        static readonly Color Soft = Color.FromArgb(182, 205, 205);
        const float TargetOpacity = 0.97f;

        readonly string tip;
        readonly int seconds;
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer();
        RectangleF snoozeButton, skipButton;
        int hover;   // 0 none, 1 snooze, 2 skip
        int remaining;

        public BreakForm(Rectangle bounds, string tip, int seconds)
        {
            this.tip = tip;
            this.seconds = remaining = seconds;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Opacity = 0;

            // Runs only while a break is on screen: fades in and moves the ring.
            animation.Interval = 33;
            animation.Tick += delegate
            {
                if (Opacity < TargetOpacity) Opacity = Math.Min(TargetOpacity, clock.ElapsedMilliseconds / 500.0);
                Invalidate();
            };
            animation.Start();
        }

        // Never take keyboard focus, so typing cannot dismiss the break by accident.
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */;
                return p;
            }
        }

        public void SetRemaining(int value) { remaining = value; Invalidate(); }

        // Fades away in step with the falling sound, then cleans itself up.
        public void FadeOut()
        {
            animation.Stop();
            double start = Opacity;
            var since = System.Diagnostics.Stopwatch.StartNew();
            var fade = new System.Windows.Forms.Timer { Interval = 15 };
            fade.Tick += delegate
            {
                double t = since.ElapsedMilliseconds / 400.0;
                if (t < 1) { Opacity = start * (1 - t); return; }
                fade.Dispose();
                Dispose();
            };
            fade.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) animation.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            var all = ClientRectangle;
            using (var back = new LinearGradientBrush(all, SkyTop, SkyBottom, 90f))
                g.FillRectangle(back, all);

            float s = Math.Min(all.Width / 1280f, all.Height / 720f);
            float cx = all.Width / 2f, cy = all.Height / 2f;

            Label(g, "Rest your eyes", "Segoe UI Light", 52 * s, Color.White, cx, cy - 246 * s);
            Label(g, "Look at something 20 feet (6 m) away", "Segoe UI", 24 * s, Soft, cx, cy - 182 * s);

            var ring = new RectangleF(cx - 115 * s, cy - 118 * s, 230 * s, 230 * s);

            // A slow glow to breathe along with.
            float breath = (float)(0.5 - 0.5 * Math.Cos(clock.Elapsed.TotalSeconds * Math.PI / 4));
            var glow = ring;
            glow.Inflate((24 + 34 * breath) * s, (24 + 34 * breath) * s);
            using (var circle = new GraphicsPath())
            {
                circle.AddEllipse(glow);
                using (var light = new PathGradientBrush(circle))
                {
                    light.CenterColor = Color.FromArgb(70, Accent);
                    light.SurroundColors = new[] { Color.FromArgb(0, Accent) };
                    g.FillPath(light, circle);
                }
            }
            float left = Math.Max(0f, 1f - (float)(clock.Elapsed.TotalSeconds / seconds));
            using (var track = new Pen(Color.FromArgb(32, 255, 255, 255), 10 * s))
                g.DrawEllipse(track, ring);
            using (var arc = new Pen(Accent, 10 * s))
            {
                arc.StartCap = arc.EndCap = LineCap.Round;
                if (left > 0) g.DrawArc(arc, ring, -90, 360 * left);
            }
            Label(g, remaining.ToString(), "Segoe UI Light", 88 * s, Color.White, cx, cy - 10 * s);
            Label(g, "seconds", "Segoe UI", 17 * s, Soft, cx, cy + 56 * s);

            Label(g, tip, "Segoe UI", 20 * s, Accent, cx, cy + 165 * s);

            snoozeButton = new RectangleF(cx - 190 * s, cy + 220 * s, 180 * s, 48 * s);
            skipButton = new RectangleF(cx + 10 * s, cy + 220 * s, 180 * s, 48 * s);
            Button(g, snoozeButton, "Snooze " + Config.SnoozeMinutes + " min", hover == 1, s);
            Button(g, skipButton, "Skip", hover == 2, s);
        }

        static void Label(Graphics g, string text, string family, float px, Color color, float x, float y)
        {
            using (var font = new Font(family, px, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(text, font, brush, x, y, format);
        }

        static void Button(Graphics g, RectangleF r, string text, bool hot, float s)
        {
            using (var pill = new GraphicsPath())
            {
                pill.AddArc(r.X, r.Y, r.Height, r.Height, 90, 180);
                pill.AddArc(r.Right - r.Height, r.Y, r.Height, r.Height, 270, 180);
                pill.CloseFigure();
                using (var fill = new SolidBrush(Color.FromArgb(hot ? 55 : 18, 255, 255, 255)))
                    g.FillPath(fill, pill);
                using (var edge = new Pen(Color.FromArgb(hot ? 160 : 70, 255, 255, 255), 1))
                    g.DrawPath(edge, pill);
            }
            Label(g, text, "Segoe UI", 18 * s, Color.White, r.X + r.Width / 2, r.Y + r.Height / 2);
        }

        int HitTest(Point p)
        {
            if (snoozeButton.Contains(p)) return 1;
            return skipButton.Contains(p) ? 2 : 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            hover = HitTest(e.Location);
            Cursor = hover == 0 ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTest(e.Location);
            if (hit == 1 && Snooze != null) Snooze();
            if (hit == 2 && Skip != null) Skip();
        }
    }

    // Dark, flat tray menu with rounded corners on Windows 11.
    class ModernMenu : ToolStripProfessionalRenderer
    {
        static readonly Color Back = Color.FromArgb(24, 34, 42);
        static readonly Color Hover = Color.FromArgb(38, 56, 64);
        static readonly Color Line = Color.FromArgb(52, 68, 78);
        static readonly Color Ink = Color.FromArgb(236, 242, 242);
        static readonly Color Muted = Color.FromArgb(128, 230, 184);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        public static void Apply(ContextMenuStrip menu)
        {
            menu.Renderer = new ModernMenu();
            menu.Font = new Font("Segoe UI", 10);
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            menu.Padding = new Padding(4, 6, 4, 6);
            foreach (ToolStripItem item in menu.Items)
                if (!(item is ToolStripSeparator)) item.Padding = new Padding(0, 5, 12, 5);
            menu.HandleCreated += delegate
            {
                int round = 2;   // DWMWA_WINDOW_CORNER_PREFERENCE = round
                DwmSetWindowAttribute(menu.Handle, 33, ref round, 4);
            };
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Back); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using (var brush = new SolidBrush(Hover))
                e.Graphics.FillRectangle(brush, 2, 0, e.Item.Width - 4, e.Item.Height);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // The only disabled item is the status line, shown in the accent colour.
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle,
                e.Item.Enabled ? Ink : Muted, e.TextFormat);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            var r = e.ImageRectangle;
            float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, u = r.Height / 16f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Muted, 2 * u))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new[] { new PointF(x - 5 * u, y), new PointF(x - u, y + 4 * u), new PointF(x + 6 * u, y - 4 * u) });
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Line))
                e.Graphics.DrawLine(pen, 12, e.Item.Height / 2, e.Item.Width - 12, e.Item.Height / 2);
        }
    }

    class App : ApplicationContext
    {
        const int AwaySeconds = 5 * 60;   // this long without input counts as a rest

        static readonly string[] Tips =
        {
            "Blink slowly 10 times to re-wet your eyes.",
            "Let your eyes settle on the farthest thing you can see.",
            "Close your eyes gently for a few seconds, then look far away.",
            "Relax your shoulders and jaw while you look into the distance."
        };

        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer commands = new System.Windows.Forms.Timer();
        readonly EventWaitHandle breakCommand = Link.Command(Link.BreakCommand);
        readonly EventWaitHandle pauseCommand = Link.Command(Link.PauseCommand);
        readonly MemoryMappedFile status = Link.CreateStatus();
        readonly List<BreakForm> forms = new List<BreakForm>();
        readonly int testInterval;   // seconds, from --interval; 0 uses the setting
        ToolStripMenuItem statusItem, pauseItem, soundItem, startSoundItem, fullScreenItem, startupItem, updateItem;
        int nextUpdateCheck = 45;   // seconds until the next update check
        const int NudgeAfter = 4;   // breaks skipped or snoozed in a row before a gentle reminder
        int ignored;                // breaks skipped or snoozed in a row
        string balloonKind;         // what the last tray notification was about: "update" or "nudge"

        int interval;        // seconds of screen time between breaks
        int worked;          // seconds of screen time since the last break
        int sinceStretch;    // screen time since the last "stand up" tip
        int remaining;       // seconds left in the current break
        int breaks;
        DateTime pausedUntil = DateTime.MinValue;
        DateTime lastTick = DateTime.UtcNow;

        public App(int testIntervalSeconds)
        {
            testInterval = testIntervalSeconds;
            interval = Interval();
            BuildMenu();
            tray.Icon = MakeIcon();
            tray.Visible = true;
            tray.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) Program.Launch("--settings");
            };
            tray.BalloonTipClicked += delegate { if (balloonKind == "update") Process.Start(Updates.ReleasesPage); };
            timer.Interval = 1000;
            timer.Tick += delegate { Tick(); };
            timer.Start();
            commands.Interval = 200;
            commands.Tick += delegate
            {
                if (breakCommand.WaitOne(0)) StartBreak();
                if (pauseCommand.WaitOne(0)) TogglePause();
            };
            commands.Start();
            UpdateStatus();
        }

        int Interval() { return testInterval > 0 ? testInterval : Config.WorkMinutes * 60; }

        void BuildMenu()
        {
            var menu = new ContextMenuStrip();
            statusItem = new ToolStripMenuItem("") { Enabled = false };
            pauseItem = new ToolStripMenuItem("Pause for 1 hour", null, delegate { TogglePause(); });
            soundItem = new ToolStripMenuItem("Sound when break ends");
            soundItem.Click += delegate { Config.Chime = !soundItem.Checked; soundItem.Checked = Config.Chime; };
            startSoundItem = new ToolStripMenuItem("Sound when break starts");
            startSoundItem.Click += delegate { Config.StartSound = !startSoundItem.Checked; startSoundItem.Checked = Config.StartSound; };
            fullScreenItem = new ToolStripMenuItem("Wait while an app is full screen");
            fullScreenItem.Click += delegate { Config.WaitFullScreen = !fullScreenItem.Checked; fullScreenItem.Checked = Config.WaitFullScreen; };
            startupItem = new ToolStripMenuItem("Start with Windows");
            startupItem.Click += delegate { Config.StartsWithWindows = !startupItem.Checked; startupItem.Checked = Config.StartsWithWindows; };

            updateItem = new ToolStripMenuItem("", null, delegate { Process.Start(Updates.ReleasesPage); }) { Visible = false };

            menu.Items.Add(statusItem);
            menu.Items.Add(updateItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Settings", null, delegate { Program.Launch("--settings"); });
            menu.Items.Add("Take a break now", null, delegate { StartBreak(); });
            menu.Items.Add(pauseItem);
            menu.Items.Add(startSoundItem);
            menu.Items.Add(soundItem);
            menu.Items.Add(fullScreenItem);
            menu.Items.Add(startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { CloseBreak(); tray.Visible = false; ExitThread(); });
            menu.Opening += delegate
            {
                ShowUpdate();
                soundItem.Checked = Config.Chime;
                startSoundItem.Checked = Config.StartSound;
                fullScreenItem.Checked = Config.WaitFullScreen;
                startupItem.Checked = Config.StartsWithWindows;
            };
            soundItem.Checked = Config.Chime;
            startSoundItem.Checked = Config.StartSound;
            fullScreenItem.Checked = Config.WaitFullScreen;
            startupItem.Checked = Config.StartsWithWindows;
            ModernMenu.Apply(menu);
            tray.ContextMenuStrip = menu;
        }

        void ShowUpdate()
        {
            string version = Config.NewerVersion;
            updateItem.Visible = version != null;
            if (version != null) updateItem.Text = "Update available: Blink " + version;
        }

        // The daily check, and the result of the last one.
        void CheckForUpdates()
        {
            if (Config.CheckUpdates && --nextUpdateCheck <= 0)
            {
                nextUpdateCheck = 24 * 3600;
                Updates.Check();
            }

            string latest = Updates.Take();
            if (latest == null) return;
            Config.SetLatestVersion(latest);
            string version = Config.NewerVersion;
            if (version == null || version == Config.NotifiedVersion) return;
            Config.NotifiedVersion = version;
            balloonKind = "update";
            tray.ShowBalloonTip(10000, "Blink " + version + " is available", "Click here to download the update.", ToolTipIcon.Info);
        }

        static bool InQuiet() { return Config.InQuietHours(DateTime.Now); }

        bool IsPaused() { return DateTime.UtcNow < pausedUntil; }

        void TogglePause()
        {
            pausedUntil = IsPaused() ? DateTime.MinValue : DateTime.UtcNow.AddHours(1);
            worked = 0;
            CloseBreak();
            UpdateStatus();
        }

        void Tick()
        {
            var now = DateTime.UtcNow;
            double gap = (now - lastTick).TotalSeconds;
            lastTick = now;
            CheckForUpdates();

            // The computer slept: that was a rest.
            if (gap > AwaySeconds) { worked = 0; ignored = 0; CloseBreak(); }

            // A new work length starts a fresh countdown.
            if (interval != Interval()) { interval = Interval(); worked = 0; }

            if (forms.Count > 0)
            {
                if (--remaining <= 0)
                {
                    FinishBreak(true);
                }
                else foreach (var f in forms) f.SetRemaining(remaining);
            }
            else if (InQuiet()) worked = sinceStretch = 0;   // quiet hours: no countdown, no breaks
            else if (!IsPaused())
            {
                if (Native.IdleSeconds() >= AwaySeconds) worked = sinceStretch = ignored = 0;
                else if (worked < interval) { worked++; sinceStretch++; }

                if (worked >= interval && !(Config.WaitFullScreen && Native.IsFullScreen())) StartBreak();
            }
            UpdateStatus();
        }

        void StartBreak()
        {
            if (forms.Count > 0) return;
            worked = 0;
            remaining = Config.BreakSeconds;
            breaks++;

            // Once an hour, also ask to get up.
            string tip = Tips[breaks % Tips.Length];
            if (sinceStretch >= 3600)
            {
                tip = "An hour of screen time: stand up, stretch and drink some water.";
                sinceStretch = 0;
            }

            foreach (var screen in Screen.AllScreens)
            {
                var form = new BreakForm(screen.Bounds, tip, remaining);
                form.Skip += delegate { FinishBreak(false); };
                form.Snooze += delegate { FinishBreak(false); worked = Math.Max(0, interval - Config.SnoozeMinutes * 60); UpdateStatus(); };
                forms.Add(form);
                form.Show();
                Native.PlaceTopmost(form.Handle, screen.Bounds);   // after Show: Windows may have rescaled it on the first move
            }
            if (Config.StartSound) Sounds.Appear();
        }

        // The break is over (time up, skipped or snoozed): fade out with a sound.
        void FinishBreak(bool completed)
        {
            if (forms.Count == 0) return;
            if (completed) { Config.AddBreak(); ignored = 0; }
            else if (++ignored >= NudgeAfter)
            {
                int skipped = ignored;
                ignored = 0;
                balloonKind = "nudge";
                tray.ShowBalloonTip(10000, "Your eyes could use a rest", "You have skipped " + skipped + " breaks in a row. Even 20 seconds of looking far away helps.", ToolTipIcon.None);
            }
            foreach (var f in forms) f.FadeOut();
            forms.Clear();
            if (Config.Chime) Sounds.Leave();
        }

        void CloseBreak()
        {
            foreach (var f in forms.ToArray()) { f.Hide(); BeginDispose(f); }
            forms.Clear();
        }

        // Dispose after the current click handler has returned.
        static void BeginDispose(Form f)
        {
            if (f.IsHandleCreated) f.BeginInvoke((MethodInvoker)f.Dispose);
            else f.Dispose();
        }

        void UpdateStatus()
        {
            int left = Math.Max(0, interval - worked);
            bool quiet = InQuiet() && !IsPaused();
            string text = IsPaused()
                ? "Paused until " + pausedUntil.ToLocalTime().ToString("t")
                : quiet ? "Quiet hours until " + Config.SlotText(Config.QuietTo)
                : "Next break in " + Describe(left);
            statusItem.Text = text;
            pauseItem.Text = IsPaused() ? "Resume" : "Pause for 1 hour";
            tray.Text = "Blink - " + text;
            Link.WriteStatus(status, left, interval, IsPaused(), quiet);
        }

        static string Describe(int seconds)
        {
            return seconds >= 60 ? ((seconds + 59) / 60) + " min" : Math.Max(0, seconds) + " sec";
        }

        // The icon built into the exe, at the size the tray wants.
        static Icon MakeIcon()
        {
            var size = SystemInformation.SmallIconSize;
            IntPtr icon = Native.LoadImage(Native.GetModuleHandle(null), new IntPtr(32512), 1, size.Width, size.Height, 0);
            return icon == IntPtr.Zero ? SystemIcons.Application : Icon.FromHandle(icon);
        }
    }

    static class Program
    {
        // Opening Blink.exe starts the tray app if needed and shows the settings window.
        // Options: --background (tray only, used at sign-in), --settings, --install,
        // --uninstall, --interval <seconds>, --preview <file.png>, --preview-settings <file.png>
        [STAThread]
        static void Main(string[] args)
        {
            // Only the tray process draws the break screens on several monitors. The settings
            // window (WPF) keeps the simpler system-wide scaling.
            bool tray = false;
            foreach (var a in args) if (a == "--background" || a == "--install" || a == "--interval") tray = true;
            if (tray) Native.SetPerMonitorDpiAware(); else Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool background = false, settings = false;
            int interval = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--background") background = true;
                else if (args[i] == "--settings") settings = true;
                else if (args[i] == "--install") { Config.StartsWithWindows = true; background = true; }
                else if (args[i] == "--uninstall") { Config.StartsWithWindows = false; return; }
                else if (args[i] == "--interval" && i + 1 < args.Length) { int.TryParse(args[++i], out interval); background = true; }
                else if (args[i] == "--preview" && i + 1 < args.Length) { Preview(args[++i]); return; }
                else if (args[i] == "--preview-settings" && i + 1 < args.Length) { SettingsWindow.Preview(args[++i]); return; }
            }

            if (background) { RunTray(interval); return; }
            if (!settings && !TrayIsRunning()) Launch("--background");
            SettingsWindow.Show();
        }

        static void RunTray(int interval)
        {
            bool first;
            using (var mutex = new Mutex(true, "Blink.SingleInstance", out first))
            {
                if (!first) return;
                Application.Run(new App(interval > 0 ? Math.Max(5, interval) : 0));
            }
        }

        static bool TrayIsRunning()
        {
            Mutex mutex;
            if (!Mutex.TryOpenExisting("Blink.SingleInstance", out mutex)) return false;
            mutex.Dispose();
            return true;
        }

        public static void Launch(string argument)
        {
            System.Diagnostics.Process.Start(Application.ExecutablePath, argument);
        }

        // Draws the break screen to an image, to check the layout.
        static void Preview(string path)
        {
            using (var form = new BreakForm(new Rectangle(-4000, 0, 1280, 720), "Let your eyes settle on the farthest thing you can see.", 20))
            using (var bmp = new Bitmap(1280, 720))
            {
                form.Show();
                Thread.Sleep(3000);
                form.DrawToBitmap(bmp, new Rectangle(0, 0, 1280, 720));
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
