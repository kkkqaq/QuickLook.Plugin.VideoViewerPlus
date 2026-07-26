# Clean reinstall VideoViewerPlus into Microsoft Store QuickLook user plugin folder
$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$src = "G:\AI\QuickLook\dist\Release\QuickLook.Plugin.VideoViewerPlus"
$dstRoot = Join-Path $env:LOCALAPPDATA "Packages\21090PaddyXu.QuickLook_egxr34yet59cg\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin"
$dst = Join-Path $dstRoot "QuickLook.Plugin.VideoViewerPlus"

if (-not (Test-Path (Join-Path $src "QuickLook.Plugin.VideoViewerPlus.dll"))) {
    Write-Host "[FAIL] Build output missing. Run:"
    Write-Host "  dotnet build G:\AI\QuickLook\QuickLook.VideoViewerPlus.sln -c Release"
    exit 1
}

Write-Host "[1/4] Stop QuickLook..."
Get-Process QuickLook -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

if (Test-Path $dst) {
    Write-Host "[2/4] Remove old plugin:"
    Write-Host "  $dst"
    Remove-Item $dst -Recurse -Force
} else {
    Write-Host "[2/4] No old plugin folder (ok)"
}

Get-ChildItem $dstRoot -Recurse -Filter "*.to_be_deleted" -ErrorAction SilentlyContinue |
    Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "[3/4] Copy new plugin..."
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item (Join-Path $src "*") $dst -Recurse -Force

$dll = Get-Item (Join-Path $dst "QuickLook.Plugin.VideoViewerPlus.dll")
Write-Host "[4/4] Done."
Write-Host "  Target : $dst"
Write-Host "  DLL    : $($dll.Length) bytes, $($dll.LastWriteTime)"
Write-Host ""
Write-Host "Next: start QuickLook, Space on a video."
Write-Host "If still fails, copy the full error text (includes LAVFilterDirectory)."
