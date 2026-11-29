# Lumen Recorder

A lightweight Windows x64 screen and game recorder with a custom rounded neon interface. Built with .NET 8 WinForms and FFmpeg.

![Lumen Recorder logo](assets/lumen-logo.svg)

## Features
- Screen capture or game-window capture by title.
- Rounded custom window, Lumen lightning mark and animated settings drawer.
- Pixelify Sans typography, gradient headings and soft colored glow effects.
- Video options: 480p, 720p, 1080p and 15, 30, 60 FPS.
- Microphone and system-audio toggles with microphone selection.
- Recording timer, MP4 output and custom save folder.
- Self-contained Windows x64 installer with FFmpeg included.
- Automatic update check on startup and a manual Check for updates button in Settings.
- Update notifications and one-click download/install from published GitHub Releases.
- Low-end friendly recording suggestion: start at 720p / 30 FPS, or lower.

## GitHub Actions workflows

- CI - Validate Windows App: fast restore, compile and publish smoke-check on code changes and pull requests.
- Windows Installer - Setup.exe: creates the installable Windows Setup.exe and a source ZIP. Run it from Actions → Windows Installer - Setup.exe → Run workflow.
- Release - Publish Lumen Recorder: builds and publishes a versioned GitHub Release when a tag such as v1.1.0 is pushed. The release must include Lumen-Recorder-Setup.exe; the in-app updater checks this release.

## Build and install

1. Open the repository's Actions tab.
2. Run Windows Installer - Setup.exe (or open its latest completed run).
3. Download the Lumen-Recorder-Setup artifact. GitHub downloads artifacts as a ZIP wrapper; the actual Setup.exe is inside it.
4. Run the setup and follow the installer. It installs per-user and does not require administrator privileges.

## Publishing an update

1. Push a version tag such as v1.1.0 to publish a release.
2. The Release - Publish Lumen Recorder workflow builds the versioned app and attaches the installer to the GitHub Release.
3. Installed copies check the latest public release at startup. Users can also open Settings → Check for updates.

Do not publish a release tag until the CI and installer workflows have completed successfully for the code being released.

## Local build

Install the .NET 8 SDK, then run:

    dotnet publish src/LumenRecorder/LumenRecorder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

The GitHub installer workflow downloads Pixelify Sans and FFmpeg and packages them with the published application using Inno Setup.

## Capture notes

- Capture uses FFmpeg's Windows GDI input.
- For game capture, enter part of the game's window title. Borderless/windowed mode is generally more compatible than exclusive fullscreen.
- System audio uses WASAPI loopback. Microphone capture uses DirectShow.
- For lower-end PCs, start at 480p or 720p and 30 FPS. Recording performance depends on the game, CPU and capture load.
- The updater requires an internet connection and a published public GitHub Release. If a release is not available, the app continues to work normally.

Only record screens, games and audio that you own or have permission to record.
