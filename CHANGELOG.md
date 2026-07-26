# Changelog

## 1.0.0

### Features
- 90° four-way rotation (buttons + `R` / `Shift+R`)
- Zoom 25%–400% around **viewport center** (mouse wheel / `+/-`)
- Pan when zoomed (drag)
- Reset / cover-fill for current orientation (double-click / `0`)
- After rotate: **window aspect switches** (landscape ↔ portrait) **and** cover-fill
- Fit window ratio (`H` / button / `Ctrl+double-click` / `Shift+0`)
- Fullscreen via **`F`** only (no extra toolbar button; F11 remains host hook)
- Shortcuts sheet (`?` / `F1`) — dark floating panel
- Decode failure: disable plugin and fall back to built-in VideoViewer
- Store QuickLook (x86): prefer host VideoViewer LAV path

### Packaging
- **full** `.qlplugin` (bundled LAV, ~34MB)
- **slim** `.qlplugin` (no LAV, ~10MB, for Store/official install)
- `build.ps1` / `pack-release.ps1` / `clean-reinstall.ps1`

### Based on
- QL-Win/QuickLook VideoViewer (GPL-3.0)
