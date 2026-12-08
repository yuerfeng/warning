# Break Reminder (WarningApp)

[简体中文](README.md) | **English**

A .NET 8 WinForms-based timed break reminder tool that helps you build a healthy habit of taking regular breaks.

## Features

- **Timed Reminders** — Full-screen break reminder every configured interval (default: 50 minutes, 1 minute per break)
- **Enforced Breaks** — Locks mouse and keyboard input during break; auto-releases when countdown ends
- **Countdown Display** — Full-screen interface showing remaining time and a progress ring
- **Immersive Visuals** — Fully self-drawn screen: dimmed backdrop with vignette, breathing glow, drifting particles, an orbiting light, and fading tips
- **Custom Image** — Supports `main.png` as a custom background for the reminder screen
- **System Tray** — Minimizes to system tray, staying out of your way
- **Flexible Settings** — Customizable break interval and break duration
- **Selectable Exit Mode** — Choose between "hold 3 seconds", "enter a verification code", or "locked for the first 70% of the break"
- **Bilingual UI** — The app, reminder texts and the installer are available in English and Chinese; the app follows the system language by default and can be switched in Settings
- **Auto Start** — Option to launch at Windows startup during installation
- **Persistent Settings** — Configuration saved automatically to `settings.ini`

## System Requirements

- Windows 10 21H2 or later
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

## Build & Package

### Prerequisites

- .NET 8 SDK
- [NSIS](https://nsis.sourceforge.io/Download) (for generating the installer)

### Build Commands

```powershell
# Build and package
.\build.ps1

# Specify version
.\build.ps1 -Version "2.0.0"
```

Build output is located in `bin\Release\net8.0-windows10.0.22000.0\`, and the installer is `WarningApp_Setup_x.x.x.exe`.

## Usage

1. After launch, the app minimizes to the system tray automatically
2. Right-click the tray icon to open settings or exit
3. When the interval is reached, a full-screen break reminder appears and closes automatically when the countdown ends
4. Mouse and keyboard are locked during the break — you cannot skip it
5. The exit mode can be changed in settings:
   - **Hold 3 seconds** — The exit button only works after being held for 3 seconds; releasing early resets it
   - **Verification code** — Click exit, then type the 4-digit code shown on screen and press Enter
   - **Locked for the first 70%** — The exit button stays locked until 70% of the break has elapsed
6. The "Language" option in Settings offers "System default / 中文 / English" and applies immediately (tray menu and settings refresh right away)

## Project Structure

```
warning/
├── Program.cs          # Entry point
├── MainForm.cs         # Main form (tray, timer, settings I/O)
├── SettingForm.cs      # Settings form
├── WarningForm.cs      # Break reminder form (full-screen lock, input hooks)
├── RestScreenPainter.cs # Full-screen painting (glow / particles / progress ring)
├── RestExitMode.cs     # Exit mode enum (hold/captcha/time gate)
├── Localization.cs     # Chinese/English texts and font selection
├── WarningApp.csproj   # Project configuration
├── app.manifest        # Application manifest
├── installer.nsi       # NSIS installer script
├── build.ps1           # Build & package script
├── main.ico            # Application icon
├── main.png            # Reminder screen background
├── README.md           # Chinese README
├── README.en.md        # English README
└── license.txt         # MIT License
```

## License

[MIT License](license.txt)

---

[简体中文](README.md) | **English**
