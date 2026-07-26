# QuickLook.Plugin.VideoViewerPlus

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)

Windows [QuickLook](https://github.com/QL-Win/QuickLook) 视频预览增强插件：在官方 **VideoViewer**（LAV + WPFMediaKit）之上增加旋转、缩放、全屏与窗口适配。

**当前版本：1.0.0**

## 功能

| 功能 | 操作 |
|------|------|
| 四向旋转 90° | 底栏按钮 / `R` / `Shift+R` / `Ctrl+←→` |
| 缩放 25%–400% | 滚轮（以指针为中心）/ `+/-` / 底栏 |
| 平移 | 放大后左键拖动 |
| 重置缩放/平移 | **双击**画面 / `0` / 重置按钮 |
| 适配预览窗口 | **Ctrl+双击** / `H` / `Shift+0` / 适配按钮 |
| 旋转后自动适配窗口 | 每次旋转后按画面比例调整窗口 |
| 全屏 | `F` / `F11` / 全屏按钮 |
| 快捷键面板 | `?` / `F1` / `?` 按钮 |
| 音量 | `Ctrl+滚轮` / 音量按钮 |
| 解码失败回退 | 错误页可禁用本插件，重启后用内置 VideoViewer |

## 安装

### 方式 A：`.qlplugin`（推荐）

Release 会提供 **两个** 安装包（源码仓库只推一份代码，二进制分完整/精简）：

| 包 | 文件名 | 体积 | 适用 |
|----|--------|------|------|
| **精简 slim** | `…-1.0.0-slim.qlplugin` | 小（无自带 LAV） | **微软商店版 / 官方安装版**（用宿主自带 VideoViewer 的 LAV） |
| **完整 full** | `…-1.0.0.qlplugin` | 大约 +25MB LAV | 便携版、裁剪宿主、或 slim 解码失败时 |

1. 商店用户优先下 **slim**；不行再换 **full**  
2. 本地：`.\pack-release.ps1` 会同时打出两个包  
3. **QuickLook 运行中**选中 `.qlplugin` 按 **空格** → **Install** → 重启  

插件运行时会按顺序找 LAV：`宿主 VideoViewer` → `插件自带目录`。

### 方式 B：微软商店版手动目录

商店版用户插件目录示例：

```text
%LocalAppData%\Packages\21090PaddyXu.QuickLook_*\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.VideoViewerPlus\
```

将 `dist\Release\QuickLook.Plugin.VideoViewerPlus\` 整夹复制过去，或运行：

```powershell
.\clean-reinstall.ps1
```

> 注意：`%AppData%\Roaming\pooi.moe\QuickLook` 在商店版上往往**不是**插件目录。

## 编译

```powershell
# .NET SDK，可编译 net462
.\build.ps1
# 或发版打包
.\pack-release.ps1
```

输出：

- 插件目录：`dist\Release\QuickLook.Plugin.VideoViewerPlus\`
- 安装包：`dist\release\1.0.0\QuickLook.Plugin.VideoViewerPlus-1.0.0.qlplugin`

## 仓库与发版

见 [REPO.md](REPO.md)（仓库命名、LICENSE、首次 push、GitHub Release 步骤）。

建议仓库名：`QuickLook.Plugin.VideoViewerPlus`

## 技术说明

- 目标框架：`net462` WPF 类库  
- 解码：LAVFilters + QuickLook.WPFMediaKit（优先使用宿主内置 VideoViewer 旁的 LAV，兼容商店版 x86）  
- 插件接口：`QuickLook.Common.Plugin.IViewer`  
- `Priority = 0`（内置 VideoViewer 为 -3）  

## 许可

[GPL-3.0](LICENSE)

基于 [QL-Win/QuickLook](https://github.com/QL-Win/QuickLook) 的 `QuickLook.Plugin.VideoViewer` 修改与增强。上游版权归 QL-Win Contributors；本仓库增强部分见提交历史。
