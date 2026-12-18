// The settings window. It runs as its own short-lived process, so the tray app
// stays small and the window's memory is freed as soon as it is closed.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Blink
{
    static class SettingsWindow
    {
        public static void Show()
        {
            bool first;
            using (var mutex = new Mutex(true, "Blink.Settings", out first))
            {
                if (!first) { Native.BringToFront("Blink"); return; }
                var window = Create();
                window.ShowDialog();
            }
        }

        // Draws the window to an image, to check the layout.
        public static void Preview(string path)
        {
            var window = Create();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -4000;
            window.ShowActivated = false;
            window.Show();
            var frame = new DispatcherFrame();
            var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            wait.Tick += delegate { wait.Stop(); frame.Continue = false; };
            wait.Start();
            Dispatcher.PushFrame(frame);

            var content = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(path)) png.Save(file);
            window.Close();
        }

        public static Window Create()
        {
            // Drawing on the CPU uses far less memory than a GPU surface for a window this small.
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            Window window;
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Settings.xaml"))
                window = (Window)XamlReader.Load(xaml);

            // Open on the screen the mouse is on, sized to fit it. Screen sizes come in
            // pixels; the window is measured in units that follow the display scaling.
            var area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
            double scale;
            using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96;
            var place = Place(new Rect(area.X / scale, area.Y / scale, area.Width / scale, area.Height / scale));
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = place.X;
            window.Top = place.Y;
            window.Width = place.Width;
            window.Height = place.Height;

            var work = Bind(window, "Work", "WorkValue", Config.WorkMinutes, " min", delegate(int v) { Config.WorkMinutes = v; });
            Bind(window, "Rest", "RestValue", Config.BreakSeconds, " sec", delegate(int v) { Config.BreakSeconds = v; });
            Bind(window, "Snooze", "SnoozeValue", Config.SnoozeMinutes, " min", delegate(int v) { Config.SnoozeMinutes = v; });
            Toggle(window, "StartSound", Config.StartSound, delegate(bool on) { Config.StartSound = on; });
            Toggle(window, "Chime", Config.Chime, delegate(bool on) { Config.Chime = on; });
            Toggle(window, "FullScreen", Config.WaitFullScreen, delegate(bool on) { Config.WaitFullScreen = on; });
            Toggle(window, "Startup", Config.StartsWithWindows, delegate(bool on) { Config.StartsWithWindows = on; });
            Toggle(window, "Updates", Config.CheckUpdates, delegate(bool on) { Config.CheckUpdates = on; });

            // A newer version, found by the tray app's daily check, replaces the note at the bottom.
            string newer = Config.NewerVersion;
            if (newer != null)
            {
                var banner = Find<Button>(window, "UpdateBanner");
                banner.Content = "Blink " + newer + " is available. Download";
                banner.Visibility = Visibility.Visible;
                Find<TextBlock>(window, "TrayNote").Visibility = Visibility.Collapsed;
                banner.Click += delegate { System.Diagnostics.Process.Start(Updates.ReleasesPage); };
            }

            Find<Button>(window, "CloseButton").Click += delegate { window.Close(); };
            Find<Button>(window, "Minimize").Click += delegate { window.WindowState = WindowState.Minimized; };
            Find<Button>(window, "Pause").Click += delegate { Link.Send(Link.PauseCommand); };
            Find<Button>(window, "BreakNow").Click += delegate { window.Close(); Link.Send(Link.BreakCommand); };
            Find<Grid>(window, "Header").MouseLeftButtonDown += delegate { window.DragMove(); };
            window.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key != Key.Escape) return;
                var about = (FrameworkElement)window.FindName("AboutPanel");
                var quiet = (FrameworkElement)window.FindName("QuietPanel");
                if (about.Visibility == Visibility.Visible) about.Visibility = Visibility.Collapsed;
                else if (quiet.Visibility == Visibility.Visible) quiet.Visibility = Visibility.Collapsed;
                else window.Close();
            };
            About.Attach(window);
            Find<Image>(window, "HeaderLogo").Source = Find<Image>(window, "Logo").Source;
            Find<TextBlock>(window, "VersionTag").Text = "v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            QuietHours(window);

            // Live countdown, taken from the tray app.
            var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            clock.Tick += delegate { ShowStatus(window, work); };
            window.Closed += delegate { clock.Stop(); };
            window.Loaded += delegate
            {
                ShowStatus(window, work);
                clock.Start();
                Animate(window);
            };
            return window;
        }

        // The quiet hours page: opened from the row in the settings list.
        static void QuietHours(Window window)
        {
            var panel = (FrameworkElement)window.FindName("QuietPanel");
            var main = (FrameworkElement)window.FindName("Main");
            var times = (FrameworkElement)window.FindName("QuietTimes");
            var summary = Find<TextBlock>(window, "QuietSummary");
            Action refresh = delegate
            {
                summary.Text = (Config.QuietOn ? Config.SlotText(Config.QuietFrom) + " - " + Config.SlotText(Config.QuietTo) : "Off") + "  \u203A";
                times.IsEnabled = Config.QuietOn;
                times.Opacity = Config.QuietOn ? 1 : 0.4;
            };

            Toggle(window, "QuietOn", Config.QuietOn, delegate(bool on) { Config.QuietOn = on; refresh(); });
            Slot(window, "QuietFrom", "QuietFromValue", Config.QuietFrom, delegate(int v) { Config.QuietFrom = v; refresh(); });
            Slot(window, "QuietTo", "QuietToValue", Config.QuietTo, delegate(int v) { Config.QuietTo = v; refresh(); });
            refresh();

            ((FrameworkElement)window.FindName("QuietRow")).MouseLeftButtonUp += delegate
            {
                main.Visibility = Visibility.Hidden;
                panel.Visibility = Visibility.Visible;
                panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            };
            ((Button)window.FindName("QuietBack")).Click += delegate { panel.Visibility = Visibility.Collapsed; };
            panel.IsVisibleChanged += delegate { if (panel.Visibility != Visibility.Visible) main.Visibility = Visibility.Visible; };
        }

        // A slider over the half-hours of a day, shown as a time such as 22:30.
        static void Slot(Window window, string name, string label, int value, Action<int> save)
        {
            var slider = Find<Slider>(window, name);
            var text = Find<TextBlock>(window, label);
            slider.Value = value;
            text.Text = Config.SlotText(value);
            slider.ValueChanged += delegate
            {
                text.Text = Config.SlotText((int)slider.Value);
                save((int)slider.Value);
            };
        }

        // Full size where it fits, otherwise shrunk to the screen's height or width; centred.
        public static Rect Place(Rect area)
        {
            double fit = Math.Min(1.0, Math.Min((area.Width - 16) / 460, (area.Height - 16) / 872));
            double width = 460 * fit, height = 872 * fit;
            return new Rect(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
        }

        static T Find<T>(Window window, string name) where T : class { return window.FindName(name) as T; }

        static Slider Bind(Window window, string name, string label, int value, string unit, Action<int> save)
        {
            var slider = Find<Slider>(window, name);
            var text = Find<TextBlock>(window, label);
            slider.Value = value;
            text.Text = (int)slider.Value + unit;
            slider.ValueChanged += delegate
            {
                text.Text = (int)slider.Value + unit;
                save((int)slider.Value);
            };
            return slider;
        }

        static void Toggle(Window window, string name, bool value, Action<bool> save)
        {
            var box = Find<CheckBox>(window, name);
            box.IsChecked = value;
            box.Checked += delegate { save(true); };
            box.Unchecked += delegate { save(false); };
        }

        static void ShowStatus(Window window, Slider work)
        {
            int left, total;
            bool paused, quiet;
            if (!Link.ReadStatus(out left, out total, out paused, out quiet)) { left = total = (int)work.Value * 60; paused = quiet = false; }

            Find<TextBlock>(window, "TimeText").Text = string.Format("{0}:{1:00}", left / 60, left % 60);
            Find<TextBlock>(window, "TimeLabel").Text = paused ? "paused" : quiet ? "quiet hours" : "until your next break";
            Find<Button>(window, "Pause").Content = paused ? "Resume" : "Pause 1 hour";
            int done = Config.BreaksToday;
            Find<TextBlock>(window, "BreaksText").Text = done == 0 ? "no breaks yet today" : done == 1 ? "1 break today" : done + " breaks today";

            // Dash lengths are measured in multiples of the stroke thickness.
            var ring = Find<Ellipse>(window, "Ring");
            double around = Math.PI * (ring.Width - ring.StrokeThickness) / ring.StrokeThickness;
            double share = total > 0 ? Math.Max(0.001, Math.Min(1, (double)left / total)) : 1;
            ring.StrokeDashArray = new DoubleCollection { around * share, around * 2 };
        }

        static void Animate(Window window)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var shell = Find<Border>(window, "Shell");
            var scale = Find<ScaleTransform>(window, "ShellScale");
            var entrance = TimeSpan.FromMilliseconds(420);
            shell.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, entrance) { EasingFunction = ease });
            Find<Grid>(window, "Shadow").BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, entrance) { EasingFunction = ease });
            var grow = new DoubleAnimation(0.94, 1, entrance) { EasingFunction = ease };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);

            // The ring "breathes", but only while the window has focus, to spare the processor.
            var halo = Find<ScaleTransform>(window, "HaloScale");
            EventHandler breathe = delegate
            {
                Loop(halo, ScaleTransform.ScaleXProperty, 0.96, 1.07, 3.5);
                Loop(halo, ScaleTransform.ScaleYProperty, 0.96, 1.07, 3.5);
            };
            window.Activated += breathe;
            window.Deactivated += delegate
            {
                halo.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                halo.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            };
            if (window.IsActive) breathe(window, EventArgs.Empty);
        }

        static void Loop(Animatable target, DependencyProperty property, double from, double to, double seconds)
        {
            var animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
            {
                AutoReverse = true,
                RepeatBehavior = new RepeatBehavior(2),   // then rest
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(animation, 20);   // slow movement; saves CPU
            target.BeginAnimation(property, animation);
        }
    }
}
