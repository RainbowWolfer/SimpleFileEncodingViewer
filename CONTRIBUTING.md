# Contributing to Simple File Encoding Viewer

Thank you for your interest in contributing to **Simple File Encoding Viewer**!

> **Project Philosophy**: Simple File Encoding Viewer is a focused, read-only Windows desktop utility built to inspect character encodings, BOM presence, and line endings across project folders quickly and safely. Bug fixes, tricky encoding samples, performance improvements, translations, and clean desktop UX refinements are very welcome. For larger feature ideas, please open an issue or discussion first so we can align on scope.

## Development Environment

- **OS**: Windows 10 (19041+) or Windows 11 (`x64` or `ARM64`)
- **SDK**: [.NET 10 SDK](https://dotnet.microsoft.com/download) (C# 14)
- **IDE**: Visual Studio 2026 or JetBrains Rider (with WPF desktop workload)
- **Optional (Installer)**: [Inno Setup 7](https://jrsoftware.org/isinfo.php)

*(Note: Local diagnostic packages in `./Nugets` are referenced via `nuget.config` only when `Configuration == 'Debug'` and are verified to leave zero probe DLLs in `Release` outputs.)*

## Code Style & Quality Gates

Please follow the rules enforced by `.editorconfig` and `AGENTS.md`:

1. **Indentation & Encoding**: **Tabs** (width 4), **CRLF**, and **UTF-8 without BOM** across `.cs`, `.xaml`, and `.iss` files.
2. **Braces & Namespaces**: **K&R same-line opening braces** (`csharp_new_line_before_open_brace = none`) and file-scoped namespaces.
3. **Explicit Types**: Use explicit local variable types instead of `var` (`csharp_style_var_* = false`), paired with target-typed `new(...)` and collection expressions `[]`.
4. **Even FontSize Scale**: All UI font sizes must use positive even integers (`10 / 12 / 14 / 16 / 18...`) for crisp multi-DPI rendering.
5. **Zero Warnings Gate**: Every change must build with **0 Warnings, 0 Errors** (`-warnaserror`) and pass all xUnit tests in `SimpleFileEncodingViewer.Tests`.

## Pull Request Workflow

1. **Fork & Clone** the repository.
2. **Create a branch** from `main`:
   ```bash
   git checkout -b fix/your-topic
   ```
3. **Build and test** before committing:
   ```powershell
   dotnet build SimpleFileEncodingViewer.slnx -c Release -warnaserror
   dotnet test SimpleFileEncodingViewer.slnx -c Release
   ```
4. **Open a Pull Request** targeting `main` and fill out the PR template.

## Localization

UI strings live in `Localization/Strings.resx` (English) and `Localization/Strings.zh-Hans.resx` (Simplified Chinese). Keep `Strings.Designer.cs` and `Localization/LocKey.cs` synchronized whenever keys are added or removed.

## Code of Conduct

Please review our [Code of Conduct](CODE_OF_CONDUCT.md) before participating.
