[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidateSet("public", "test")] [string]$Profile,
    [Parameter(Mandatory)] [string]$PythonRuntime,
    [Parameter(Mandatory)] [string]$OutputDirectory,
    [string]$TidalSitePackages = "",
    [string]$SonosSitePackages = "",
    [string]$AppleMusicSitePackages = "",
    [scriptblock]$BeforeCandidateExecution = $null
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\.."))
$runtime = [IO.Path]::GetFullPath($PythonRuntime)
$output = [IO.Path]::GetFullPath($OutputDirectory)
$temporaryParent = [IO.Path]::GetFullPath((Join-Path $repositoryRoot ".test-tmp"))
$operationRoot = Join-Path $temporaryParent ("bundle-build-" + [guid]::NewGuid().ToString("N"))
$components = Join-Path $operationRoot "components"
$candidate = Join-Path $operationRoot "candidate"
$python = Join-Path $runtime "python.exe"
$bundleTool = Join-Path $repositoryRoot "wxlite\tools\build_bundle.py"
$startupSmokeTool = Join-Path $repositoryRoot "wxlite\tools\Test-AMCBundleStartup.ps1"

if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    throw "Wskazany prywatny runtime nie zawiera python.exe: $runtime"
}
if (Test-Path -LiteralPath $output) {
    throw "Folder docelowy już istnieje; zachowano go bez zmian: $output"
}
$tidalSource = ""
if ($Profile -in @("test", "public")) {
    if ([string]::IsNullOrWhiteSpace($TidalSitePackages)) {
        throw "Odtwarzacz TIDAL wymaga -TidalSitePackages z osobnego venv."
    }
    $tidalSource = [IO.Path]::GetFullPath($TidalSitePackages)
    if (-not (Test-Path -LiteralPath $tidalSource -PathType Container)) {
        throw "Nie istnieje katalog zależności TIDAL: $tidalSource"
    }
}
$sonosSource = ""
if ($Profile -in @("test", "public")) {
    if ([string]::IsNullOrWhiteSpace($SonosSitePackages)) {
        throw "Lokalny Sonos wymaga -SonosSitePackages z osobnego venv."
    }
    $sonosSource = [IO.Path]::GetFullPath($SonosSitePackages)
    if (-not (Test-Path -LiteralPath $sonosSource -PathType Container)) {
        throw "Nie istnieje katalog zależności Sonosa: $sonosSource"
    }
}
$appleMusicSource = ""
if ($Profile -eq "test") {
    if ([string]::IsNullOrWhiteSpace($AppleMusicSitePackages)) {
        throw "Apple Music w AMC Test wymaga -AppleMusicSitePackages z osobnego venv."
    }
    $appleMusicSource = [IO.Path]::GetFullPath($AppleMusicSitePackages)
    if (-not (Test-Path -LiteralPath $appleMusicSource -PathType Container)) {
        throw "Nie istnieje katalog zależności Apple Music: $appleMusicSource"
    }
}
elseif (-not [string]::IsNullOrWhiteSpace($AppleMusicSitePackages)) {
    throw "Profil AMC Public nie przyjmuje zależności Apple Music."
}
function Invoke-Checked {
    param(
        [Parameter(Mandatory)] [string]$FilePath,
        [Parameter(Mandatory)] [string[]]$ArgumentList,
        [Parameter(Mandatory)] [string]$Stage
    )
    & $FilePath @ArgumentList
    if ($LASTEXITCODE -ne 0) {
        throw "$Stage zakończył się kodem $LASTEXITCODE."
    }
}

function Invoke-FullBundleCheck {
    param([Parameter(Mandatory)] [string]$LauncherPath)

    $check = Start-Process -FilePath $LauncherPath `
        -ArgumentList @("--sprawdz-pakiet-pelny-cicho") `
        -WorkingDirectory (Split-Path -Parent $LauncherPath) `
        -Wait -PassThru -WindowStyle Hidden
    try {
        if ($check.ExitCode -ne 0) {
            throw "Pełna kontrola kandydata zakończyła się kodem $($check.ExitCode)."
        }
    }
    finally {
        $check.Dispose()
    }
}

function Invoke-BeforeCandidateExecution {
    param(
        [Parameter(Mandatory)] [string]$Path,
        [Parameter(Mandatory)] [string]$Stage
    )

    if ($null -eq $BeforeCandidateExecution) {
        return
    }
    try {
        & $BeforeCandidateExecution -Path $Path -Stage $Stage
    }
    catch {
        throw "Walidator przed wykonaniem kandydata ($Stage) zakończył się błędem: $($_.Exception.Message)"
    }
}

function Assert-ManifestCoversAllFiles {
    param([Parameter(Mandatory)] [string]$BundleRoot)

    $manifestPath = Join-Path $BundleRoot "bundle-manifest.json"
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $declared = [Collections.Generic.HashSet[string]]::new(
        [StringComparer]::OrdinalIgnoreCase)
    foreach ($relative in @($manifest.files)) {
        [void]$declared.Add(([string]$relative).Replace("\", "/"))
    }
    $unexpected = @(
        Get-ChildItem -LiteralPath $BundleRoot -File -Recurse |
            ForEach-Object {
                $relative = $_.FullName.Substring($BundleRoot.Length + 1).Replace("\", "/")
                if ($relative -ne "bundle-manifest.json" -and -not $declared.Contains($relative)) {
                    $relative
                }
            }
    )
    if ($unexpected.Count -gt 0) {
        $sample = ($unexpected | Select-Object -First 5) -join ", "
        throw "Paczka zawiera pliki nieobjęte manifestem po teście startu: $sample"
    }
}

New-Item -ItemType Directory -Path $components -Force | Out-Null
$buildSucceeded = $false
try {
    $hostOutput = Join-Path $components "host"
    $launcher = Join-Path $components "launcher"
    $updater = Join-Path $components "updater"
    $hostArtifacts = Join-Path $operationRoot "artifacts-host"
    $launcherArtifacts = Join-Path $operationRoot "artifacts-launcher"
    $updaterArtifacts = Join-Path $operationRoot "artifacts-updater"

    Invoke-Checked -FilePath "dotnet" -Stage "Publikowanie samowystarczalnego hosta" -ArgumentList @(
        "publish", (Join-Path $repositoryRoot "src\AccessibleMediaController.LiteHost\AccessibleMediaController.LiteHost.csproj"),
        "-c", "Release", "-r", "win-x64", "--self-contained", "true",
        "--artifacts-path", $hostArtifacts,
        "-p:NuGetAudit=false", "-o", $hostOutput
    )
    if ($Profile -eq "test") {
        Invoke-Checked -FilePath "dotnet" -Stage "Publikowanie odtwarzacza Apple Music" -ArgumentList @(
            "publish", (Join-Path $repositoryRoot "src\AccessibleMediaController.AppleMusicWebHost\AccessibleMediaController.AppleMusicWebHost.csproj"),
            "-c", "Release", "-r", "win-x64", "--self-contained", "true",
            "--artifacts-path", (Join-Path $operationRoot "artifacts-apple-music-web"),
            "-p:NuGetAudit=false", "-o", (Join-Path $hostOutput "apple-music-web")
        )
        Invoke-BeforeCandidateExecution -Path $hostOutput -Stage "components-before-apple-music-web-pipe"
        & (Join-Path $PSScriptRoot "Test-AppleMusicWebPipe.ps1") `
            -Executable (Join-Path $hostOutput "apple-music-web\amc_apple_music_web_host.exe")
    }
    Invoke-Checked -FilePath "dotnet" -Stage "Publikowanie samowystarczalnego uruchamiacza" -ArgumentList @(
        "publish", (Join-Path $repositoryRoot "src\AccessibleMediaController.PythonLauncher\AccessibleMediaController.PythonLauncher.csproj"),
        "-c", "Release", "-r", "win-x64", "--self-contained", "true",
        "--artifacts-path", $launcherArtifacts,
        "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:NuGetAudit=false", "-o", $launcher
    )
    Invoke-Checked -FilePath "dotnet" -Stage "Publikowanie samowystarczalnego aktualizatora" -ArgumentList @(
        "publish", (Join-Path $repositoryRoot "src\AccessibleMediaController.PythonUpdater\AccessibleMediaController.PythonUpdater.csproj"),
        "-c", "Release", "-r", "win-x64", "--self-contained", "true",
        "--artifacts-path", $updaterArtifacts,
        "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:NuGetAudit=false", "-o", $updater
    )

    & (Join-Path $PSScriptRoot "Build-AppAudio.ps1") -Destination $hostOutput -BuildDirectory (Join-Path $operationRoot "artifacts-app-audio")
    $bundleArguments = @(
        $bundleTool,
        "--out", $candidate,
        "--profile", $Profile,
        "--host", $hostOutput,
        "--launcher", $launcher,
        "--updater", $updater,
        "--runtime", $runtime,
        "--clean"
    )
    if ($Profile -in @("test", "public")) {
        $bundleArguments += @("--tidal-site-packages", $tidalSource)
    }
    if ($Profile -in @("test", "public")) {
        $bundleArguments += @("--sonos-site-packages", $sonosSource)
    }
    if ($Profile -eq "test") {
        $bundleArguments += @("--apple-music-site-packages", $appleMusicSource)
    }
    Invoke-Checked -FilePath $python -Stage "Składanie zweryfikowanej paczki" -ArgumentList $bundleArguments

    Invoke-BeforeCandidateExecution -Path $candidate -Stage "candidate-before-first-execution"
    Invoke-FullBundleCheck -LauncherPath (Join-Path $candidate "AMC.exe")
    & $startupSmokeTool -BundleRoot $candidate
    Assert-ManifestCoversAllFiles -BundleRoot $candidate
    Invoke-FullBundleCheck -LauncherPath (Join-Path $candidate "AMC.exe")

    New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force | Out-Null
    Move-Item -LiteralPath $candidate -Destination $output
    $buildSucceeded = $true
    Write-Output "Samowystarczalna paczka gotowa: $output"
}
finally {
    if ($buildSucceeded -and (Test-Path -LiteralPath $operationRoot)) {
        Remove-Item -LiteralPath $operationRoot -Recurse -Force
    }
    elseif (Test-Path -LiteralPath $operationRoot) {
        Write-Warning "Zachowano niezweryfikowaną paczkę do diagnostyki: $operationRoot"
    }
}
