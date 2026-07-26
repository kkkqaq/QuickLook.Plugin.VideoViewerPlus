# GitHub 仓库准备清单（v1.0.0）

## 建议仓库名

| 选项 | 说明 |
|------|------|
| **`QuickLook.Plugin.VideoViewerPlus`**（推荐） | 与程序集/插件命名空间一致，搜索清晰 |
| `ql-video-viewer-plus` | 更短，适合个人账号 |
| `quicklook-videoviewer-plus` | 全小写连字符风格 |

**Owner 建议**：个人账号或组织下新建公开仓库。  
**不要** fork 整个 QL-Win/QuickLook 主仓当插件仓；本仓库只放插件与构建脚本，`_ref/` 仅作本地参考（可加入 `.gitignore`）。

## 建库时填写

- **Description**: `QuickLook video plugin with 90° rotate, zoom/pan, fullscreen, fit-window. GPL-3.0.`
- **Topics**: `quicklook`, `quicklook-plugin`, `video`, `wpf`, `windows`
- **License**: GPL-3.0（与上游 VideoViewer 一致，**必须**）
- **README**: 使用本仓库根目录 `README.md`
- **.gitignore**: 已提供（忽略 `dist/`、`_ref/`、bin/obj）

## 首次推送示例

```bash
cd G:/AI/QuickLook
# 若尚未 git init：
git init
git add README.md LICENSE CHANGELOG.md REPO.md .gitignore build.ps1 pack-release.ps1 clean-reinstall.ps1 install.ps1 src QuickLook.VideoViewerPlus.sln
# 不要提交 _ref/ 与 dist/（体积大且含上游完整树）
git commit -m "chore: initial VideoViewerPlus 1.0.0"
git branch -M main
git remote add origin https://github.com/<YOU>/QuickLook.Plugin.VideoViewerPlus.git
git push -u origin main
```

## Release v1.0.0

```powershell
.\pack-release.ps1
# 产物（两个）:
#   dist/release/1.0.0/QuickLook.Plugin.VideoViewerPlus-1.0.0.qlplugin       # full
#   dist/release/1.0.0/QuickLook.Plugin.VideoViewerPlus-1.0.0-slim.qlplugin # slim
```

### 完整包 vs 精简包

| | full | slim |
|--|------|------|
| 内容 | 插件 DLL + MediaInfo + **自带 LAVFilters-x86/x64** | 同上但 **去掉 LAV 目录** |
| 体积 | ~33MB | 明显更小（约少 20–25MB 量级） |
| 解码 | 自带 LAV，不依赖宿主旁是否有 VideoViewer | **依赖** 宿主 `QuickLook.Plugin.VideoViewer\LAVFilters-*` |
| 推荐 | 便携/自定义宿主 | **微软商店 / 官方安装**（默认有内置 VideoViewer） |

**Git 仓库只推源码一份**；GitHub Release **挂两个 asset**，不是两个 git 仓库。

GitHub → Releases → Draft new release：

- Tag: `v1.0.0`
- Title: `VideoViewerPlus 1.0.0`
- Body: 粘贴 `CHANGELOG.md` 中 1.0.0 段落，并写明 slim/full 选用说明
- 上传 **两个** `.qlplugin`

## 用户安装说明（可写在 Release 正文）

1. 安装 [QuickLook](https://github.com/QL-Win/QuickLook)（商店版或 GitHub 版）
2. 下载 `QuickLook.Plugin.VideoViewerPlus-1.0.0.qlplugin`
3. QuickLook 运行中，选中文件按空格 → Install → 重启 QuickLook
4. 视频预览底栏可旋转/缩放；`?` 查看快捷键

## 合规注意

- 上游 QuickLook VideoViewer 为 **GPL-3.0**，本插件是衍生作品，发布源码与二进制均需遵守 GPL-3.0
- Release 中附带 `LICENSE`
- README 中注明 Based on QL-Win/QuickLook
