using System.Numerics;
using System.Runtime.InteropServices;
using IslandDesk.Core.Settings;
using IslandDesk.Platform.Windows;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.Graphics;
using WinRT.Interop;

namespace IslandDesk.App.Helpers;

public static class WindowHelper
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwcpDoNotRound = 1;
    private const int DwmwcpRound = 2;
    private const uint DwmwaColorNone = 0xFFFFFFFE;

    [StructLayout(LayoutKind.Sequential)]
    public struct PointInt32Native
    {
        public int X;
        public int Y;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

    [DllImport("gdi32.dll")]
    private static extern int CombineRgn(IntPtr hrgnDest, IntPtr hrgnSrc1, IntPtr hrgnSrc2, int fnCombineMode);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out PointInt32Native lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    public static double GetDpiScale(IntPtr hwnd)
    {
        try
        {
            var dpi = GetDpiForWindow(hwnd);
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        catch
        {
            return 1.0;
        }
    }

    public static int ScaleDip(IntPtr hwnd, double dip) =>
        (int)Math.Ceiling(dip * GetDpiScale(hwnd));

    public static void AnimateEntrance(UIElement element, MotionLevel motion, float fromScale = 0.96f, float fromOffsetY = -6f)
    {
        if (motion == MotionLevel.Off) return;

        var durationMs = motion switch
        {
            MotionLevel.Calm => 280,
            MotionLevel.Lively => 150,
            _ => 210
        };

        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var duration = TimeSpan.FromMilliseconds(durationMs);

        var size = element.RenderSize;
        if (size.Width > 0 && size.Height > 0)
        {
            visual.CenterPoint = new Vector3((float)(size.Width / 2.0), (float)(size.Height / 2.0), 0f);
        }

        // Use Translation (additive) instead of Offset so StackPanel/Grid layout position is never overridden!
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(0f, 0f);
        opacityAnim.InsertKeyFrame(1f, 1f, easing);
        opacityAnim.Duration = duration;

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.InsertKeyFrame(0f, new Vector3(fromScale, fromScale, 1f));
        scaleAnim.InsertKeyFrame(1f, Vector3.One, easing);
        scaleAnim.Duration = duration;

        var translationAnim = compositor.CreateVector3KeyFrameAnimation();
        translationAnim.InsertKeyFrame(0f, new Vector3(0f, fromOffsetY, 0f));
        translationAnim.InsertKeyFrame(1f, Vector3.Zero, easing);
        translationAnim.Duration = duration;

        visual.StartAnimation(nameof(visual.Opacity), opacityAnim);
        visual.StartAnimation(nameof(visual.Scale), scaleAnim);
        visual.StartAnimation("Translation", translationAnim);
    }

    public static IntPtr GetHwnd(Window window) => WindowNative.GetWindowHandle(window);

    public static AppWindow GetAppWindow(Window window)
    {
        var hwnd = GetHwnd(window);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        return AppWindow.GetFromWindowId(windowId);
    }

    public static void ConfigureBorderless(AppWindow appWindow)
    {
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
    }

    public static void ApplyDwmRoundCorners(IntPtr hwnd) => ApplyDwmCornerPreference(hwnd, round: true);

    public static void ApplyDwmNoRoundCorners(IntPtr hwnd) => ApplyDwmCornerPreference(hwnd, round: false);

    private static void ApplyDwmCornerPreference(IntPtr hwnd, bool round)
    {
        try
        {
            var preference = round ? DwmwcpRound : DwmwcpDoNotRound;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
            var noBorder = DwmwaColorNone;
            _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref noBorder, sizeof(uint));
        }
        catch
        {
            // Ignore on older Windows 10 builds.
        }
    }

    public static void ApplyCombinedRgn(IntPtr hwnd, IReadOnlyList<(int X, int Y, int Width, int Height, int Radius)> rects)
    {
        if (rects.Count == 0)
        {
            // Empty 1x1 off-screen region so all desktop clicks pass through.
            var empty = CreateRoundRectRgn(0, 0, 1, 1, 0, 0);
            if (empty != IntPtr.Zero) _ = SetWindowRgn(hwnd, empty, true);
            return;
        }

        IntPtr combined = IntPtr.Zero;
        foreach (var (x, y, w, h, r) in rects)
        {
            if (w <= 0 || h <= 0) continue;
            var d = Math.Clamp(r * 2, 2, Math.Min(w, h));
            var part = CreateRoundRectRgn(x, y, x + w, y + h, d, d);
            if (part == IntPtr.Zero) continue;

            if (combined == IntPtr.Zero)
            {
                combined = part;
            }
            else
            {
                _ = CombineRgn(combined, combined, part, 2); // RGN_OR = 2
                _ = DeleteObject(part);
            }
        }

        if (combined != IntPtr.Zero)
        {
            _ = SetWindowRgn(hwnd, combined, true);
        }
    }

    public static void ApplyPillRegion(IntPtr hwnd, int widthPx, int heightPx, int cornerRadiusPx)
    {
        if (widthPx <= 0 || heightPx <= 0) return;
        var diameter = Math.Clamp(cornerRadiusPx * 2, 2, Math.Min(widthPx, heightPx));
        var rgn = CreateRoundRectRgn(0, 0, widthPx, heightPx, diameter, diameter);
        if (rgn != IntPtr.Zero)
        {
            // SetWindowRgn takes ownership of rgn on success.
            _ = SetWindowRgn(hwnd, rgn, true);
        }
    }

    public static MonitorBounds FindMonitorForRect(WindowInteropService interop, int x, int y, int width, int height)
    {
        var monitors = interop.GetAllMonitors();
        if (monitors.Count == 0)
        {
            return new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        }

        var cx = x + width / 2;
        var cy = y + height / 2;
        foreach (var m in monitors)
        {
            if (cx >= m.Left && cx < m.Left + m.Width && cy >= m.Top && cy < m.Top + m.Height)
            {
                return m;
            }
        }

        return monitors[0];
    }

    public static PointInt32 SnapToMonitorEdges(MonitorBounds monitor, int x, int y, int width, int height, int threshold = 16)
    {
        var rightEdge = monitor.Left + monitor.Width - width;
        var bottomEdge = monitor.Top + monitor.Height - height;

        var snappedX = x;
        var snappedY = y;

        if (Math.Abs(x - monitor.Left) <= threshold) snappedX = monitor.Left + 8;
        else if (Math.Abs(x - rightEdge) <= threshold) snappedX = rightEdge - 8;

        if (Math.Abs(y - monitor.Top) <= threshold) snappedY = monitor.Top + 8;
        else if (Math.Abs(y - bottomEdge) <= threshold) snappedY = bottomEdge - 8;

        snappedX = Math.Clamp(snappedX, monitor.Left, Math.Max(monitor.Left, rightEdge));
        snappedY = Math.Clamp(snappedY, monitor.Top, Math.Max(monitor.Top, bottomEdge));

        return new PointInt32(snappedX, snappedY);
    }
}
