// Who made Blink, and which release this is. Contact details left empty are not shown.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Blink")]
[assembly: AssemblyProduct("Blink")]
[assembly: AssemblyDescription("20-20-20 eye break reminder")]
[assembly: AssemblyCopyright("Copyright 2026 Incredible Empire")]
[assembly: AssemblyCompany("Incredible Empire")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]

namespace Blink
{
    static class About
    {
        const string Developer = "Tata I Fombang (TI)";
        const string WhatsApp = "237679906588";   // digits only, with country code
        const string Email = "tifombang@gmail.com";
        const string GitHub = "https://github.com/tataisaac";
        const string MoMo = "679906588";   // MTN Mobile Money, for donations
        const string Released = "December 2026";
        const string LicensePage = "https://github.com/tataisaac/Blink/blob/main/LICENSE";
        const string HelpPage = "https://github.com/tataisaac/Blink#readme";

        public static void Attach(Window window)
        {
            var panel = (FrameworkElement)window.FindName("AboutPanel");
            var main = (FrameworkElement)window.FindName("Main");

            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("Blink.ico"))
            {
                var frames = BitmapDecoder.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
                ((Image)window.FindName("Logo")).Source = frames.OrderByDescending(f => f.PixelWidth).First();
            }

            var version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            ((TextBlock)window.FindName("Version")).Text = "Version " + version + "  ·  " + Released;

            var developer = (TextBlock)window.FindName("Developer");
            developer.Text = "Developed by " + Developer;
            developer.Visibility = Developer.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            Contact(window, "WhatsApp", WhatsApp, "https://wa.me/" + WhatsApp);
            Contact(window, "Email", Email, "mailto:" + Email + "?subject=Blink%20" + version);
            Contact(window, "GitHub", GitHub, GitHub);

            using (var logo = Assembly.GetExecutingAssembly().GetManifestResourceStream("momo.png"))
            {
                if (logo != null)
                {
                    ((Image)window.FindName("MoMoIcon")).Source = BitmapFrame.Create(logo, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    ((FrameworkElement)window.FindName("MoMoBadge")).Visibility = Visibility.Collapsed;
                }
            }

            var donate = (Button)window.FindName("Donate");
            var card = (FrameworkElement)window.FindName("MoMoCard");
            var copy = (Button)window.FindName("CopyMoMo");
            ((TextBlock)window.FindName("MoMoNumber")).Text = System.Text.RegularExpressions.Regex.Replace(MoMo, "(...)(?=.)", "$1 ");
            donate.Visibility = MoMo.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            donate.Click += delegate
            {
                card.Visibility = card.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                copy.Content = "Copy number";
            };
            copy.Click += delegate
            {
                try { Clipboard.SetText(MoMo); copy.Content = "Copied. Thank you!"; }
                catch (System.Runtime.InteropServices.ExternalException) { copy.Content = "Clipboard is busy, try again"; }
            };

            Link(window, "LicenseLink", LicensePage);
            Link(window, "HelpLink", HelpPage);

            ((Button)window.FindName("AboutButton")).Click += delegate
            {
                main.Visibility = Visibility.Hidden;
                panel.Visibility = Visibility.Visible;
                panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            };
            ((Button)window.FindName("Back")).Click += delegate { panel.Visibility = Visibility.Collapsed; };
            panel.IsVisibleChanged += delegate { if (panel.Visibility != Visibility.Visible) main.Visibility = Visibility.Visible; };
        }

        // A small text link that opens a web page, underlined while the mouse is over it.
        static void Link(Window window, string name, string address)
        {
            var text = (TextBlock)window.FindName(name);
            text.ToolTip = address;
            text.MouseEnter += delegate { text.TextDecorations = TextDecorations.Underline; };
            text.MouseLeave += delegate { text.TextDecorations = null; };
            text.MouseLeftButtonUp += delegate
            {
                try { Process.Start(address); }
                catch (System.ComponentModel.Win32Exception) { Clipboard.SetText(address); MessageBox.Show(window, address + "\n\nCopied to the clipboard.", "Blink"); }
            };
        }

        static void Contact(Window window, string name, string value, string address)
        {
            var button = (Button)window.FindName(name);
            if (value.Length == 0) { button.Visibility = Visibility.Collapsed; return; }
            button.ToolTip = value;
            button.Click += delegate
            {
                try { Process.Start(address); }
                catch (System.ComponentModel.Win32Exception)
                {
                    // No app for this kind of link: give the address instead.
                    Clipboard.SetText(value);
                    MessageBox.Show(window, value + "\n\nCopied to the clipboard.", "Blink");
                }
            };
        }
    }
}
