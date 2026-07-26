// Copyright © 2017-2026 QL-Win Contributors
// VideoViewerPlus: 旋转 / 缩放 / 平移 / 全屏 / 快捷键提示 / 窗口适配

using QuickLook.Common.Helpers;
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickLook.Plugin.VideoViewer;

public partial class ViewerPanel
{
    // 缩放：25% ~ 400%
    private const double MinZoom = 0.25;
    private const double MaxZoom = 4.0;
    private const double ZoomButtonStep = 0.1;
    private const double ZoomWheelFactor = 1.12;

    private double _metaRotation;
    private int _userRotationSteps; // 0..3，每步 90°
    private double _zoom = 1.0;
    private bool _isPanning;
    private Point _panLastPoint;
    private string _zoomPercentText = "100%";
    private double _naturalWidth = 1280;
    private double _naturalHeight = 720;
    private bool _helpVisible;
    private bool _pluginFullscreen; // 插件侧记录的全屏态（反射宿主 ToggleFullscreen）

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

    private void InitTransformControls()
    {
        buttonRotateLeft.Click += (_, _) => RotateBySteps(-1);
        buttonRotateRight.Click += (_, _) => RotateBySteps(1);
        buttonZoomIn.Click += (_, _) => SetZoom(_zoom + ZoomButtonStep);
        buttonZoomOut.Click += (_, _) => SetZoom(_zoom - ZoomButtonStep);
        buttonResetView.Click += (_, _) => ResetView(resetRotation: true);
        buttonFitWindow.Click += (_, _) => FitPreviewWindow();
        buttonFullscreen.Click += (_, _) => ToggleFullscreen();
        buttonHelp.Click += (_, _) => ToggleHelpOverlay();
        helpOverlay.MouseLeftButtonDown += (_, e) =>
        {
            ToggleHelpOverlay(forceHide: true);
            e.Handled = true;
        };

        // 视频：滚轮缩放；Ctrl+滚轮调音量
        PreviewMouseWheel += ViewerPanel_PreviewMouseWheelUnified;
        PreviewKeyDown += ViewerPanel_PreviewKeyDown;
        videoViewport.MouseLeftButtonDown += VideoViewport_PreviewDoubleClick;
        Focusable = true;

        // 布局变化时若需要按中心缩放，保证中心点有效
        videoViewport.SizeChanged += (_, _) =>
        {
            if (HasVideo && Math.Abs(_zoom - 1.0) < 0.001 &&
                Math.Abs(videoTranslate.X) < 0.5 && Math.Abs(videoTranslate.Y) < 0.5)
            {
                // 保持居中即可
            }
        };
    }

    /// <summary>
    /// 记录片源像素尺寸（旋转适配窗口用）。
    /// </summary>
    public void SetNaturalSize(double width, double height)
    {
        if (width > 1) _naturalWidth = width;
        if (height > 1) _naturalHeight = height;
    }

    private void ViewerPanel_PreviewMouseWheelUnified(object sender, MouseWheelEventArgs e)
    {
        if (HasVideo)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ChangeVolume(e.Delta / 120d * 0.04d);
                e.Handled = true;
                return;
            }

            var factor = e.Delta > 0 ? ZoomWheelFactor : 1.0 / ZoomWheelFactor;
            ZoomAt(e.GetPosition(videoViewport), _zoom * factor);
            e.Handled = true;
            return;
        }

        ChangeVolume(e.Delta / 120d * 0.04d);
        e.Handled = true;
    }

    private void ViewerPanel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!HasVideo && e.Key is not (Key.F1 or Key.Oem2 or Key.Divide)) return;

        switch (e.Key)
        {
            case Key.F when HasVideo:
            case Key.F11 when HasVideo:
                ToggleFullscreen();
                e.Handled = true;
                break;
            case Key.F1:
            case Key.Oem2: // ?
                ToggleHelpOverlay();
                e.Handled = true;
                break;
            case Key.Escape:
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
                break;
            case Key.Left when HasVideo && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control:
                RotateBySteps(-1);
                e.Handled = true;
                break;
            case Key.Right when HasVideo && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control:
                RotateBySteps(1);
                e.Handled = true;
                break;
            case Key.OemPlus when HasVideo:
            case Key.Add when HasVideo:
                SetZoom(_zoom + ZoomButtonStep);
                e.Handled = true;
                break;
            case Key.OemMinus when HasVideo:
            case Key.Subtract when HasVideo:
                SetZoom(_zoom - ZoomButtonStep);
                e.Handled = true;
                break;
            case Key.D0 when HasVideo:
            case Key.NumPad0 when HasVideo:
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                    FitPreviewWindow();
                else
                    ResetView(resetRotation: false);
                e.Handled = true;
                break;
            case Key.R when HasVideo:
                RotateBySteps((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                e.Handled = true;
                break;
            case Key.H when HasVideo:
                FitPreviewWindow();
                e.Handled = true;
                break;
        }
    }

    private void VideoViewport_PreviewDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (!HasVideo || e.ClickCount != 2) return;

        // 双击：重置缩放/平移；Ctrl+双击：适配预览窗口
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            FitPreviewWindow();
        else
            ResetView(resetRotation: false);

        e.Handled = true;
    }

    private void ApplyMetaRotation(double rotationDegrees)
    {
        _metaRotation = NormalizeDegrees(rotationDegrees);
        _userRotationSteps = 0;
        _zoom = 1.0;
        ApplyTransforms(resetTranslate: true);
    }

    private void RotateBySteps(int steps)
    {
        if (!HasVideo) return;
        _userRotationSteps = (_userRotationSteps + steps) % 4;
        if (_userRotationSteps < 0) _userRotationSteps += 4;
        // 旋转后以画面中心归位，并按显示比例适配窗口
        ApplyTransforms(resetTranslate: true);
        FitPreviewWindow();
    }

    private void SetZoom(double zoom)
    {
        if (!HasVideo) return;
        if (videoViewport.ActualWidth < 1 || videoViewport.ActualHeight < 1)
        {
            _zoom = Clamp(zoom, MinZoom, MaxZoom);
            ApplyTransforms(resetTranslate: false);
            return;
        }

        ZoomAt(new Point(videoViewport.ActualWidth / 2, videoViewport.ActualHeight / 2), zoom);
    }

    /// <summary>
    /// 以视口坐标点为锚点缩放。使用 TransformToVisual 计入 RenderTransformOrigin，避免往角落偏。
    /// </summary>
    private void ZoomAt(Point viewportPoint, double newZoom)
    {
        if (!HasVideo) return;
        newZoom = Clamp(newZoom, MinZoom, MaxZoom);
        if (Math.Abs(newZoom - _zoom) < 0.0001) return;

        Point? localPoint = null;
        try
        {
            // 视口坐标 → 变换宿主局部坐标（含 Origin 0.5,0.5）
            var toLocal = videoViewport.TransformToDescendant(videoTransformHost);
            if (toLocal != null)
                localPoint = toLocal.Transform(viewportPoint);
        }
        catch
        {
            // ignore, fallback below
        }

        _zoom = newZoom;
        ApplyTransforms(resetTranslate: false);

        if (localPoint == null)
            return;

        try
        {
            videoTransformHost.UpdateLayout();
            var toViewport = videoTransformHost.TransformToAncestor(videoViewport);
            if (toViewport == null) return;

            var projected = toViewport.Transform(localPoint.Value);
            videoTranslate.X += viewportPoint.X - projected.X;
            videoTranslate.Y += viewportPoint.Y - projected.Y;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private void ResetView(bool resetRotation)
    {
        if (resetRotation)
            _userRotationSteps = 0;
        _zoom = 1.0;
        ApplyTransforms(resetTranslate: true);
    }

    private void ApplyTransforms(bool resetTranslate)
    {
        if (videoRotate == null || videoScale == null || videoTranslate == null)
            return;

        videoRotate.Angle = NormalizeDegrees(_metaRotation + _userRotationSteps * 90);
        videoScale.ScaleX = _zoom;
        videoScale.ScaleY = _zoom;

        if (resetTranslate)
        {
            videoTranslate.X = 0;
            videoTranslate.Y = 0;
        }

        ZoomPercentText = $"{(int)Math.Round(_zoom * 100)}%";
    }

    /// <summary>
    /// 当前旋转下的显示宽高（像素）。
    /// </summary>
    private Size GetDisplayPixelSize()
    {
        var w = _naturalWidth > 1 ? _naturalWidth : 1280;
        var h = _naturalHeight > 1 ? _naturalHeight : 720;
        var steps = ((int)Math.Round((_metaRotation + _userRotationSteps * 90) / 90d) % 4 + 4) % 4;
        if (steps is 1 or 3)
            return new Size(h, w);
        return new Size(w, h);
    }

    /// <summary>
    /// 按当前朝向把预览窗口调到合适大小（不超过桌面 90%）。
    /// </summary>
    private void FitPreviewWindow()
    {
        if (!HasVideo) return;

        ResetView(resetRotation: false);

        var content = GetDisplayPixelSize();
        // 给底栏/边距留一点余量
        content = new Size(content.Width, content.Height + 40);

        var max = GetDesktopDipSize();
        var maxRatio = 0.9;
        var widthRatio = max.Width * maxRatio / Math.Max(1, content.Width);
        var heightRatio = max.Height * maxRatio / Math.Max(1, content.Height);
        var ratio = Math.Min(widthRatio, heightRatio);
        if (ratio > 1) ratio = 1;

        var targetW = Math.Max(320, content.Width * ratio);
        var targetH = Math.Max(240, content.Height * ratio);

        var wnd = Window.GetWindow(this);
        if (wnd == null) return;

        // 以窗口中心为锚缩放
        var cx = wnd.Left + wnd.Width / 2;
        var cy = wnd.Top + wnd.Height / 2;
        wnd.Width = targetW;
        wnd.Height = targetH;
        wnd.Left = cx - targetW / 2;
        wnd.Top = cy - targetH / 2;

        // 同步给 Context，避免后续逻辑读到旧 PreferredSize
        try
        {
            _context.PreferredSize = new Size(targetW, targetH);
        }
        catch
        {
            // ignore
        }
    }

    private static Size GetDesktopDipSize()
    {
        try
        {
            return WindowHelper.GetCurrentDesktopSize();
        }
        catch
        {
            return new Size(
                SystemParameters.WorkArea.Width,
                SystemParameters.WorkArea.Height);
        }
    }

    private void ToggleFullscreen()
    {
        var wnd = Window.GetWindow(this);
        if (wnd == null) return;

        // 优先调用宿主 ViewerWindow.ToggleFullscreen（internal）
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

        // 回退：简单最大化/还原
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

    private void VideoViewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!HasVideo) return;
        if (e.ClickCount >= 2) return; // 双击交给 PreviewDoubleClick

        if (_zoom > 1.001 || Math.Abs(videoTranslate.X) > 0.5 || Math.Abs(videoTranslate.Y) > 0.5)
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
        videoTranslate.X += pos.X - _panLastPoint.X;
        videoTranslate.Y += pos.Y - _panLastPoint.Y;
        _panLastPoint = pos;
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

    private static double NormalizeDegrees(double degrees)
    {
        degrees %= 360d;
        if (degrees < 0) degrees += 360d;
        return degrees;
    }

    private static double Clamp(double value, double min, double max)
    {
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }
}
