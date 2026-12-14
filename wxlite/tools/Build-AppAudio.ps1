[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Destination,
      [Parameter(Mandatory=$true)][string]$BuildDirectory)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\native\app-audio-pilot'
$manifest = Join-Path $root 'Cargo.toml'
$triple = 'x86_64-pc-windows-msvc'
& cargo build --locked --release --bin amc_app_audio --target $triple --target-dir $BuildDirectory --manifest-path $manifest
if ($LASTEXITCODE) { throw 'Nie udało się zbudować sesji dźwięku aplikacji.' }
$metadata = & cargo metadata --format-version 1 --locked --filter-platform $triple --manifest-path $manifest
if ($LASTEXITCODE) { throw 'Brak metadanych zależności dźwięku aplikacji.' }
$packages = ($metadata | ConvertFrom-Json).packages
$notices = [System.Text.StringBuilder]::new()
foreach ($item in $packages | Sort-Object name,version) {
    if (!$item.source) { continue }
    [void]$notices.AppendLine("$($item.name) $($item.version) – $($item.license)")
    if ($item.name -like 'airtandem-*') {
        [void]$notices.AppendLine('See LICENSE-AirTandem.txt')
        continue
    }
    $dir = Split-Path -Parent $item.manifest_path
    $licenses = @(Get-ChildItem -LiteralPath $dir -File | Where-Object { $_.Name -match '^(LICENSE|LICENCE|COPYING|NOTICE)' })
    if (!$licenses.Count) { throw "Brak tekstu licencji dla $($item.name)" }
    foreach ($license in $licenses) {
        [void]$notices.AppendLine([IO.File]::ReadAllText($license.FullName))
    }
}
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
[IO.File]::WriteAllText((Join-Path $Destination 'app-audio-notices.txt'),$notices.ToString())
Copy-Item -LiteralPath (Join-Path $root 'LICENSE-AirTandem') -Destination (Join-Path $Destination 'LICENSE-AirTandem.txt')
Copy-Item -LiteralPath (Join-Path $BuildDirectory "$triple\release\amc_app_audio.exe") -Destination $Destination
