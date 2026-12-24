# TOMNY Explorer · Genesis

[Русский](README.md) · [Releases](https://github.com/mrTomny/TOMNY-Explorer/releases)

A personal open-source Windows file manager by mrTomny (TOMNY LABS), focused on folder sizes, space usage and file-lock diagnostics.

**0.2.0**, first public release, December 24, 2026. Download the single portable executable from [v0.2.0](https://github.com/mrTomny/TOMNY-Explorer/releases/tag/v0.2.0). Windows with .NET Framework 4.8 / WPF is required. No installer. The executable is unsigned. SHA-256: `39aa723a9df70ed71c5bffd36c917a65c45a0ecbdb6e6d9842ec15e8420cb48c`. This application does not replace Windows Explorer or modify system settings.

## Features

- Adaptive tabs, session restore and overflow navigation.
- Asynchronous logical folder-size scanning, sorting, partial-result indicators, cancellation, space map and top-five analysis.
- Copy, cut, paste, rename, create folders, recycle-bin deletion, multiple selection.
- ZIP extraction with a themed destination picker, conflict handling, progress, cancellation and path-safety validation. Other archive formats are not supported yet.
- Automatic refresh of the open folder, selective recalculation, customizable columns and persistent widths.
- Themed properties, file-lock diagnostics and actual reported PID when Windows identifies a process.
- Long Unicode paths, favorites, keyboard navigation and protection against closing during operations.

![Folder analysis](screenshots/analytics.png)

![Configurable columns](screenshots/columns.png)

## Build

```powershell
.\Build.ps1
.\TOMNY-Explorer.exe
```

Uses Windows-installed .NET Framework C# compiler and WPF assemblies; no external packages or bundled third-party DLLs.

## Verification and limitations

252/252 automated checks passed using the published executable on Windows. The earlier single-EXE build was launched successfully in Windows Sandbox; the owner tested on his monitors. Actual SMB behavior, switching across monitors with differing physical DPI, and the latest executable on clean Windows have not been independently verified. Network/removable drives are not recursively scanned automatically. Logical size does not necessarily equal physical disk allocation; a process ID is displayed only if Windows reports it.

## Roadmap and licensing

Recursive search, preview, comparison/export and further storage-performance verification. A shared native TOMNY Pack archive engine is planned after it becomes available. Issues and feedback welcome.

GNU GPL v3.0: [LICENSE](LICENSE); [third-party notices](THIRD_PARTY_NOTICES.md). TOMNY LABS is a personal project name, not a registered company.
