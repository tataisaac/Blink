<div align="center">

<img src="docs/icon.png" alt="Blink" width="96" height="96">

# Blink

**Give your eyes a break.**

A light Windows tray app that reminds you to rest your eyes and reduce screen eye strain.
Every 20 minutes, look at something 20 feet (6 m) away for 20 seconds (the 20-20-20 rule).
Blink lives in your system tray and does the reminding, so you don't have to.

[![Release](https://img.shields.io/badge/release-v1.0.2-3ddc97)](../../releases/latest)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d4)](#requirements)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

<img src="docs/break.png" alt="Blink break screen" width="720">

</div>

## Features

- **Quiet and light.** Sits in the tray, a small native Windows app of about 130 KB. No runtime to install, no background services, no telemetry.
- **A calm break screen.** A soft full-screen overlay with a countdown ring tells you when to look away. Snooze or skip it at any time.
- **Smooth sounds.** A soft falling tone marks the end of a break. An optional tone marks the start. Both are generated in memory, so there are no audio files.
- **Sensible about your time.**
  - Away from the keyboard for 5 minutes (or asleep)? That counts as a rest and the countdown restarts.
  - Presenting or running a full-screen app? Blink waits until you are done (can be turned off).
- **Easy to change.** One settings window for work, break and snooze lengths, sounds, pause and starting with Windows.
- **Quiet hours.** Choose times, such as meals or late at night, when Blink stays silent.
- **A gentle nudge.** Skip or snooze four breaks in a row and Blink reminds you, once, that your eyes could use a rest.
- **Today's count.** The settings window shows how many breaks you have completed today.
- **Update notice.** Once a day Blink checks this project's public release page and tells you when a new version is out. It sends nothing about you, and you can turn it off in the settings.
- **Starts with Windows** and runs silently in the background.

## What is the 20-20-20 rule?

Every **20 minutes** of screen time, look at something **20 feet (6 m) away** for **20 seconds**. It is a common tip from eye care professionals for easing digital eye strain, such as tired, dry or uncomfortable eyes after long hours at a screen. See the [American Optometric Association's page on digital eye strain](https://www.aoa.org/healthy-eyes/eye-and-vision-conditions/computer-vision-syndrome).

Blink is a reminder to build this habit. It is not a medical device and does not give medical advice.

## Screenshots

<table>
  <tr>
    <td align="center"><img src="docs/settings.png" alt="Settings window" width="260"></td>
    <td align="center"><img src="docs/quiet.png" alt="Quiet hours page" width="260"></td>
    <td align="center"><img src="docs/about.png" alt="About page" width="260"></td>
  </tr>
  <tr>
    <td align="center"><sub>Settings</sub></td>
    <td align="center"><sub>Quiet hours</sub></td>
    <td align="center"><sub>About</sub></td>
  </tr>
</table>

## Install

1. Download **Blink-Setup-1.0.2.exe** from the [latest release](../../releases/latest).
2. Run it. Blink installs for your user account only and does not need administrator rights.
3. Leave **Start Blink automatically when Windows starts** ticked. Blink then runs in the tray after every restart.

> **Windows SmartScreen:** the installer is not yet code-signed, so Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**. You can inspect the source and build the installer yourself, as described below.

To remove Blink, uninstall it from **Settings > Apps**. This removes the program, the start-up entry and your saved settings.

### Requirements

Windows 10 or 11 (64-bit). Nothing else to install: Blink uses the .NET Framework that ships with Windows.

## Using Blink

| Action | How |
| --- | --- |
| Open the settings | Click the eye icon in the tray |
| Quick menu (pause, break now, sounds, exit) | Right-click the eye icon |
| Snooze or skip a break | Buttons on the break screen |
| Pause reminders | **Pause 1 hour** in the settings, or the tray menu |

A pause ends if Blink restarts. Settings are saved automatically.

## Build from source

You need Windows with the built-in .NET Framework compiler. No SDK is required.

```powershell
# Build Blink.exe
powershell -ExecutionPolicy Bypass -File build.ps1

# Build the installer (also needs Inno Setup 6)
powershell -ExecutionPolicy Bypass -File build-installer.ps1
```

The installer is written to `dist\Blink-Setup-1.0.2.exe`.

| File | Purpose |
| --- | --- |
| `Blink.cs` | Tray app, break screen and command line |
| `Settings.cs`, `Settings.xaml` | Settings and About window |
| `About.cs` | Version, developer details and links |
| `Sounds.cs` | Generated break sounds |
| `Blink.iss` | Installer script |
| `make-icon.ps1` | Draws the app icon |

Command line options for testing: `--background` (tray only), `--settings`, `--interval <seconds>`, `--preview <png>`.

## Support the developer

Blink is free. If it helps your eyes, you can say thanks with a MoMo donation: **Buy me a plate of Achu**. The button is on the About page, or send any amount by MTN Mobile Money to **679 906 588** (Isaac Fombang Tata).

## Author

Developed by **Tata I Fombang (TI)** at **Incredible Empire**, an IT brand for software development, cyber security and media production.

- GitHub: [@tataisaac](https://github.com/tataisaac)
- Email: [tifombang@gmail.com](mailto:tifombang@gmail.com)
- WhatsApp: [+237 679 906 588](https://wa.me/237679906588)

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Incredible Empire.

MoMo and MTN are trademarks of their respective owners. The MoMo icon is used only to identify the donation method and does not imply endorsement.
