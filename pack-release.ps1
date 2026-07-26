# Build + pack full & slim .qlplugin for a versioned GitHub Release
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$version = "1.0.0"
$outPlugin = Join-Path $root "dist\Release\QuickLook.Plugin.VideoViewerPlus"
$releaseDir = Join-Path $root "dist\release\$version"
$stagingFull = Join-Path $releaseDir "staging-full"
$stagingSlim = Join-Path $releaseDir "staging-slim"
$qlFull = Join-Path $releaseDir "QuickLook.Plugin.VideoViewerPlus-$version.qlplugin"
$qlSlim = Join-Path $releaseDir "QuickLook.Plugin.VideoViewerPlus-$version-slim.qlplugin"

function New-QlPlugin([string]$sourceDir, [string]$destQlplugin) {
    $zipTmp = "$destQlplugin.zip"
    if (Test-Path $zipTmp) { Remove-Item $zipTmp -Force }
    if (Test-Path $destQlplugin) { Remove-Item $destQlplugin -Force }
    Compress-Archive -Path (Join-Path $sourceDir "*") -DestinationPath $zipTmp -Force
    Move-Item $zipTmp $destQlplugin -Force
}

function Remove-LavJunk([string]$dir) {
    Get-ChildItem $dir -File -ErrorAction SilentlyContinue | Where-Object {
        $_.Length -le 16 -and (
            $_.Name -like "av*.dll" -or $_.Name -like "LAV*" -or
            $_.Name -like "sw*.dll" -or $_.Name -eq "libbluray.dll" -or
            $_.Name -eq "IntelQuickSyncDecoder.dll")
    } | Remove-Item -Force -ErrorAction SilentlyContinue
}

Write-Host "==> Build Release"
dotnet restore ".\QuickLook.VideoViewerPlus.sln"
dotnet build ".\QuickLook.VideoViewerPlus.sln" -c Release --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Copy-Item (Join-Path $root "src\QuickLook.Plugin.VideoViewerPlus\QuickLook.Plugin.Metadata.config") $outPlugin -Force
Copy-Item (Join-Path $root "src\QuickLook.Plugin.VideoViewerPlus\Translations.config") $outPlugin -Force
Remove-LavJunk $outPlugin

New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
if (Test-Path $stagingFull) { Remove-Item $stagingFull -Recurse -Force }
if (Test-Path $stagingSlim) { Remove-Item $stagingSlim -Recurse -Force }

# Full: everything (self-contained LAV for non-Store / portable hosts)
Copy-Item $outPlugin $stagingFull -Recurse -Force
Remove-LavJunk $stagingFull
New-QlPlugin $stagingFull $qlFull

# Slim: drop bundled LAVFilters-* (use host QuickLook.Plugin.VideoViewer LAV)
# Keep MediaInfo natives / WPFMediaKit / EVRPresenter — required by this plugin assembly.
Copy-Item $outPlugin $stagingSlim -Recurse -Force
Remove-LavJunk $stagingSlim
@("LAVFilters-x64", "LAVFilters-x86") | ForEach-Object {
    $p = Join-Path $stagingSlim $_
    if (Test-Path $p) { Remove-Item $p -Recurse -Force }
}
# Optional: drop unused audio midi native for non-Windows
Get-ChildItem $stagingSlim -Filter "*.dylib" -ErrorAction SilentlyContinue | Remove-Item -Force
New-QlPlugin $stagingSlim $qlSlim

# Docs for release folder
Copy-Item (Join-Path $root "README.md") $releaseDir -Force
Copy-Item (Join-Path $root "CHANGELOG.md") $releaseDir -Force
Copy-Item (Join-Path $root "LICENSE") $releaseDir -Force
Copy-Item (Join-Path $root "REPO.md") $releaseDir -Force -ErrorAction SilentlyContinue

$fullSize = (Get-Item $qlFull).Length
$slimSize = (Get-Item $qlSlim).Length
Write-Host ""
Write-Host "Release artifacts (upload BOTH to GitHub Release assets):"
Write-Host ("  FULL  {0,12:N0} bytes  {1}" -f $fullSize, $qlFull)
Write-Host ("  SLIM  {0,12:N0} bytes  {1}" -f $slimSize, $qlSlim)
Write-Host ("  Saved ~{0:N0} bytes vs full" -f ($fullSize - $slimSize))
Write-Host ""
Write-Host "Tag: v$version"
Write-Host "Who should use which:"
Write-Host "  slim  -> Microsoft Store / official install (has built-in VideoViewer LAV)"
Write-Host "  full  -> portable / custom hosts without VideoViewer LAV nearby"
