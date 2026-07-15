# P-Edu-Launcher for macOS

[한국어](README.md) · MIT License

**A one-hover launcher for education that lives in the macOS menu bar.** Just move the mouse over its menu-bar icon and the launcher floats in with a bubble animation; move away and it slides back out. Students who struggle with clicking and teachers rushing between classes can open their everyday apps, files, folders, and websites in one go.

It ships as a single **universal app** that runs natively on both Apple Silicon (M1 and later) and Intel Macs.

![P-Edu-Launcher screenshot](docs/screenshot.png)

## Features

| Feature | Description |
| --- | --- |
| Summon by hover | Hover the menu-bar icon and the launcher appears; leave and it hides automatically. No clicking needed. |
| 3 widgets × 10 slots | 30 slots organized into three widgets (per subject or purpose). Widget tabs also switch on hover. |
| Batch launch, up to 10 per slot | One slot can hold up to 10 apps/files/folders/websites and launch them all with a single click (group slot). |
| Any target | Apps (.app), documents, folders, website URLs. Icons come straight from Finder. |
| Edit mode | Add by drag & drop, reorder slots by dragging, rename or clear slots, remove individual targets. |
| Renaming | Freely rename the launcher title, widget names, and slot names (double-click or right-click). |
| Settings | Korean/English toggle, save/load the whole layout as JSON, full reset, per-widget reset. |
| Start at login | The first run registers a login item (see below for how to remove it). |
| Icon menu | Click the menu-bar icon for: Open launcher / Open widget 1–3 / Exit. |

## Install

1. Download `P-Edu-Launcher-universal-macos.zip` from [Releases](../../releases) and unzip it.
2. Move `P-Edu-Launcher-universal.app` anywhere you like (e.g. Applications) and double-click it.
3. The app is not signed or notarized, so macOS may block the first launch. Use **right-click → Open**; on macOS 15+ where no "Open" button appears, go to **System Settings → Privacy & Security** and choose "Open Anyway", then launch again. Or clear the quarantine flag from a terminal: `xattr -cr P-Edu-Launcher-universal.app`.

Once running, the app does not appear in the Dock — look for its **icon in the menu bar** at the top of the screen and hover it.

## Requirements

- macOS 11.0 or later, Apple Silicon or Intel
- No runtime installation needed (self-contained .NET 9)

## Data & login item

| Item | Location |
| --- | --- |
| Current layout | `~/Library/Application Support/PiusLauncher/launcher-items.json` |
| Language preference | `~/Library/Application Support/PiusLauncher/ui-preferences.json` |
| Default folder for saved layouts | `~/Library/Application Support/PiusLauncher/저장된 설정` |
| Start-at-login agent | `~/Library/LaunchAgents/com.pius.p-edu-launcher.plist` (delete the file to disable) |

## Build from source

Requires the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and Xcode Command Line Tools (`clang`, `lipo`).

```zsh
# Run for development
dotnet run --project src/PiusLauncher.Mac/PiusLauncher.Mac.csproj

# Test
dotnet test

# Produce the distributable universal app + release zip
./build-macos.sh
```

`./build-macos.sh` produces `artifacts/macos/P-Edu-Launcher-universal.app` and `artifacts/P-Edu-Launcher-universal-macos.zip`.

## Implementation notes

- The UI is built entirely in code with [Avalonia](https://avaloniaui.net/) 11.
- macOS provides no hover events for menu-bar items, so the app polls the global mouse position against the status-item frame every 100 ms.
- The universal bundle contains two self-contained builds (arm64 and x64) behind a small fat selector binary that spawns the matching one as a child process.
- This app is a complete macOS port of a launcher originally written for Windows (WPF). The Windows source remains available in this repository's git history.

## License

[MIT License](LICENSE) — free to use, modify, and redistribute. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party attributions.
