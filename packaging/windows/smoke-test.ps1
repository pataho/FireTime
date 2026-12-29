# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
param(
    [Parameter(Mandatory=$true)][string]$Installer,
    [Parameter(Mandatory=$true)][string]$LegacyInstaller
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
    foreach ($file in @('app\FireTime.exe', 'app\FireTime.deps.json', 'app\FireTime.runtimeconfig.json', 'app\hostfxr.dll', 'FireTime.lnk')) {
        if (!(Test-Path (Join-Path $install $file) -PathType Leaf)) { throw "Installed file missing: $file" }
    }
    foreach ($notice in @('LICENSE', 'NOTICE', 'ADDITIONAL_TERMS.md', 'TRADEMARKS.md', 'THIRD_PARTY_NOTICES.md', 'third-party/RESOLVED-PACKAGES.md', 'third-party/skia-harfbuzz-3.119.4/External-Dependency-Info.txt', 'third-party/dotnet-11.0.1/THIRD-PARTY-NOTICES.txt')) {
        $file = Join-Path (Join-Path $install 'licenses') $notice
        if (!(Test-Path $file -PathType Leaf) -or (Get-Item $file).Length -eq 0) { throw "License document missing: $notice" }
    }
    if (Test-Path (Join-Path $install 'app\third-party')) { throw 'Licenses duplicated inside app' }
    $unexpected = @(Get-ChildItem $install -Force | Where-Object {
        $_.Name -notin @('app','licenses','FireTime.lnk','unins000.exe','unins000.dat','unins000.msg') -and
        !($PreserveSentinel -and $_.Name -eq 'user-export.csv')
    })
    if ($unexpected.Count) { throw "Unexpected flat layout entries: $($unexpected.Name -join ', ')" }
    $shell = New-Object -ComObject WScript.Shell
    try {
        $shortcut = $shell.CreateShortcut((Join-Path $install 'FireTime.lnk'))
        if ($shortcut.TargetPath -ne (Join-Path $install 'app\FireTime.exe') -or
            $shortcut.WorkingDirectory -ne (Join-Path $install 'app')) { throw 'Broken application shortcut' }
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
Invoke-Checked $Installer $setupArgs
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
# Also exercise a truly clean installation and removal.
Invoke-Checked $Installer $setupArgs
Assert-Layout $false
Invoke-Checked (Join-Path $install 'unins000.exe') $uninstallArgs
if ((Test-Path $install) -or (Test-Path $prefs)) { throw 'Clean uninstall left application or settings' }
