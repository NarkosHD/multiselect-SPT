param([string]$SptDir = 'D:\SPT_Test', [switch]$Install)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot

dotnet run --project tests -c Release
dotnet build src -c Release -v q "-p:SptDir=$SptDir"

Remove-Item dist -Recurse -Force -ErrorAction Ignore
$plugin = New-Item -ItemType Directory 'dist/files/BepInEx/plugins/MultiSelect'
Copy-Item src/bin/Release/net10.0/MultiSelect.dll, LICENSE $plugin
$version = ([xml](Get-Content Directory.Build.props)).SelectSingleNode('//Version').InnerText
Compress-Archive dist/files/* "dist/MultiSelect-$version.zip"
if ($Install) { Copy-Item dist/files/* $SptDir -Recurse -Force }
Get-ChildItem dist -Recurse -File | Select-Object Length, FullName
