# Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
# SPDX-License-Identifier: GPL-3.0-only
# Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.
param([Parameter(Mandatory=$true)][string]$Installer)
$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\FireTime'
$prefs = Join-Path $env:LOCALAPPDATA 'FireTime'
# Only run in an isolated CI user profile.
if ((Test-Path $install) -or (Test-Path $prefs)) { throw 'Expected a clean CI profile' }
function Invoke-Checked([string]$File, [string[]]$Arguments) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$File exited with $($process.ExitCode)" }
}
$setupArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-')
Invoke-Checked $Installer $setupArgs
if (!(Test-Path (Join-Path $install 'FireTime.exe'))) { throw 'Application missing' }
foreach ($notice in @('LICENSE', 'NOTICE', 'ADDITIONAL_TERMS.md', 'TRADEMARKS.md', 'THIRD_PARTY_NOTICES.md', 'third-party/RESOLVED-PACKAGES.md', 'third-party/skia-harfbuzz/External-Dependency-Info.txt')) {
    $file = Join-Path $install $notice
    if (!(Test-Path $file -PathType Leaf) -or (Get-Item $file).Length -eq 0) { throw "License document missing: $notice" }
}
New-Item -ItemType Directory -Path $prefs | Out-Null
$settings = Join-Path $prefs 'settings.json'
$orphan = Join-Path $prefs ('settings.json.' + [guid]::NewGuid().ToString('N') + '.tmp')
Set-Content -Path $settings -Value '{"PreferredPort":"COM10"}'
Set-Content -Path $orphan -Value 'temporary'
$before = Get-Content -Raw $settings
Invoke-Checked $Installer $setupArgs
if ((Get-Content -Raw $settings) -ne $before) { throw 'Reinstallation changed preferences' }
Invoke-Checked (Join-Path $install 'unins000.exe') @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
if ((Test-Path $install) -or (Test-Path $prefs)) { throw 'Uninstall left application or settings' }
