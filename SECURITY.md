# Security Policy

## Supported Versions

Only the latest release of **Simple File Encoding Viewer** receives security updates and bug fixes. Please make sure you are running the most recent version from [GitHub Releases](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest).

| Version | Supported |
| --- | --- |
| Latest Release | :white_check_mark: |
| Older Releases | :x: |

## Offline Design & Read-Only File Access

- **100% Offline**: Simple File Encoding Viewer makes zero network requests, collects zero telemetry, and runs no background services.
- **Read-Only Inspection**: Scanned files are opened strictly in read-only shared mode (`FileAccess.Read`, `FileShare.ReadWrite | FileShare.Delete`) and are never modified in place. Only explicit `.xlsx` report exports write to the user-selected destination path.
- **Local Configuration**: UI preferences (theme, language, window size, and last folder path) are stored locally under `%LOCALAPPDATA%\RainbowWolfer\SimpleFileEncodingViewer\`.

## Reporting a Vulnerability

If you discover a security vulnerability (such as unsafe path handling, malformed file crashes, or workbook export issues), **please do not open a public GitHub issue**.

Instead, please report it privately via GitHub's [Private Vulnerability Reporting](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/security/advisories/new) (if enabled on the repository) or contact **@RainbowWolfer** directly through GitHub profile contact channels.
