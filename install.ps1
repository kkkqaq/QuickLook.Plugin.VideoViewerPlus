# 将编译好的 VideoViewerPlus 安装到 QuickLook 用户插件目录
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "dist\Release\QuickLook.Plugin.VideoViewerPlus"

if (-not (Test-Path (Join-Path $src "QuickLook.Plugin.VideoViewerPlus.dll"))) {
    Write-Host "未找到编译产物，先执行 .\build.ps1"
    exit 1
}

# 官方用户数据目录：%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\
$candidates = @(
    (Join-Path $env:APPDATA "pooi.moe\QuickLook\QuickLook.Plugin"),
    (Join-Path $env:LOCALAPPDATA "Programs\QuickLook\QuickLook.Plugin")
)

# 也尝试从运行中的进程找安装目录 / 便携 UserData
$proc = Get-Process -Name "QuickLook" -ErrorAction SilentlyContinue | Select-Object -First 1
if ($proc -and $proc.Path) {
    $appDir = Split-Path $proc.Path
    $candidates = @(
        (Join-Path $appDir "UserData\QuickLook.Plugin"),
        (Join-Path $appDir "QuickLook.Plugin")
    ) + $candidates
}

$targetRoot = $candidates | Where-Object { Test-Path (Split-Path $_ -Parent) -or Test-Path $_ } | Select-Object -First 1
if (-not $targetRoot) {
    $targetRoot = Join-Path $env:APPDATA "pooi.moe\QuickLook\QuickLook.Plugin"
}

$dest = Join-Path $targetRoot "QuickLook.Plugin.VideoViewerPlus"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

Write-Host "安装到: $dest"
if (Get-Process -Name "QuickLook" -ErrorAction SilentlyContinue) {
    Write-Host "检测到 QuickLook 正在运行，建议先退出托盘图标再安装（否则可能复制失败）。"
}

Copy-Item -Path (Join-Path $src "*") -Destination $dest -Recurse -Force
Write-Host "完成。请重启 QuickLook，然后对视频按空格预览。"
