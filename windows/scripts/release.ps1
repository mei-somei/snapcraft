<#
.SYNOPSIS
    Build, package, and hash a Windows release of SnapCraft.

.DESCRIPTION
    Publishes a self-contained single-file SnapCraft.exe (default) or a
    framework-dependent build, stages it under windows/dist/, wraps it in a
    zip with a README stub, and prints SHA-256 hashes ready to paste into a
    GitHub release.

.PARAMETER Version
    Overrides the version string. Defaults to the <Version> in SnapCraft.csproj.

.PARAMETER FrameworkDependent
    Produce a smaller build that requires the .NET 8 Desktop Runtime on the
    target machine, instead of the default self-contained build.

.PARAMETER KeepDist
    Do not wipe windows/dist/ before building. Use on the second invocation
    when producing both self-contained and framework-dependent artifacts
    from the same release run (CI does this).

.EXAMPLE
    windows\scripts\release.ps1

.EXAMPLE
    windows\scripts\release.ps1 -Version 1.0.0 -FrameworkDependent

.EXAMPLE
    windows\scripts\release.ps1 -Version 1.0.0
    windows\scripts\release.ps1 -Version 1.0.0 -FrameworkDependent -KeepDist
#>

[CmdletBinding()]
param(
    [string]$Version = "",
    [switch]$FrameworkDependent,
    [switch]$KeepDist
)

$ErrorActionPreference = "Stop"

$scriptRoot = Split-Path -Parent $PSCommandPath
$winRoot    = Split-Path -Parent $scriptRoot          # windows/
$csproj     = Join-Path $winRoot "SnapCraft\SnapCraft.csproj"
$distDir    = Join-Path $winRoot "dist"

if (-not (Test-Path $csproj)) { throw "csproj not found at $csproj" }

# Version — take from -Version param, else from <Version> in csproj.
if (-not $Version) {
    [xml]$xml = Get-Content $csproj
    $Version = ($xml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).ToString().Trim()
    if (-not $Version) { throw "Could not read <Version> from $csproj" }
}

$mode = if ($FrameworkDependent) { "framework-dependent" } else { "self-contained" }
Write-Host ""
Write-Host "==> Building SnapCraft $Version ($mode)" -ForegroundColor Cyan

if (-not $KeepDist -and (Test-Path $distDir)) { Remove-Item -Recurse -Force $distDir }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

$publishArgs = @(
    "publish", $csproj,
    "-c", "Release",
    "-r", "win-x64",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:Version=$Version",
    "--nologo",
    "-v", "minimal"
)
if ($FrameworkDependent) {
    $publishArgs += "--self-contained"; $publishArgs += "false"
} else {
    $publishArgs += "--self-contained"; $publishArgs += "true"
}

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit $LASTEXITCODE)" }

$publishOut = Join-Path $winRoot "SnapCraft\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\SnapCraft.exe"
if (-not (Test-Path $publishOut)) { throw "SnapCraft.exe not produced at $publishOut" }

$suffix   = if ($FrameworkDependent) { "-fx" } else { "" }
$exeName  = "SnapCraft-$Version$suffix.exe"
$zipName  = "SnapCraft-Windows-$Version$suffix.zip"
$exePath  = Join-Path $distDir $exeName
$zipPath  = Join-Path $distDir $zipName
$readme   = Join-Path $distDir "README.txt"

Copy-Item $publishOut $exePath

$readmeBody = @"
SnapCraft for Windows $Version

Run $exeName to launch. SnapCraft lives in the system tray (viewfinder icon).

Default hot keys:
  Ctrl+Alt+3  Fullscreen
  Ctrl+Alt+4  Selected Area
  Ctrl+Alt+5  Window
  Ctrl+Alt+P  Pin Last

All shortcuts are rebindable in Settings.

Requires Windows 10 build 19041 or newer.
$(if ($FrameworkDependent) { "This build requires the .NET 8 Desktop Runtime: https://dotnet.microsoft.com/download" } else { "Self-contained build - no runtime install required." })
"@

Set-Content -Path $readme -Value $readmeBody -Encoding utf8

Compress-Archive -Path $exePath, $readme -DestinationPath $zipPath -Force

$exeInfo = Get-Item $exePath
$zipInfo = Get-Item $zipPath
$hashExe = (Get-FileHash $exePath -Algorithm SHA256).Hash.ToLower()
$hashZip = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLower()

Write-Host ""
Write-Host "==> Release artifacts staged in $distDir" -ForegroundColor Green
Write-Host ("  {0,-40}  {1,8:N1} MB" -f $exeName, ($exeInfo.Length / 1MB))
Write-Host ("    SHA-256: {0}" -f $hashExe)
Write-Host ("  {0,-40}  {1,8:N1} MB" -f $zipName, ($zipInfo.Length / 1MB))
Write-Host ("    SHA-256: {0}" -f $hashZip)
Write-Host ""
Write-Host "Next steps:" -ForegroundColor Cyan
Write-Host "  git tag win-v$Version && git push origin win-v$Version"
Write-Host "  gh release create win-v$Version `"$exePath`" `"$zipPath`" ``"
Write-Host "    --title `"SnapCraft for Windows $Version`" ``"
Write-Host "    --notes `"...release notes...`""
