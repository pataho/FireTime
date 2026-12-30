# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
param(
    [Parameter(Mandatory=$true)][string]$Installer,
    [Parameter(Mandatory=$true)][string]$LegacyInstaller,
    [Parameter(Mandatory=$true)][string]$PreviousInstaller
)
$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\FireTime'
$prefs = Join-Path $env:LOCALAPPDATA 'FireTime'
# Only run in an isolated CI user profile.
if ((Test-Path $install) -or (Test-Path $prefs)) { throw 'Expected a clean CI profile' }
function Invoke-Checked([string]$File, [string[]]$Arguments) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$File exited with $($process.ExitCode)" }
}
function Assert-Layout([bool]$PreserveSentinel) {
    foreach ($file in @('FireTime.exe', 'unins000.exe')) {
        if (!(Test-Path (Join-Path $install $file) -PathType Leaf)) { throw "Installed file missing: $file" }
    }
    foreach ($notice in @('LICENSE', 'NOTICE', 'ADDITIONAL_TERMS.md', 'TRADEMARKS.md', 'THIRD_PARTY_NOTICES.md', 'third-party/RESOLVED-PACKAGES.md', 'third-party/skia-harfbuzz-3.119.4/External-Dependency-Info.txt', 'third-party/dotnet-11.0.1/THIRD-PARTY-NOTICES.txt')) {
        $file = Join-Path (Join-Path $install 'licenses') $notice
        if (!(Test-Path $file -PathType Leaf) -or (Get-Item $file).Length -eq 0) { throw "License document missing: $notice" }
    }
    if (Test-Path (Join-Path $install 'app')) { throw 'Old app directory remains' }
    $unexpected = @(Get-ChildItem $install -Force | Where-Object {
        $_.Name -notin @('FireTime.exe','licenses','unins000.exe','unins000.dat','unins000.msg') -and
        !($PreserveSentinel -and $_.Name -eq 'user-export.csv')
    })
    if ($unexpected.Count) { throw "Unexpected flat layout entries: $($unexpected.Name -join ', ')" }
    $shell = New-Object -ComObject WScript.Shell
    try {
        $startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'FireTime.lnk'
        if (!(Test-Path $startMenu -PathType Leaf)) { throw 'Start menu shortcut missing' }
        $shortcut = $shell.CreateShortcut($startMenu)
        if ($shortcut.TargetPath -ne (Join-Path $install 'FireTime.exe') -or
            $shortcut.WorkingDirectory -ne $install) { throw 'Broken application shortcut' }
    } finally { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
}
$setupArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-')
$uninstallArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
# Upgrade the actual published alpha.3 installer, rather than approximating the
# former flat layout with a handful of fake runtime files.
Invoke-Checked $LegacyInstaller $setupArgs
if (!(Test-Path (Join-Path $install 'FireTime.exe'))) { throw 'Legacy installer did not create its flat layout' }
New-Item -ItemType Directory -Path $prefs | Out-Null
$settings = Join-Path $prefs 'settings.json'
$orphan = Join-Path $prefs ('settings.json.' + [guid]::NewGuid().ToString('N') + '.tmp')
$results = Join-Path $prefs 'results.json'
$sentinel = Join-Path $install 'user-export.csv'
Set-Content -Path $settings -Value '{"PreferredPort":"COM10"}'
Set-Content -Path $orphan -Value 'temporary'
Set-Content -Path $results -Value 'preserve result archive'
Set-Content -Path $sentinel -Value 'preserve user export'
$before = Get-Content -Raw $settings
$beforeResults = Get-Content -Raw $results
$beforeExport = Get-Content -Raw $sentinel
Invoke-Checked $Installer $setupArgs
Assert-Layout $true
if ((Get-Content -Raw $settings) -ne $before -or (Get-Content -Raw $results) -ne $beforeResults -or
    (Get-Content -Raw $sentinel) -ne $beforeExport) { throw 'Upgrade changed user data' }
# Model the unpublished app/ preview using its exact previously audited path inventory.
# Its old shortcut and known binaries must go, but an unknown nested file must stay.
$oldApp = Join-Path $install 'app'
New-Item -ItemType Directory $oldApp | Out-Null
Get-Content "$PSScriptRoot/legacy-alpha4-app-files.iss" | ForEach-Object {
    if ($_ -match '^Type: files; Name: "\{app\}\\app\\([^"]+)";') {
        Set-Content (Join-Path $oldApp $Matches[1]) 'old preview runtime marker'
    }
}
Set-Content (Join-Path $install 'FireTime.lnk') 'old preview shortcut marker'
$nested = Join-Path $oldApp 'user-export.csv'
Set-Content $nested 'preserve nested user file'
Invoke-Checked $Installer $setupArgs
if ((Get-Content -Raw $nested).Trim() -ne 'preserve nested user file') { throw 'Preview migration removed user file' }
if (@(Get-ChildItem $oldApp -Force | Where-Object Name -ne 'user-export.csv').Count) { throw 'Preview migration left old binaries' }
Remove-Item $nested
Remove-Item $oldApp
Assert-Layout $true
if ((Get-Content -Raw $settings) -ne $before -or (Get-Content -Raw $results) -ne $beforeResults) {
    throw 'Reinstallation changed preferences or results'
}
Invoke-Checked (Join-Path $install 'unins000.exe') $uninstallArgs
if ((Test-Path $settings) -or (Test-Path $orphan)) { throw 'Uninstall left settings' }
if ((Get-Content -Raw $results) -ne $beforeResults -or (Get-Content -Raw $sentinel) -ne $beforeExport) {
    throw 'Uninstall removed user files'
}
if (@(Get-ChildItem -Force $install | Where-Object Name -ne 'user-export.csv').Count) { throw 'Uninstall left application files' }
Remove-Item $sentinel
Remove-Item $results
Remove-Item $install
Remove-Item $prefs
# Upgrade the actual published Alpha.6 single-file installer to the Beta build.
Invoke-Checked $PreviousInstaller $setupArgs
Assert-Layout $false
New-Item -ItemType Directory -Path $prefs | Out-Null
Set-Content -Path $settings -Value '{"PreferredPort":"COM10","Language":"en","ShowAttemptLabel":true}'
Set-Content -Path $results -Value '{"SchemaVersion":3,"Active":{"Id":"71641202-37a0-4a14-8f25-d22f5be676ec","Name":"Upgrade test","Kind":0,"StartedAt":"2026-12-30T00:00:00Z","EndedAt":null,"Attempts":[{"Number":1,"Lane":1,"LeftMilliseconds":6808,"RightMilliseconds":12814,"FinishedAt":"2026-12-30T00:01:00Z","Mode":10,"DeviceProfileId":"lv-4.70","DeviceModel":"LV 4.70","Label":"Upgrade test"}]},"Archived":[]}'
$beforeSettingsHash = (Get-FileHash $settings).Hash
$beforeResultsHash = (Get-FileHash $results).Hash
Invoke-Checked $Installer $setupArgs
Assert-Layout $false
if ((Get-FileHash $settings).Hash -ne $beforeSettingsHash -or (Get-FileHash $results).Hash -ne $beforeResultsHash) {
    throw 'Alpha.6 upgrade changed existing settings/results bytes'
}
Invoke-Checked (Join-Path $install 'unins000.exe') $uninstallArgs
if ((Test-Path $settings) -or (Get-FileHash $results).Hash -ne $beforeResultsHash) {
    throw 'Beta uninstall removed results or retained settings'
}
Remove-Item $results
Remove-Item $prefs
# Also exercise a truly clean installation and removal.
Invoke-Checked $Installer $setupArgs
Assert-Layout $false
# Exercise cold extraction in an isolated runtime cache, then a second launch.
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $env:RUNNER_TEMP ('FireTime-bundle-test-' + [guid]::NewGuid().ToString('N'))
try {
    Invoke-Checked (Join-Path $install 'FireTime.exe') @('--verify-runtime')
    if (!(Get-ChildItem $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR -Recurse -Filter 'libSkiaSharp.dll')) {
        throw 'Expected native runtime extraction'
    }
    Invoke-Checked (Join-Path $install 'FireTime.exe') @('--verify-runtime')
    Assert-Layout $false
} finally {
    Remove-Item $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item Env:DOTNET_BUNDLE_EXTRACT_BASE_DIR -ErrorAction SilentlyContinue
}
Invoke-Checked (Join-Path $install 'unins000.exe') $uninstallArgs
if ((Test-Path $install) -or (Test-Path $prefs)) { throw 'Clean uninstall left application or settings' }
