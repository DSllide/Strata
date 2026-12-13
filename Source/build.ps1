param([string]$Output = "$PSScriptRoot\Strata.exe", [string]$TestSource = "")
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet.exe).Source
$sdk = (Get-ChildItem -LiteralPath (Join-Path (Split-Path $dotnet) 'sdk') -Directory | Where-Object {$_.Name -match '^\d+\.\d+\.\d+$'} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1).FullName
$csc = Join-Path $sdk 'Roslyn\bincore\csc.dll'
$refs = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
if (-not (Test-Path -LiteralPath $refs)) {
    $refs = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
}
$arguments = @('/nologo','/noconfig','/nostdlib+','/target:winexe','/platform:anycpu','/optimize+','/langversion:latest','/utf8output','/codepage:65001',"/out:$Output","/resource:$PSScriptRoot\Window.xaml,Window.xaml","/win32manifest:$PSScriptRoot\app.manifest","/win32icon:$PSScriptRoot\Strata.ico")
foreach ($lib in 'mscorlib','System','System.Core','System.Xaml','System.Xml','PresentationFramework','PresentationCore','WindowsBase') {
    $path = Join-Path $refs "$lib.dll"
    if (-not (Test-Path -LiteralPath $path)) {$path = Join-Path $refs "WPF\$lib.dll"}
    $arguments += "/reference:$path"
}
$arguments += (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File).FullName
if ($TestSource) { $arguments += @('/target:exe','/main:Strata.Checks',$TestSource) }
& $dotnet $csc @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
