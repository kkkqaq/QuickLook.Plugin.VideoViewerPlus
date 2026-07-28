// Copyright © 2017-2026 QL-Win Contributors
// VideoViewerPlus: 旋转 / 缩放(画面中心) / 平移 / 全屏 / 快捷键 / 窗口适配

using QuickLook.Common.Helpers;
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickLook.Plugin.VideoViewer;

public partial class ViewerPanel
{
    // 缩放范围与步进（始终绕画面中心，不跟光标）
    private const double MinZoom = 0.25;
    private const double MaxZoom = 4.0;
    private const double ZoomButtonStep = 0.1;
    private const double ZoomWheelFactor = 1.12;

    private double _metaRotation;
    private int _userRotationSteps;
    private double _zoom = 1.0;
    private double _panX;
    private double _panY;
    private bool _isPanning;
    private Point _panLastPoint;
    private string _zoomPercentText = "100%";
    private double _naturalWidth = 1280;
    private double _naturalHeight = 720;
    private bool _helpVisible;
    private bool _pluginFullscreen;
    private Window _hostWindow;
    private int _keyboardAttachTries;
    // 必须固定委托实例，否则 RemoveHandler 对不上，快捷键会挂不上或卸不掉
    private KeyEventHandler _hostKeyDownHandler;
    private TextCompositionEventHandler _hostTextInputHandler;

    public string ZoomPercentText
    {
        get => _zoomPercentText;
        private set
        {
            if (value == _zoomPercentText) return;
            _zoomPercentText = value;
            OnPropertyChanged();
        }
    }

    private double CurrentAngleDegrees =>
        NormalizeDegrees(_metaRotation + _userRotationSteps * 90);

    private void InitTransformControls()
    {
        _hostKeyDownHandler = OnHostPreviewKeyDown;
        _hostTextInputHandler = OnHostTextInput;

        buttonRotateLeft.Click += (_, _) => RotateBySteps(-1);
        buttonRotateRight.Click += (_, _) => RotateBySteps(1);
        buttonZoomIn.Click += (_, _) => AdjustZoomByFactor(1 + ZoomButtonStep);
        buttonZoomOut.Click += (_, _) => AdjustZoomByFactor(1 / (1 + ZoomButtonStep));
        buttonResetView.Click += (_, _) => ResetView(resetRotation: true);
        buttonFitWindow.Click += (_, _) => FitPreviewWindow();
        buttonHelp.Click += (_, _) => ToggleHelpOverlay();
        buttonHelpClose.Click += (_, _) => ToggleHelpOverlay(forceHide: true);
        helpOverlay.MouseLeftButtonDown += (_, e) =>
        {
            if (Equals(e.OriginalSource, helpOverlay) || Equals(e.Source, helpOverlay))
            {
                ToggleHelpOverlay(forceHide: true);
                e.Handled = true;
            }
        };
        helpCard.MouseLeftButtonDown += (_, e) => e.Handled = true;

        PreviewMouseWheel += OnPreviewMouseWheel;
        // 控件自身也听一份，避免仅挂宿主失败
        PreviewKeyDown += OnHostPreviewKeyDown;
        Focusable = true;
        videoViewport.Focusable = true;

        Loaded += (_, _) =>
        {
            _keyboardAttachTries = 0;
            AttachHostKeyboard();
        };
        Unloaded += (_, _) => DetachHostKeyboard();
        IsVisibleChanged += (_, e) =>
        {
            if (IsVisible)
            {
                _keyboardAttachTries = 0;
                AttachHostKeyboard();
            }
        };

        videoTransformHost.SizeChanged += (_, _) => RebuildMatrix();
        RebuildMatrix();
    }

    /// <summary>
    /// 把快捷键挂到预览宿主窗口。Loaded 时 Window 可能尚未就绪，需重试。
    /// </summary>
    private void AttachHostKeyboard()
    {
        var w = Window.GetWindow(this);
        if (w == null)
        {
            if (_keyboardAttachTries++ < 30)
                Dispatcher.BeginInvoke(new Action(AttachHostKeyboard), System.Windows.Threading.DispatcherPriority.Loaded);
            return;
        }

        _keyboardAttachTries = 0;
        if (ReferenceEquals(_hostWindow, w))
            return;

        DetachHostKeyboard();
        _hostWindow = w;
        // handledEventsToo=true：F1 等可能已被标记 Handled
        _hostWindow.AddHandler(Keyboard.PreviewKeyDownEvent, _hostKeyDownHandler, true);
        _hostWindow.AddHandler(TextCompositionManager.PreviewTextInputEvent, _hostTextInputHandler, true);
    }

    private void DetachHostKeyboard()
    {
        if (_hostWindow == null) return;
        if (_hostKeyDownHandler != null)
            _hostWindow.RemoveHandler(Keyboard.PreviewKeyDownEvent, _hostKeyDownHandler);
        if (_hostTextInputHandler != null)
            _hostWindow.RemoveHandler(TextCompositionManager.PreviewTextInputEvent, _hostTextInputHandler);
        _hostWindow = null;
    }

    public void SetNaturalSize(double width, double height)
    {
        if (width > 1) _naturalWidth = width;
        if (height > 1) _naturalHeight = height;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (HasVideo)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ChangeVolume(e.Delta / 120d * 0.04d);
            }
            else
            {
                // 始终绕画面中心缩放，不跟光标
                var factor = e.Delta > 0 ? ZoomWheelFactor : 1.0 / ZoomWheelFactor;
                AdjustZoomByFactor(factor);
            }

            e.Handled = true;
            return;
        }

        ChangeVolume(e.Delta / 120d * 0.04d);
        e.Handled = true;
    }

    private void OnHostTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Text is "?" or "？")
        {
            ToggleHelpOverlay();
            e.Handled = true;
        }
    }

    private void OnHostPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key is Key.F1 or Key.Oem2 or Key.Divide)
        {
            ToggleHelpOverlay();
            e.Handled = true;
            return;
        }

        if (key == Key.Escape)
        {
            if (_helpVisible)
            {
                ToggleHelpOverlay(forceHide: true);
                e.Handled = true;
            }
            else if (_pluginFullscreen)
            {
                ToggleFullscreen();
                e.Handled = true;
            }

            return;
        }

        if (!HasVideo) return;

        switch (key)
        {
            case Key.F:
                // 仅 F；F11 留给宿主全局钩子，避免重复切换
                ToggleFullscreen();
                e.Handled = true;
                break;
            case Key.Left when (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control:
                RotateBySteps(-1);
                e.Handled = true;
                break;
            case Key.Right when (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control:
                RotateBySteps(1);
                e.Handled = true;
                break;
            case Key.OemPlus:
            case Key.Add:
                AdjustZoomByFactor(1 + ZoomButtonStep);
                e.Handled = true;
                break;
            case Key.OemMinus:
            case Key.Subtract:
                AdjustZoomByFactor(1 / (1 + ZoomButtonStep));
                e.Handled = true;
                break;
            case Key.D0:
            case Key.NumPad0:
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                    FitPreviewWindow();
                else
                    ResetView(resetRotation: false);
                e.Handled = true;
                break;
            case Key.R:
                RotateBySteps((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                e.Handled = true;
                break;
            case Key.H:
                FitPreviewWindow();
                e.Handled = true;
                break;
        }
    }

    private void VideoViewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!HasVideo) return;

        if (e.ClickCount >= 2)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                FitPreviewWindow();
            else
                ResetView(resetRotation: false);
            e.Handled = true;
            return;
        }

        if (_zoom > 1.001 || Math.Abs(_panX) > 0.5 || Math.Abs(_panY) > 0.5)
        {
            _isPanning = true;
            _panLastPoint = e.GetPosition(videoViewport);
            videoViewport.CaptureMouse();
            e.Handled = true;
        }
    }

    private void VideoViewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning || e.LeftButton != MouseButtonState.Pressed) return;

        var pos = e.GetPosition(videoViewport);
        _panX += pos.X - _panLastPoint.X;
        _panY += pos.Y - _panLastPoint.Y;
        _panLastPoint = pos;
        RebuildMatrix();
        e.Handled = true;
    }

    private void VideoViewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPanning) return;
        _isPanning = false;
        videoViewport.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void VideoViewport_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isPanning) return;
        _isPanning = false;
        if (videoViewport.IsMouseCaptured)
            videoViewport.ReleaseMouseCapture();
    }

    private void ApplyMetaRotation(double rotationDegrees)
    {
        _metaRotation = NormalizeDegrees(rotationDegrees);
        _userRotationSteps = 0;
        // 元数据旋转后同样铺满视口，避免黑边
        Dispatcher.BeginInvoke(new Action(ApplyCoverFillZoom), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void RotateBySteps(int steps)
    {
        if (!HasVideo) return;
        _userRotationSteps = (_userRotationSteps + steps) % 4;
        if (_userRotationSteps < 0) _userRotationSteps += 4;

        // 两步一起做，缺一不可：
        // 1) 按旋转后的画面比例改窗口（横→竖 / 竖→横）
        // 2) FitPreviewWindow 结束时再 cover 铺满，避免只改窗不铺满、或只铺满不改窗
        FitPreviewWindow();
    }

    /// <summary>
    /// 让旋转后的画面铺满视口（cover，裁切溢出），避免 90° 时缩小一大圈只剩中间一条。
    /// 0°/180°：zoom=1 即可铺满；90°/270°：需放大 max(宽高比, 高宽比)。
    /// </summary>
    private void ApplyCoverFillZoom()
    {
        _panX = 0;
        _panY = 0;

        var vw = videoViewport?.ActualWidth ?? 0;
        var vh = videoViewport?.ActualHeight ?? 0;
        if (vw < 1 || vh < 1)
        {
            _zoom = 1.0;
            RebuildMatrix();
            return;
        }

        var quarter = ((int)Math.Round(CurrentAngleDegrees / 90d) % 4 + 4) % 4;
        if (quarter is 1 or 3)
        {
            // 宿主与视口同大的矩形旋转 90° 后，cover 视口需要的最小缩放
            _zoom = Clamp(Math.Max(vw / vh, vh / vw), MinZoom, MaxZoom);
        }
        else
        {
            _zoom = 1.0;
        }

        RebuildMatrix();
    }

    /// <summary>
    /// 绕视口中心缩放；有平移时保持视口中心下的内容点不跳。
    /// </summary>
    private void AdjustZoomByFactor(double factor)
    {
        SetZoom(_zoom * factor);
    }

    private void SetZoom(double zoom)
    {
        if (!HasVideo) return;

        var newZoom = Clamp(zoom, MinZoom, MaxZoom);
        if (Math.Abs(newZoom - _zoom) < 1e-9) return;

        var vw = videoViewport.ActualWidth;
        var vh = videoViewport.ActualHeight;
        if (vw < 1 || vh < 1)
        {
            _zoom = newZoom;
            RebuildMatrix();
            return;
        }

        // 锚点固定为画面中心（不是光标）
        var anchor = new Point(vw * 0.5, vh * 0.5);
        var angle = CurrentAngleDegrees;
        var oldM = BuildMatrix(_zoom, angle, _panX, _panY);

        Point contentPoint;
        if (oldM.HasInverse)
        {
            var inv = oldM;
            inv.Invert();
            contentPoint = inv.Transform(anchor);
        }
        else
        {
            contentPoint = anchor;
        }

        _zoom = newZoom;
        var projected = BuildMatrix(_zoom, angle, _panX, _panY).Transform(contentPoint);
        _panX += anchor.X - projected.X;
        _panY += anchor.Y - projected.Y;
        RebuildMatrix();
    }

    private void ResetView(bool resetRotation)
    {
        if (resetRotation)
            _userRotationSteps = 0;
        // 重置 = 铺满当前朝向，而不是缩回带黑边的 1.0（90° 时 1.0 会显得「缩很多」）
        ApplyCoverFillZoom();
    }

    private Matrix BuildMatrix(double zoom, double angleDegrees, double panX, double panY)
    {
        var w = videoTransformHost?.ActualWidth ?? 0;
        var h = videoTransformHost?.ActualHeight ?? 0;
        if (w < 1) w = videoViewport?.ActualWidth ?? 1;
        if (h < 1) h = videoViewport?.ActualHeight ?? 1;
        if (w < 1) w = 1;
        if (h < 1) h = 1;

        var cx = w * 0.5;
        var cy = h * 0.5;

        var m = Matrix.Identity;
        m.Translate(-cx, -cy);
        m.Scale(zoom, zoom);
        m.Rotate(angleDegrees);
        m.Translate(cx, cy);
        m.Translate(panX, panY);
        return m;
    }

    private void RebuildMatrix()
    {
        if (videoMatrixTransform == null) return;
        videoMatrixTransform.Matrix = BuildMatrix(_zoom, CurrentAngleDegrees, _panX, _panY);
        ZoomPercentText = $"{(int)Math.Round(_zoom * 100)}%";
    }

    private Size GetDisplayPixelSize()
    {
        var w = _naturalWidth > 1 ? _naturalWidth : 1280;
        var h = _naturalHeight > 1 ? _naturalHeight : 720;
        var steps = ((int)Math.Round(CurrentAngleDegrees / 90d) % 4 + 4) % 4;
        return steps is 1 or 3 ? new Size(h, w) : new Size(w, h);
    }

    private void FitPreviewWindow()
    {
        if (!HasVideo) return;

        // 旋转后的「逻辑画面」尺寸（已含 90° 宽高对调）
        var content = GetDisplayPixelSize();
        // 底栏约 36px，不要加得过大导致窗被算得过小
        // 视频底栏两行约 60px，窗口高度预留足一点
        content = new Size(Math.Max(160, content.Width), Math.Max(160, content.Height) + 64);

        var max = GetDesktopDipSize();
        // 尽量占满可用桌面，优先「大」而不是缩成一条
        var widthRatio = max.Width * 0.95 / Math.Max(1, content.Width);
        var heightRatio = max.Height * 0.95 / Math.Max(1, content.Height);
        var ratio = Math.Min(1, Math.Min(widthRatio, heightRatio));

        var targetW = Math.Max(320, content.Width * ratio);
        var targetH = Math.Max(320, content.Height * ratio);

        var wnd = Window.GetWindow(this) ?? _hostWindow;
        if (wnd == null)
        {
            ApplyCoverFillZoom();
            return;
        }

        // 旋转成竖屏时保证窗口真是竖的（宽 < 高），横屏同理
        var quarter = ((int)Math.Round(CurrentAngleDegrees / 90d) % 4 + 4) % 4;
        if (quarter is 1 or 3)
        {
            // 竖屏：若算出来仍是横的，对调
            if (targetW > targetH)
                (targetW, targetH) = (targetH, targetW);
        }
        else
        {
            if (targetH > targetW)
                (targetW, targetH) = (targetH, targetW);
        }

        var cx = wnd.Left + wnd.Width / 2;
        var cy = wnd.Top + wnd.Height / 2;
        wnd.Width = targetW;
        wnd.Height = targetH;
        wnd.Left = cx - targetW / 2;
        wnd.Top = cy - targetH / 2;

        try { _context.PreferredSize = new Size(targetW, targetH); }
        catch { /* ignore */ }

        // 布局完成后再 cover 铺满（竖窗 + 铺满 = 横片转竖后既竖又满）
        Dispatcher.BeginInvoke(new Action(ApplyCoverFillZoom), System.Windows.Threading.DispatcherPriority.Loaded);
        Dispatcher.BeginInvoke(new Action(ApplyCoverFillZoom), System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    private static Size GetDesktopDipSize()
    {
        try { return WindowHelper.GetCurrentDesktopSize(); }
        catch
        {
            return new Size(SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height);
        }
    }

    private void ToggleFullscreen()
    {
        var wnd = Window.GetWindow(this) ?? _hostWindow;
        if (wnd == null) return;

        // 优先走宿主 ViewerWindow.ToggleFullscreen（与 F11 全局钩子同一实现）
        try
        {
            var mi = wnd.GetType().GetMethod(
                "ToggleFullscreen",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi != null)
            {
                mi.Invoke(wnd, null);
                _pluginFullscreen = !_pluginFullscreen;
                return;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }

        // 兼容：宿主无该方法时的简易全屏
        if (wnd.WindowState == WindowState.Maximized && wnd.WindowStyle == WindowStyle.None)
        {
            wnd.WindowStyle = WindowStyle.SingleBorderWindow;
            wnd.WindowState = WindowState.Normal;
            wnd.ResizeMode = ResizeMode.CanResize;
            _pluginFullscreen = false;
        }
        else
        {
            wnd.WindowStyle = WindowStyle.None;
            wnd.ResizeMode = ResizeMode.NoResize;
            wnd.WindowState = WindowState.Maximized;
            _pluginFullscreen = true;
        }
    }

    private void ToggleHelpOverlay(bool forceHide = false)
    {
        if (helpOverlay == null) return;

        if (forceHide || _helpVisible)
        {
            helpOverlay.Visibility = Visibility.Collapsed;
            _helpVisible = false;
        }
        else
        {
            helpOverlay.Visibility = Visibility.Visible;
            _helpVisible = true;
        }
    }

    private static double NormalizeDegrees(double degrees)
    {
        degrees %= 360d;
        if (degrees < 0) degrees += 360d;
        return degrees;
    }

    private static double Clamp(double value, double min, double max) =>
        value < min ? min : value > max ? max : value;
}
