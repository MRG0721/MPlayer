# Copyright 2026 MRG0721
# SPDX-License-Identifier: Apache-2.0

[CmdletBinding()]
param(
    [ValidateSet('Release')]
    [string]$Configuration = 'Release',
    [string]$OutputRoot = '',
    [string]$MSBuildPath = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\MPlayer.App\MPlayer.App.csproj'
if (!(Test-Path -LiteralPath $MSBuildPath -PathType Leaf))
{
    throw "MSBuild was not found: $MSBuildPath. Pass -MSBuildPath explicitly."
}

if ([string]::IsNullOrWhiteSpace($OutputRoot))
{
    $OutputRoot = Join-Path $repoRoot 'artifacts'
}

$outputRootFull = [IO.Path]::GetFullPath($OutputRoot)
$projectXml = [xml](Get-Content -Raw -Encoding UTF8 -LiteralPath $projectPath)
$versionValue = @(
    $projectXml.Project.PropertyGroup |
        ForEach-Object { $_.Version } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
) | Select-Object -First 1
$version = [string]$versionValue
if ([string]::IsNullOrWhiteSpace($version))
{
    throw 'Unable to read Version from MPlayer.App.csproj.'
}

$packageName = "MPlayer-$version-win-x64"
$publishRoot = Join-Path $outputRootFull 'publish'
$publishDir = Join-Path $publishRoot $packageName
$zipPath = Join-Path $outputRootFull "$packageName-portable.zip"
$checksumPath = "$zipPath.sha256"

if (Test-Path -LiteralPath $publishDir)
{
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}

New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

$msbuildArgs = @(
    $projectPath
    '/t:Publish'
    '/restore'
    '/m'
    "/p:Configuration=$Configuration"
    '/p:Platform=x64'
    '/p:RuntimeIdentifier=win-x64'
    '/p:SelfContained=true'
    '/p:WindowsAppSDKSelfContained=true'
    '/p:PublishSingleFile=false'
    '/p:PublishTrimmed=false'
    '/p:PublishReadyToRun=false'
    '/p:DebugType=None'
    '/p:DebugSymbols=false'
    "/p:PublishDir=$publishDir\"
    '/p:NuGetAudit=false'
    '/v:minimal'
)

& $MSBuildPath @msbuildArgs
if ($LASTEXITCODE -ne 0)
{
    throw "Self-contained publish failed with exit code $LASTEXITCODE."
}

Get-ChildItem -LiteralPath $publishDir -Recurse -File -Filter '*.pdb' |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }

$dataDirectory = Join-Path $publishDir 'MPlayerData'
if (Test-Path -LiteralPath $dataDirectory)
{
    Remove-Item -LiteralPath $dataDirectory -Recurse -Force
}

Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') `
    -Destination (Join-Path $publishDir 'README.md') -Force

$requiredPaths = @(
    'MPlayer.exe'
    'MPlayer.dll'
    'MPlayer.Engine.dll'
    'MPlayer.deps.json'
    'MPlayer.runtimeconfig.json'
    'coreclr.dll'
    'hostfxr.dll'
    'hostpolicy.dll'
    'App.xbf'
    'MainWindow.xbf'
    'Controls\PlayerBar.xbf'
    'Resources\ControlStyles.xbf'
    'Views\AboutPage.xbf'
    'Views\AppearancePage.xbf'
    'Views\LibraryPage.xbf'
    'Views\LicensesPage.xbf'
    'Views\NowPlayingPage.xbf'
    'Views\SettingsPage.xbf'
    'MPlayer.pri'
    'LICENSE'
    'NOTICE'
    'README.md'
    'THIRD-PARTY-NOTICES'
)

if ($version.Contains('-'))
{
    $requiredPaths += 'Controls\WatermarkOverlay.xbf'
}

foreach ($relativePath in $requiredPaths)
{
    if (!(Test-Path -LiteralPath (Join-Path $publishDir $relativePath)))
    {
        throw "Published package is missing required item: $relativePath"
    }
}

$runtimeConfig = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $publishDir 'MPlayer.runtimeconfig.json'
) | ConvertFrom-Json
$includedFrameworks = @($runtimeConfig.runtimeOptions.includedFrameworks)
if ($null -eq $runtimeConfig.runtimeOptions.includedFrameworks -or $includedFrameworks.Count -eq 0)
{
    throw 'Published output is not self-contained.'
}

$runtimeVersion = [string]$includedFrameworks[0].version
$runtimeNoticeDirectory = Join-Path $publishDir 'THIRD-PARTY-NOTICES'
$runtimeNoticeFiles = @(
    "Microsoft.NETCore.App.Runtime.win-x64-$runtimeVersion-LICENSE.txt"
    "Microsoft.NETCore.App.Runtime.win-x64-$runtimeVersion-THIRD-PARTY-NOTICES.txt"
)
foreach ($noticeFile in $runtimeNoticeFiles)
{
    if (!(Test-Path -LiteralPath (Join-Path $runtimeNoticeDirectory $noticeFile)))
    {
        throw "Published package is missing .NET Runtime notice: $noticeFile"
    }
}

if (Test-Path -LiteralPath $zipPath)
{
    Remove-Item -LiteralPath $zipPath -Force
}

Compress-Archive -LiteralPath $publishDir `
    -DestinationPath $zipPath `
    -CompressionLevel Optimal

$sha256 = [Security.Cryptography.SHA256]::Create()
try
{
    $stream = [IO.File]::OpenRead($zipPath)
    try
    {
        $hash = ([BitConverter]::ToString($sha256.ComputeHash($stream))).Replace('-', '').ToLowerInvariant()
    }
    finally
    {
        $stream.Dispose()
    }
}
finally
{
    $sha256.Dispose()
}

$checksumLine = "$hash *$([IO.Path]::GetFileName($zipPath))"
[IO.File]::WriteAllText(
    $checksumPath,
    $checksumLine + "`n",
    [Text.Encoding]::ASCII)

$publishedFiles = Get-ChildItem -LiteralPath $publishDir -Recurse -File
$zipSizeMb = [Math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 2)
$publishSizeMb = [Math]::Round(
    (($publishedFiles | Measure-Object Length -Sum).Sum) / 1MB,
    2)

Write-Host "Portable package: $zipPath"
Write-Host "Published files: $($publishedFiles.Count)"
Write-Host "Published size: $publishSizeMb MB"
Write-Host "ZIP size: $zipSizeMb MB"
Write-Host "SHA256: $hash"
Write-Host "Checksum: $checksumPath"
