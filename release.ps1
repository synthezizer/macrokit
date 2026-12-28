# Makes release\MacroKit-<version>\: the installer, the app as one exe, the source code and checksums. Does not upload anything.
# Needs Inno Setup 6 (jrsoftware.org), installed or unpacked into .\.inno
# The first run downloads Microsoft's .NET runtime packages from nuget.org.
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1; $env:DOTNET_NOLOGO = 1
$dotnet = if (Test-Path "$PSScriptRoot\.sdk\dotnet.exe") { "$PSScriptRoot\.sdk\dotnet.exe" } else { (Get-Command dotnet).Source }
$sdk = Split-Path $dotnet
$inno = "$PSScriptRoot\.inno\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $inno) { throw 'Inno Setup 6 not found' }
$version = ([xml](Get-Content "$PSScriptRoot\src\MacroKit.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not (Select-String -Path "$PSScriptRoot\src\Program.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw "Program.Version and MacroKit.csproj disagree" }

$name = "MacroKit-$version"; $work = "$PSScriptRoot\dist\build"; $out = "$PSScriptRoot\release\$name"
foreach ($folder in $work, $out) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    New-Item -ItemType Directory $folder | Out-Null
}

# the app: one exe
& $dotnet publish "$PSScriptRoot\src\MacroKit.csproj" -c Release -o "$work\app" -v q --self-contained true --artifacts-path "$PSScriptRoot\dist\obj" `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
if ($LASTEXITCODE) { throw 'build failed' }
Copy-Item "$work\app\MacroKit.exe" "$out\$name-Portable.exe"

# all licenses in one file
$licenses = [ordered]@{
    'MacroKit, source code at https://github.com/synthezizer/macrokit' = "$PSScriptRoot\LICENSE"
    'Phosphor icons' = "$PSScriptRoot\src\Assets\glyphs-LICENSE.txt"
    '.NET' = "$sdk\LICENSE.txt"
    '.NET, parts made by others' = "$sdk\ThirdPartyNotices.txt"
}
$text = foreach ($part in $licenses.Keys) { "======== $part ========`n"; Get-Content $licenses[$part] -Raw }
Set-Content "$out\licenses.txt" $text -Encoding utf8

# the installer
& $inno /Qp "/DVersion=$version" "/DExe=$work\app\MacroKit.exe" "/DLicenses=$out\licenses.txt" "/DOut=$out" "$PSScriptRoot\installer.iss"
if ($LASTEXITCODE) { throw 'installer failed' }

# the source code, without anything that was built
$source = "$work\$name-source"
New-Item -ItemType Directory $source | Out-Null
Copy-Item (Get-ChildItem $PSScriptRoot -File -Force) $source
robocopy "$PSScriptRoot\src" "$source\src" /E /XD bin obj /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw 'copying the source failed' }
$global:LASTEXITCODE = 0
Compress-Archive $source "$out\$name-source.zip"

$sums = Get-ChildItem $out -File | ForEach-Object { "$((Get-FileHash $_ -Algorithm SHA256).Hash.ToLower())  $($_.Name)`n" }
Set-Content "$out\SHA256SUMS.txt" ($sums -join '') -NoNewline
Get-ChildItem $out | ForEach-Object { '{0,8:N1} MB  {1}' -f ($_.Length / 1MB), $_.Name }
