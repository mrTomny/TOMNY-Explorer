$ErrorActionPreference='Stop'
$root=$PSScriptRoot; $framework=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path -LiteralPath (Join-Path $framework 'csc.exe'))){$framework=Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'}
$wpf=Join-Path $framework 'WPF'
$src=@('Core.cs','Lens.cs','Scene.cs','Layout.cs','Inspector.cs','Art.cs','Input.cs','App.cs','Tests.cs','UiTest.cs','Menu.cs','SessionView.cs','SessionTests.cs','FileOperations.cs','ArchiveExtraction.cs','FolderObservation.cs','FolderPicker.cs','ColumnOptions.cs')|ForEach-Object{Join-Path $root $_}
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /optimize+ /platform:anycpu "/out:$root\TOMNY-Explorer.exe" "/win32icon:$root\Genesis.ico" "/win32manifest:$root\Genesis.manifest" "/r:$wpf\WindowsBase.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\PresentationFramework.dll" /r:System.Xaml.dll /r:System.IO.Compression.dll @src
if($LASTEXITCODE){throw "Compiler exit code: $LASTEXITCODE"}
