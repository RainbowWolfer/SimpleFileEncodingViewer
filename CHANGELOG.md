# Changelog

All notable changes to **Simple File Encoding Viewer** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-28

### Added
- Built on **.NET 10** and **WPF** for **Windows x64** and **Windows ARM64** (4-package release matrix: Inno Setup 7 framework-dependent installers and self-contained single-file portable executables).
- **Encoding & line-ending inspection**:
  - Recursive multi-core folder scanning across common source code, configuration, script, markup, and document text files.
  - Detects BOM (`UTF-8 BOM`, `UTF-16 LE/BE`, `UTF-32 LE/BE`), `ASCII`, `UTF-8`, UTF-16 without BOM, Chinese encodings (`GB2312`, `GBK`, `GB18030`, `Big5`), and other common charsets (`Shift_JIS`, `EUC-JP`, `EUC-KR`, `Windows-1252`), with NUL-byte filtering for unknown extensionless binary files.
  - Full-file line-ending analysis (`CRLF`, `LF`, `CR`, `Mixed`, `None`) across single-byte, UTF-16, and UTF-32 code units, highlighting legacy encodings, `Mixed` line endings, and read errors.
- **Filtering, summary & workbook export**:
  - Instant combination filtering by file name or path (`Ctrl+F`), detected encoding, and line ending while preserving matching directory paths, plus an optional toggle to include build/vendor folders (`bin`, `obj`, `node_modules`, `.git`, `dist`, `build`, etc.).
  - Grouped **Summary** window breaking down scanned files by encoding and line ending, with right-click quick filtering back into the main tree.
  - `.xlsx` Excel workbook export containing both the indented file tree and the grouped summary table.
- **Desktop workflow & theming**:
  - Hot-switchable **Dark, Light, and System** themes (with Windows 11 dark titlebar support) and instant **English / 简体中文** UI switching.
  - Drag-and-drop folders, command-line folder startup, optional File Explorer folder context menu integration, and keyboard shortcuts (`F5`, `Esc`, `Ctrl+F`, `Ctrl+O`, `Ctrl+E`, `Ctrl+C`).
