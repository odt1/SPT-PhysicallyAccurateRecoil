#Requires -Version 7.0
<#
.SYNOPSIS
    Builds ODT-PhysicallyAccurateRecoil in Release, runs verification tests, and packages dist/ODT-PhysicallyAccurateRecoil-<Version>.zip.

.DESCRIPTION
    Produces a self-contained release archive containing:
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/ODT-PhysicallyAccurateRecoil.dll
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/ODT-PhysicallyAccurateRecoil.Core.dll
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/overrides/00-base.jsonc
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/overrides/README.txt
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/README.md
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/LICENSE
      - BepInEx/plugins/ODT-PhysicallyAccurateRecoil/NOTICE

    Pass -SptPath when SPT is not in C:\Games\SPT (or set SPT_PATH, or create Spt.User.props).
#>
[CmdletBinding()]
param(
    [string]$SptPath = "",
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$ClientProject = Join-Path $RepoRoot 'Client\PhysicallyAccurateRecoil.Client.csproj'
$TestsProject = Join-Path $RepoRoot 'Tests\PhysicallyAccurateRecoil.Tests.csproj'

# 1. Clean staging and build Release (--no-incremental embeds fresh commit SHA)
$stageDir = Join-Path $RepoRoot 'bin\package'
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }

$extra = @()
if ($SptPath) { $extra += "-p:SptPath=$SptPath" }

& dotnet build $ClientProject -c Release --no-incremental -nologo -v minimal @extra
if ($LASTEXITCODE -ne 0) { throw "Client Release build failed" }

# 2. Run verification & live Harmony target suite
if (-not $SkipTests) {
    $prevSptPath = $env:SPT_PATH
    try {
        if ($SptPath) { $env:SPT_PATH = $SptPath }
        & dotnet run --project $TestsProject -c Release @extra
        if ($LASTEXITCODE -ne 0) { throw "PhysicallyAccurateRecoil.Tests failed" }
    }
    finally {
        $env:SPT_PATH = $prevSptPath
    }
}

# 3. Copy README + LICENSE + NOTICE into staged plugin directory and zip into dist/
$props = & dotnet msbuild $ClientProject -nologo -p:Configuration=Release @extra -getProperty:Version -getProperty:SptPackageSubDir | ConvertFrom-Json
$version = $props.Properties.Version
$pluginStage = Join-Path $stageDir $props.Properties.SptPackageSubDir

# Strip any stray XML docs or PDBs from Release staging
Get-ChildItem $pluginStage -Include '*.pdb', '*.xml' -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force

foreach ($doc in @('README.md', 'LICENSE', 'NOTICE')) {
    $src = Join-Path $RepoRoot $doc
    if (Test-Path $src) { Copy-Item $src -Destination $pluginStage -Force }
}

$requiredFiles = @(
    (Join-Path $pluginStage 'ODT-PhysicallyAccurateRecoil.dll'),
    (Join-Path $pluginStage 'ODT-PhysicallyAccurateRecoil.Core.dll'),
    (Join-Path $pluginStage 'overrides\00-base.jsonc'),
    (Join-Path $pluginStage 'overrides\README.txt'),
    (Join-Path $pluginStage 'README.md'),
    (Join-Path $pluginStage 'LICENSE'),
    (Join-Path $pluginStage 'NOTICE')
)
foreach ($req in $requiredFiles) {
    if (-not (Test-Path $req)) {
        throw "Required release artifact missing from staging directory: $req"
    }
}

$distDir = Join-Path $RepoRoot 'dist'
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$zipPath = Join-Path $distDir "ODT-PhysicallyAccurateRecoil-$version.zip"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

# ZipFile writes '/' separators as the zip spec requires; Compress-Archive writes '\', which some extractors mangle.
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath, [IO.Compression.CompressionLevel]::Optimal, $false)

$stagedDll = Join-Path $pluginStage 'ODT-PhysicallyAccurateRecoil.dll'
$productVer = (Get-Item $stagedDll).VersionInfo.ProductVersion
$sha256 = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($zipPath))).Replace('-', '').ToLowerInvariant()

Write-Host "`nPackaged -> $zipPath"
Write-Host "ProductVersion: $productVer"
Write-Host "SHA-256:        $sha256"
Get-ChildItem $stageDir -Recurse -File | ForEach-Object { '  ' + $_.FullName.Substring($stageDir.Length + 1) }
