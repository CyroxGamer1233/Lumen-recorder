# Lumen Recorder

A lightweight Windows screen and game recorder with a rounded neon-inspired interface. Built with .NET 8 WinForms and FFmpeg.

![Lumen Recorder logo](assets/lumen-logo.svg)

## Features
- Screen capture or game-window capture by title.
- Rounded custom window and Lumen lightning mark.
- Pixelify Sans typography bundled with its SIL Open Font License notice.
- Gradient headings with soft colored glow/shadow effects.
- Animated slide-in settings drawer.
- Video settings: 480p, 720p, 1080p and 15, 30, 60 FPS.
- Audio settings: microphone and system-audio toggles, plus microphone selection.
- Recording timer, MP4 output and custom save folder.
- Self-contained Windows x64 application with FFmpeg included.

## Install on Windows
1. Open **Actions → Build Lumen Recorder Setup**.
2. Select the latest successful run.
3. Download the **Lumen-Recorder-Setup** artifact.
4. Run `Lumen-Recorder-Setup.exe`.
5. The installer adds Lumen Recorder to the Start Menu and can create a Desktop shortcut.

The setup installs per-user and does not require administrator privileges. It also offers to launch the app when installation finishes.

## Download source
Download the **Lumen-Recorder-Complete-Source** artifact from the same Actions run, or use the repository's Code → Download ZIP option.

## Build
The GitHub Actions workflow downloads Pixelify Sans and FFmpeg, publishes a self-contained Windows x64 app, then compiles the installer using Inno Setup.

For a local app build, use .NET 8 SDK:
```powershell
dotnet publish src/LumenRecorder/LumenRecorder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Capture notes
- Capture uses FFmpeg's Windows GDI input.
- For game capture, enter part of the game's window title. Borderless/windowed mode is generally more compatible than exclusive fullscreen.
- System audio uses WASAPI loopback. Microphone capture uses DirectShow.
- For lower-end PCs, start with 480p or 720p at 30 FPS. Performance depends on the game, CPU and capture load; 1080p/60 FPS may be too demanding on older hardware.
- This initial version does not include instant replay or hardware-encoder selection.

Only record screens, games and audio that you own or have permission to record.
