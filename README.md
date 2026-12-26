# Simple File Encoding Viewer

A lightweight, read-only Windows WPF utility for scanning folders to inspect text file encodings and line endings in a hierarchical tree view.

## Features

- **Accurate Encoding Detection**: Identifies BOM (`UTF-8 BOM`, `UTF-16 LE/BE`, `UTF-32 LE/BE`), `ASCII`, `UTF-8`, UTF-16 without BOM, Chinese encodings (`GB2312`, `GBK`, `GB18030`, `Big5`), and other common charsets — with full-file streaming beyond 64 KB and NUL-byte binary filtering.
- **Line Ending Analysis**: Detects `CRLF`, `LF`, `CR`, `Mixed`, and `None` across single-byte, UTF-16 (with or without BOM), and UTF-32 files, highlighting anomalies (`Mixed`, legacy encodings, read errors) with semantic colors.
- **Fast Parallel Scan & Live Filtering**: Bounded multi-core directory scanning with real-time filtering by file name/path (`Ctrl+F`), encoding, and line ending, plus an optional toggle to include normally ignored build directories (`bin`, `obj`, `node_modules`, `.git`, etc.).
- **Summary View & Async Excel Export**: Live-synced grouped summary window and asynchronous `.xlsx` workbook export.
- **Light / Dark / System Theme & Persistence**: Native Windows dark title bar support, instant English / Simplified Chinese switching, and saved preferences (`%LocalAppData%\RainbowWolfer\SimpleFileEncodingViewer\settings.json`).
- **Quick Workflow**: Drag-and-drop folders, command-line folder launch, Explorer context menu integration (via installer), and keyboard shortcuts (`F5`, `Esc`, `Ctrl+F`, `Ctrl+O`, `Ctrl+E`, `Ctrl+C`).

## Requirements

- Windows 10 / 11 (x64 or ARM64)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build & Test

```powershell
dotnet build SimpleFileEncodingViewer.slnx -c Release
dotnet test SimpleFileEncodingViewer.slnx -c Release
```

## Installer

Publish for `win-x64` or `win-arm64` and run `Installer\Build Installer.bat` with Inno Setup 7:

```powershell
dotnet publish SimpleFileEncodingViewer.csproj -c Release -r win-x64 --no-self-contained -p:PublishReadyToRun=true -o bin\Publish\win-x64
.\Installer\Build Installer.bat --arch x64 --no-pause
```

## License

MIT License. See [LICENSE](LICENSE).
