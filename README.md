# Lumen Recorder

A lightweight Windows screen and game recorder with a compact black-and-yellow interface. Built with .NET WinForms and FFmpeg; no Electron or browser runtime.

## Features
- Desktop capture or capture a game by its window title.
- Optional microphone and system-audio loopback.
- 480p, 720p and 1080p output; 15, 30 and 60 FPS.
- MP4 output, recording timer and configurable save folder.
- FFmpeg is bundled by the Windows GitHub Actions workflow.
- Self-contained Windows x64 application.

## Build
Push to `main` or run **Actions → Build Lumen Recorder → Run workflow**. Download the `Lumen-Recorder-Windows-x64` artifact. Extract the ZIP and run `LumenRecorder.exe`.

Local build requires .NET 8 SDK and FFmpeg on PATH:
```powershell
dotnet publish src/LumenRecorder/LumenRecorder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Capture notes
- Screen and game capture use FFmpeg's Windows GDI capture input.
- For game capture, enter part of the game's window title. Borderless/windowed mode is more compatible than exclusive fullscreen.
- System audio uses WASAPI loopback. Microphone capture uses DirectShow and requires selecting an enumerated device.
- Performance depends on the game, resolution, CPU and available FFmpeg encoders. The default x264 ultrafast preset is intended to reduce CPU load, but performance must be tested on each PC.
- This first release does not include instant replay or hardware-encoder selection.

Only record screens, games and audio that you own or have permission to record.
