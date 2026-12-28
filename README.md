<div align="center">

<img src="docs/images/logo.png" alt="Simple File Encoding Viewer Logo" width="104" height="104" />

# Simple File Encoding Viewer

**A read-only Windows utility to scan folders and inspect file encodings, BOMs and line endings.**

*Built with .NET 10 and WPF for x64 and ARM64, with live tree filtering, grouped summaries and Excel workbook export.*

English | [简体中文](README_zh.md)

[![CI](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/actions/workflows/ci.yml/badge.svg)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/RainbowWolfer/SimpleFileEncodingViewer?include_prereleases&style=flat-square)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/RainbowWolfer/SimpleFileEncodingViewer/total?style=flat-square)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64%20%7C%20ARM64)-0078D6?style=flat-square&logo=windows)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases)
[![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/github/license/RainbowWolfer/SimpleFileEncodingViewer?style=flat-square)](LICENSE)

[Website](https://rainbowwolfer.github.io/SimpleFileEncodingViewer/) · [Download](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest) · [Discussions](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/discussions) · [Report a Bug](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/issues/new?template=bug_report.yml) · [Request a Feature](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/issues/new?template=feature_request.yml) · [Changelog](CHANGELOG.md)

</div>

---

## Preview

<p align="center">
  <img src="docs/images/overview-dark.png" alt="Dark theme directory tree showing detected file encodings, BOMs and line endings" width="900" />
  <br />
  <sub><b>Semantic directory tree</b>: standard <code>UTF-8</code> and <code>ASCII</code> rows stay quiet neutral while legacy code pages (<code>GBK</code>), <code>UTF-8 BOM</code> / <code>UTF-16</code> and <code>Mixed</code> line endings stand out immediately.</sub>
</p>

<p align="center">
  <img src="docs/images/filter-light.png" alt="Light theme in Simplified Chinese filtering files by path keyword, encoding and line ending" width="900" />
  <br />
  <sub><b>Light theme and live filtering (<code>Ctrl+F</code>)</b>: combine path keywords, encoding dropdowns and line-ending filters while keeping matching parent folders in view.</sub>
</p>

<p align="center">
  <img src="docs/images/summary-dark.png" alt="Dark theme Summary window grouping scanned files by encoding and line ending" width="900" />
  <br />
  <sub><b>Grouped Summary window</b>: inspect file counts grouped by encoding and line ending, and right-click any group to filter it in the main window.</sub>
</p>

---

## What It Detects

Every file is opened strictly read-only with shared read/write access (`FileShare.ReadWrite`). Running a scan never modifies files on disk and never locks folders open in editors, compilers or Git.

| Category | Detected Values | Notes |
| --- | --- | --- |
| **Unicode & ASCII** | `ASCII` · `UTF-8` · `UTF-8 BOM` · `UTF-16 LE/BE` · `UTF-32 LE/BE` | Exact BOM signature matching, hardware-accelerated full-stream `Ascii.IsValid` and `Utf8.IsValid` verification, plus heuristic detection for BOM-less `UTF-16 LE/BE` files |
| **CJK & Legacy Code Pages** | `GB18030` · `GBK` · `GB2312` · `Big5` · `Shift_JIS` · `EUC-JP` · `EUC-KR` · `Windows-1252` · `ISO-8859-1` | Combines `UTF.Unknown` statistical models with Chinese byte-range and character-scoring rules to distinguish `GB2312`, `GBK`, 4-byte `GB18030` and `Big5` |
| **Line Endings & Binary Filter** | `CRLF` · `LF` · `CR` · `Mixed` · `None` | Full-file streaming scan across single-byte, `UTF-16` and `UTF-32` code units so mixed line endings past the first 64 KB are caught, with NUL-byte filtering for extensionless binaries |

---

## Features

- **Parallel folder scanning and noise control**
  - Recursively scans source code, scripts, configuration files, markup and plain-text documents across CPU cores with live progress and `Esc` cancellation.
  - Skips common build and VCS directories (`bin`, `obj`, `node_modules`, `.git`, `.vs`, `.idea`, `packages`, `dist`, `build`, `.svn`, `__pycache__`) by default, with a toolbar checkbox to include them whenever needed.
  - Covers 90+ text extensions and common extensionless files (`Dockerfile`, `Makefile`, `CMakeLists.txt`, `LICENSE`, `README`), while automatically pruning binary files.
- **Semantic tree table and live combination filtering**
  - Indented collapsible directory tree displays each folder's total scanned file count alongside per-file encoding, line ending, confidence / BOM marker and detection detail.
  - Filter in real time by file name or path keyword (`Ctrl+F`), detected encoding and line-ending type while preserving matching parent folders.
- **Summary window and two-sheet `.xlsx` report export**
  - Open **Summary** to inspect file counts and percentages grouped by encoding and by line ending; right-click any group and choose **Filter in Main Window** to jump directly to those files.
  - Export scan results (`Ctrl+E`) to an Excel `.xlsx` workbook containing both the indented directory tree (`Files`) and the grouped breakdown (`Summary`) with frozen headers and auto-fitted columns.
- **Explorer integration and desktop workflow**
  - Open a folder via `Ctrl+O`, drag and drop any folder or file onto the window, pass a directory path on the command line, or right-click a folder in File Explorer (**Scan Encoding with Simple File Encoding Viewer**).
  - Double-click a file row (or use the context menu) to open it in the default application, reveal it in File Explorer, or copy its full path (`Ctrl+C`) or file name.
  - Switch live between **System, Light and Dark** themes (including native Windows 11 dark title bars) and between **English** and **简体中文**.

---

## Keyboard Shortcuts

| Action | Shortcut / Gesture |
| --- | --- |
| Choose folder to scan | `Ctrl+O` (or drag & drop a folder onto the window) |
| Rescan current folder | `F5` (or press `Enter` in the path bar) |
| Cancel running scan · Clear active filters | `Esc` |
| Focus path / file name filter box | `Ctrl+F` |
| Export scan report to `.xlsx` | `Ctrl+E` |
| Copy selected file or folder full path | `Ctrl+C` (when focus is outside text inputs) |
| Toggle folder · Open file in default app | Double-click row |
| Close Summary window | `Esc` |

---

## Download

### Requirements
- Windows 10 (version 19041 or later) or Windows 11, on **x64** or **ARM64**.

### Which file?
Every [release](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest) includes 4 executables:

1. **x64 or ARM64?** Most PCs are x64 (`Win64`). Pick `ARM64` for Snapdragon laptops and tablets such as Surface Pro 11.
2. **Installer or Portable?**
   - **Installer** (~7–8 MB) is a compact framework-dependent setup. If the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) is missing, the installer downloads and installs it automatically, installs to `C:\Program Files\RainbowWolfer\Simple File Encoding Viewer\`, adds Start Menu shortcuts, and optionally registers **"Scan Encoding with Simple File Encoding Viewer"** on the File Explorer folder context menu.
   - **Portable** (~73–78 MB) is a self-contained single-file `.exe` with the .NET 10 runtime bundled inside. It requires no installation and no admin rights: place it in any folder or on a USB drive and run it directly.

| File | Package |
| --- | --- |
| `SimpleFileEncodingViewer_V*_Win64_Installer.exe` | x64 installer, framework-dependent (**recommended for most PCs**, ~7.9 MB) |
| `SimpleFileEncodingViewer_V*_Win64_Portable.exe` | x64 single-file portable `.exe`, self-contained (~77.7 MB) |
| `SimpleFileEncodingViewer_V*_ARM64_Installer.exe` | ARM64 installer, framework-dependent (**recommended for Snapdragon / Surface Pro**, ~7.2 MB) |
| `SimpleFileEncodingViewer_V*_ARM64_Portable.exe` | ARM64 single-file portable `.exe`, self-contained (~72.9 MB) |

> [!NOTE]
> **Windows SmartScreen**: Simple File Encoding Viewer is not signed with a paid commercial code-signing certificate, so Windows may show *"Windows protected your PC"* the first time you launch it. Click **More info → Run anyway**. Every release binary is built directly by GitHub Actions from the public source code, and `SHA256SUMS.txt` lets you verify the file hash.

---

## About This Project

- **Why build it**: Across mixed C#, C++, script and localization repositories on Windows, stray `GBK` files, unexpected `UTF-8 BOM` headers or mixed `CRLF` / `LF` line endings often slip in unnoticed and break cross-platform builds or diffs. I wanted a focused read-only viewer that audits a whole directory tree in seconds without risking accidental edits.
- **A personal project**: Built for my own daily workflow across Windows desktops and a Surface Pro, and shared as an open-source utility for anyone who needs quick folder-wide encoding and line-ending audits.
- **How it is developed**: Originally written by hand and modernized on `.NET 10` with AI coding assistance, while I direct the architecture, detection edge cases and desktop UI details under strict `.editorconfig` rules, a zero-warning compiler gate and automated xUnit tests. *(The application itself is a 100% offline local desktop tool with zero telemetry and zero network requests.)*

---

## Building from Source

### Prerequisites
- Windows 10 (19041+) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Optional: Visual Studio 2026 or JetBrains Rider
- Optional, for installers: [Inno Setup 7](https://jrsoftware.org/isinfo.php)

### Build & Test

```powershell
git clone https://github.com/RainbowWolfer/SimpleFileEncodingViewer.git
cd SimpleFileEncodingViewer

dotnet restore SimpleFileEncodingViewer.slnx
dotnet build SimpleFileEncodingViewer.slnx -c Release -warnaserror
dotnet test SimpleFileEncodingViewer.slnx -c Release
```

### Packaging Scripts

- `Scripts\Build Release Matrix.bat`: builds all 4 release packages (`Win64` / `ARM64` × `Installer` / `Portable`), verifies PE machine headers and zero Debug probe residue, and generates `SHA256SUMS.txt` plus `bin\Publish\RELEASE_NOTES.md` (the exact script GitHub Actions runs).
- `PublishAll.bat`: convenience wrapper around the release matrix build (falls back to portable single-file builds if Inno Setup 7 is not installed locally).
- `Installer\Build Installer.bat`: compiles the Inno Setup 7 installer from a published directory. Options: `--arch x64|arm64`, `--version`, `--input-dir`, `--no-pause`.

---

## Contributing & Security

Bug reports, tricky encoding samples, detection improvements and translations are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md), the [Code of Conduct](CODE_OF_CONDUCT.md) and [SECURITY.md](SECURITY.md) first.

---

## License

[MIT License](LICENSE)
