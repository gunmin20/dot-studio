$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$outputFile = Join-Path $PSScriptRoot 'DotStudio.exe'
$sourceFile = Join-Path $PSScriptRoot 'DotStudio.cs'
$previewFile = Join-Path $PSScriptRoot 'GenerationPreview.cs'
$assemblyInfo = Join-Path $PSScriptRoot 'AssemblyInfo.cs'
$icon = Join-Path $PSScriptRoot 'assets/dot-studio.ico'
& (Join-Path $PSScriptRoot 'build-icon.ps1') -OutputPath $icon
& $compiler /nologo /target:winexe /utf8output "/out:$outputFile" "/win32icon:$icon" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Core.dll $sourceFile $previewFile $assemblyInfo
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
