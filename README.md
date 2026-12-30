# Robocopy GUI

[![Build & Release](https://github.com/Eyad-waleed/Robocopy-GUI/actions/workflows/build.yml/badge.svg)](https://github.com/Eyad-waleed/Robocopy-GUI/actions/workflows/build.yml)
[![Latest Release](https://img.shields.io/github/v/release/Eyad-waleed/Robocopy-GUI?label=release)](https://github.com/Eyad-waleed/Robocopy-GUI/releases/latest)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4?logo=windows)](https://github.com/Eyad-waleed/Robocopy-GUI/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

A **safe, modern Windows GUI and Explorer context-menu utility** for Microsoft's `robocopy.exe`, built with .NET 8 WinForms and zero external NuGet dependencies.

## Download

Grab the latest pre-built Windows x64 package from the [**Releases page**](https://github.com/Eyad-waleed/Robocopy-GUI/releases/latest):
- **`self-contained.zip`** *(recommended)* — standalone single-file `.exe`, no .NET runtime required.
- **`framework-dependent.zip`** — smaller package, requires [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

## Why This Version Is Much Safer

Earlier Robocopy wrappers made it dangerously easy to wipe entire folders by accident (for example, running `/MIR` directly into a destination folder without a confirmation dialog or subfolder). **Robocopy GUI v2** fixes those hazards with layered safeguards:

- **Safe Defaults:** Starts with `/E /XJ /MT:8 /R:2 /W:3` — recursive copy, **no deletions**, junction-loop protection, and sane retry limits.
- **Create Subfolder by Default:** When pasting a folder into a destination (e.g. `Photos` → `D:\Backups`), it defaults to `D:\Backups\Photos` instead of merging into or wiping `D:\Backups`.
- **Mandatory Review & Confirm Dialog:** Explorer **Paste with Robocopy** always shows the exact resolved source, destination, command, and safety findings before running. Destructive operations (`/MIR`, `/PURGE`, `/MOV`, `/MOVE`) require checking an explicit permanent-deletion acknowledgment box.
- **Hard Safety Blocks:** Blocks impossible or catastrophic operations automatically:
  - Copying a folder into itself (infinite recursion)
  - Source and destination being identical
  - Destination being a parent of Source with `/MIR` or `/PURGE` (would wipe sibling folders)
  - Combining `/MIR` with `/MOV` or `/MOVE`
  - Missing source or destination paths, or invalid `/COPY:` / `/DCOPY:` flags
- **Protected Folder Warnings:** Loudly warns when targeting drive roots (`C:\`, `D:\`), `Desktop`, `Documents`, `Downloads`, `Windows`, `Program Files`, or `Users`.
- **Single-File Protection:** Right-clicking a single file invokes `robocopy "<srcDir>" "<dstDir>" "<fileName>"` and automatically strips `/MIR`, `/PURGE`, `/E`, `/S`, and converts `/MOVE` → `/MOV` so sibling files in the destination are never touched.
- **Dry Run Preview (`/L`) & Live Transfer Window:** Preview every file that would be copied or deleted (`*EXTRA`) in a color-coded log window with filter pills (`All`, `Copied`, `Extras / Deleted`, `Errors`), real-time counters, cancel button, and decoded Robocopy exit codes (`0–7` success/info, `8+` errors).
- **No `cmd.exe` Shell Injection:** Runs `robocopy.exe` directly via `ProcessStartInfo.ArgumentList`, safely handling spaces, `&`, `()`, `%`, and drive roots (`C:\.`).
- **One-Click Explorer Context Menu (No Admin Needed):** Register or remove **Copy with Robocopy** / **Paste with Robocopy** for the current user (`HKCU`) directly inside the app — uses `\.` suffixes to prevent drive-root quote-escaping bugs.
- **Light & Dark Theme** with a crisp embedded multi-resolution application icon (`16px`–`256px`).

## Features at a Glance

| Section | What You Can Do |
| --- | --- |
| **Quick Run** | Pick or drag-and-drop Source/Destination, toggle subfolder creation, choose mode cards (`Safe Copy`, `Safe Update`, `Mirror`, `Move`), inspect live safety check |
| **Copy Options** | Traversal (`/S`, `/E`, `/SL`, `/J`), resilience (`/Z`, `/B`, `/ZB`), clearly separated red **Destructive Options** card (`/PURGE`, `/MIR`, `/MOV`, `/MOVE`), `/COPYALL`, custom `/COPY` & `/DCOPY` with validation |
| **Filters & Exclusions** | Selection flags (`/XJ`, `/XO`, `/XN`, `/XC`, `/XX`, `/XL`, `/IS`, `/IT`), quoted `/XF` & `/XD` exclusions with one-click quick chips |
| **Performance & Logs** | Multi-threading (`/MT:1–128`), retries (`/R`, `/W`, `/TBD`), output flags, `/L` simulation, `/LOG` & `/UNILOG` file picker |
| **Presets & Menu** | Save/load JSON presets (backward-compatible with v1 `default.json`), reset to safe defaults, configure paste guardrails, install/remove Windows Explorer context menu |

## Prerequisites

- Windows 10 or Windows 11
- [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (to run framework-dependent builds)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (to build from source)

## Building from Source

```powershell
# Standard framework-dependent build (outputs to .\build)
.\build.ps1

# Self-contained single-file executable (no .NET runtime required on target PCs)
.\build.ps1 -SelfContained
```

Or build directly with Visual Studio 2022 / `dotnet`:

```powershell
dotnet build RobocopyGUI.sln -c Release
```

## Installing the Explorer Context Menu

**Recommended (no Administrator rights needed):**
1. Open `RobocopyGUI.exe`.
2. Go to **Presets & Menu**.
3. Click **Install (Current User — No Admin)**.

**Alternative (registry script):**
`.\build.ps1` generates pre-configured `.reg` scripts inside `.\build`:
- `install-current-user.reg` — installs under `HKEY_CURRENT_USER\Software\Classes` (no Admin required)
- `install-all-users.reg` — installs under `HKEY_LOCAL_MACHINE\Software\Classes` (requires Admin)
- `uninstall.reg` — removes context menu entries

## Usage

- **From the GUI:** Launch `RobocopyGUI.exe`, select a Source and Destination on **Quick Run**, choose a mode, optionally click **Dry Run (Preview /L)**, then click **Start Safe Copy**.
- **From Windows Explorer:**
  1. Right-click a file or folder and choose **Copy with Robocopy**.
  2. Right-click inside (or on) the destination folder and choose **Paste with Robocopy**.
  3. Review the exact target path, safety status, and warnings in the confirmation dialog, preview with **Dry Run (/L)** if desired, and click **Start**.

> **Note:** Settings and copied source paths are stored per user in `%APPDATA%\RobocopyGUI\`.

## License

Licensed under the [MIT License](LICENSE).
