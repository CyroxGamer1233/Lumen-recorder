# Lumen Recorder

A lightweight Windows screen and game recorder with a clean black-and-yellow interface. Built with .NET 8 WinForms and FFmpeg.

![Lumen Recorder logo](assets/lumen-logo.svg)

## Features
- Screen capture or game-window capture by title.
- Rounded borderless window with a custom Lumen lightning logo.
- Smooth slide-in settings drawer opened from the top-right gear button.
- Video settings: 480p, 720p, 1080p and 15, 30, 60 FPS.
- Audio settings: microphone and system-audio toggles, plus microphone selection.
- Recording timer, MP4 output and custom save folder.
- Self-contained Windows x64 app; FFmpeg is bundled by GitHub Actions.

## Get the Windows app
1. Open **Actions → Build Lumen Recorder**.
2. Select the latest successful run.
3. Under **Artifacts**, download **Lumen-Recorder-Windows-x64**.
4. Extract the ZIP and run `LumenRecorder.exe`.

The workflow creates the portable app ZIP automatically after a successful build.

## Build from source
Requires the .NET 8 SDK and FFmpeg on PATH:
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
