# Simple File Encoding Viewer

A lightweight Windows WPF utility for scanning folders to inspect text file encodings and line endings in a hierarchical tree view.

## Features

- **Encoding Detection**: Identifies BOM (`UTF-8 BOM`, `UTF-16 LE/BE`, `UTF-32 LE/BE`), `ASCII`, `UTF-8`, Chinese encodings (`GB2312`, `GBK`, `GB18030`, `Big5`), and other common charsets with heuristic confidence.
- **Line Ending Analysis**: Detects `CRLF`, `LF`, `CR`, `Mixed`, and `None` across single-byte, UTF-16, and UTF-32 files.
- **Summary View**: Groups scanned files by encoding and line ending in a dedicated summary window.
- **Excel Export**: Exports both the hierarchical file list and grouped summary to an `.xlsx` workbook asynchronously.
- **Quick Workflow**: Supports drag-and-drop folders, pressing `Enter` in the path box, command-line folder arguments, Windows Explorer context menu integration (via installer), and instant English / Simplified Chinese switching.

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
