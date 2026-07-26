# 编译 VideoViewerPlus 插件
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "==> Restore + Build Release"
dotnet restore ".\QuickLook.VideoViewerPlus.sln"
dotnet build ".\QuickLook.VideoViewerPlus.sln" -c Release --no-restore

$out = Join-Path $root "dist\Release\QuickLook.Plugin.VideoViewerPlus"
# 清理 MSBuild Content 误生成到根目录的 1 字节占位文件（真 DLL 在 LAVFilters-* 子目录）
Get-ChildItem $out -File | Where-Object {
    $_.Length -le 16 -and (
        $_.Name -like "av*.dll" -or
        $_.Name -like "LAV*" -or
        $_.Name -like "sw*.dll" -or
        $_.Name -eq "libbluray.dll" -or
        $_.Name -eq "IntelQuickSyncDecoder.dll"
    )
} | Remove-Item -Force -ErrorAction SilentlyContinue

# 打包成商店/官方推荐的 .qlplugin（本质是 zip + Metadata.config）
$qlplugin = Join-Path $root "dist\QuickLook.Plugin.VideoViewerPlus.qlplugin"
$zipTmp = Join-Path $root "dist\QuickLook.Plugin.VideoViewerPlus.zip"
if (Test-Path $qlplugin) { Remove-Item $qlplugin -Force }
if (Test-Path $zipTmp) { Remove-Item $zipTmp -Force }
Compress-Archive -Path (Join-Path $out "*") -DestinationPath $zipTmp -Force
Move-Item $zipTmp $qlplugin -Force

Write-Host ""
Write-Host "Build output: $out"
Write-Host "qlplugin:     $qlplugin"
Write-Host "Install: select .qlplugin in Explorer, press Space, click Install, restart QuickLook."
