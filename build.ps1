# Builds MacroKit into .\app for this PC (needs .NET 10 installed). For a version to hand out use release.ps1
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1; $env:DOTNET_NOLOGO = 1
$dotnet = if (Test-Path "$PSScriptRoot\.sdk\dotnet.exe") { "$PSScriptRoot\.sdk\dotnet.exe" } else { 'dotnet' }
if (Test-Path "$PSScriptRoot\app\MacroKit.exe") { & "$PSScriptRoot\app\MacroKit.exe" --quit; Start-Sleep 2 }
& $dotnet publish "$PSScriptRoot\src\MacroKit.csproj" -c Release -o "$PSScriptRoot\app" -v q
if ($LASTEXITCODE) { exit 1 }
