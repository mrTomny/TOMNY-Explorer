# Third-party notices and dependency inventory

## TOMNY Explorer code

The project's own source code is licensed under GNU GPL v3.0; see [LICENSE](LICENSE). Third-party rights and product names are not relicensed by that file.

## Microsoft Windows and .NET Framework

The current build uses the C# compiler provided by .NET Framework and references the Windows-installed assemblies:

- WindowsBase.dll
- PresentationCore.dll
- PresentationFramework.dll
- System.Xaml.dll
- System.IO.Compression.dll (ZIP extraction)

File operations use the Windows Shell COM IFileOperation interface. Native Windows APIs are imported from kernel32.dll, user32.dll, shell32.dll and rstrtmgr.dll (Windows Restart Manager). These components are provided by the installed Microsoft Windows / .NET Framework environment; they are not included or redistributed in this repository or the application executable. Microsoft software is subject to the applicable Microsoft license terms for the installed components, not this project's GNU GPL. Fonts provided by Windows are also not distributed here.

References:
- [Microsoft Learn: .NET Framework overview](https://learn.microsoft.com/dotnet/framework/get-started/)
- [Microsoft Learn: WPF overview](https://learn.microsoft.com/dotnet/desktop/wpf/overview/)
- [Microsoft Learn: .NET Framework lifecycle](https://learn.microsoft.com/lifecycle/faq/dotnet-framework)

## GitHub repository template

The initial GitHub-generated VisualStudio.gitignore template is from [github/gitignore](https://github.com/github/gitignore), available under [CC0-1.0](https://github.com/github/gitignore/blob/main/LICENSE). The current repository uses a smaller project-specific ignore list instead.

## Other dependencies and assets

The current Build.ps1 compiles the explicitly listed C# sources, embeds Genesis.ico and Genesis.manifest, and references only installed framework assemblies. No NuGet package manifest or bundled third-party DLLs were found in the inspected project.

The maintainer confirmed that Genesis.ico was created for TOMNY Explorer with GPT, rather than supplied as a third-party icon pack, and authorized its inclusion in the project. It is included as a project resource; the project's license applies to the extent rights are held by the maintainer. No separately licensed third-party icon package was identified. Historical prototypes, local settings, archives and personal or generated test data must not be uploaded.

This inventory describes the inspected 0.2.0 release and must be rechecked whenever dependencies or resources change.
