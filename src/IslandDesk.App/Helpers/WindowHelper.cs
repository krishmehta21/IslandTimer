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
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsCaption = 0x00C00000;
    private const int WsThickFrame = 0x00040000;
    private const int WsMinimizeBox = 0x00020000;
    private const int WsMaximizeBox = 0x00010000;
    private const int WsSysMenu = 0x00080000;
    private const int WsBorder = 0x00800000;
    private const int WsDlgFrame = 0x00400000;
    private const int WsExDlgModalFrame = 0x00000001;
    private const int WsExWindowEdge = 0x00000100;
    private const int WsExClientEdge = 0x00000200;
    private const int WsExStaticEdge = 0x00020000;
    private const int WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwcpDoNotRound = 1;
    private const int DwmwcpRound = 2;
    private const uint DwmwaColorNone = 0xFFFFFFFE;

    [StructLayout(LayoutKind.Sequential)]
    public struct PointInt32Native
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MarginsNative
    {
        public int Left, Right, Top, Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MarginsNative pMarInset);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RectNative lpRect);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    public static void SetWindowAlpha(IntPtr hwnd, byte alpha)
    {
        if (hwnd == IntPtr.Zero) return;
        var ex = GetWindowLong(hwnd, GwlExStyle);
        if ((ex & WsExLayered) == 0)
        {
            _ = SetWindowLong(hwnd, GwlExStyle, ex | WsExLayered);
        }
        _ = SetLayeredWindowAttributes(hwnd, 0, alpha, LwaAlpha);
    }

    public static void ApplyClippedRoundRectFromTopCenter(IntPtr hwnd, int fullWidthPx, int fullHeightPx, double progress, int cornerRadiusPx)
    {
        if (hwnd == IntPtr.Zero || fullWidthPx <= 0 || fullHeightPx <= 0) return;
        var clamped = Math.Clamp(progress, 0.01, 1.04);
        var w = Math.Max(48, (int)Math.Round(fullWidthPx * (0.45 + 0.55 * Math.Min(1.0, clamped))));
        var h = Math.Max(28, (int)Math.Round(fullHeightPx * Math.Clamp(clamped, 0.08, 1.0)));
        var left = (fullWidthPx - w) / 2;
        var d = Math.Clamp(cornerRadiusPx * 2, 2, Math.Min(w, h));
        var rgn = CreateRoundRectRgn(left, 0, left + w + 1, h + 1, d, d);
        if (rgn != IntPtr.Zero)
        {
            _ = SetWindowRgn(hwnd, rgn, true);
        }
    }

    public static double SpringEaseOut(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        // Smooth damped spring ease-out with subtle iOS Dynamic Island settle (no harsh bounce).
        return 1.0 - Math.Pow(1.0 - t, 3.0) * Math.Cos(t * Math.PI * 0.45);
    }

    public static double EaseInCubic(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return t * t * t;
    }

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

    private static (float Damping, TimeSpan Period, int FadeMs) GetSpringParams(MotionLevel motion) =>
        motion switch
        {
            MotionLevel.Calm => (0.80f, TimeSpan.FromMilliseconds(56), 220),
            MotionLevel.Lively => (0.64f, TimeSpan.FromMilliseconds(34), 130),
            _ => (0.72f, TimeSpan.FromMilliseconds(42), 160) // Normal: crisp iOS Dynamic Island overshoot + settle
        };

    public static void AnimateSpringMorphIn(UIElement element, MotionLevel motion, double anchorHeightDip = 40)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Opacity));
            visual.StopAnimation(nameof(visual.Scale));
            visual.StopAnimation("Translation");
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var (damping, period, fadeMs) = GetSpringParams(motion);
        var compositor = visual.Compositor;

        var width = element.RenderSize.Width > 10 ? element.RenderSize.Width : 352.0;
        // Top-center anchor so card physically grows OUT of the Island pill above it.
        visual.CenterPoint = new Vector3((float)(width / 2.0), 0f, 0f);

        var startY = -(float)Math.Max(16.0, anchorHeightDip * 0.65);

        visual.Scale = new Vector3(0.58f, 0.22f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.DampingRatio = damping;
        scaleSpring.Period = period;
        scaleSpring.FinalValue = Vector3.One;

        var transSpring = compositor.CreateSpringVector3Animation();
        transSpring.DampingRatio = damping;
        transSpring.Period = period;
        transSpring.FinalValue = Vector3.Zero;

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(fadeMs);

        visual.StartAnimation(nameof(visual.Scale), scaleSpring);
        visual.StartAnimation("Translation", transSpring);
        visual.StartAnimation(nameof(visual.Opacity), fade);
    }

    public static void AnimateSpringMorphOut(UIElement element, MotionLevel motion, double anchorHeightDip, Action onComplete)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Opacity));
            visual.StopAnimation(nameof(visual.Scale));
            visual.StopAnimation("Translation");
            visual.Opacity = 0f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            onComplete();
            return;
        }

        var (damping, period, fadeMs) = GetSpringParams(motion);
        var compositor = visual.Compositor;

        var width = element.RenderSize.Width > 10 ? element.RenderSize.Width : 352.0;
        visual.CenterPoint = new Vector3((float)(width / 2.0), 0f, 0f);

        var targetY = -(float)Math.Max(16.0, anchorHeightDip * 0.65);

        var batch = compositor.CreateScopedBatch(Microsoft.UI.Composition.CompositionBatchTypes.Animation);

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.InsertKeyFrame(1f, new Vector3(0.58f, 0.22f, 1f),
            compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(0.9f, 0.3f)));
        scaleAnim.Duration = TimeSpan.FromMilliseconds(Math.Max(120, fadeMs));

        var transAnim = compositor.CreateVector3KeyFrameAnimation();
        transAnim.InsertKeyFrame(1f, new Vector3(0f, targetY, 0f),
            compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(0.9f, 0.3f)));
        transAnim.Duration = TimeSpan.FromMilliseconds(Math.Max(120, fadeMs));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f,
            compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(1f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(Math.Max(100, (int)(fadeMs * 0.85)));

        // Keep unused spring params referenced cleanly if tweaked later.
        _ = damping;
        _ = period;

        visual.StartAnimation(nameof(visual.Scale), scaleAnim);
        visual.StartAnimation("Translation", transAnim);
        visual.StartAnimation(nameof(visual.Opacity), fade);

        batch.Completed += (_, _) => onComplete();
        batch.End();
    }

    public static void AnimatePillSpringScale(UIElement pill, MotionLevel motion, float targetScaleX, float targetScaleY)
    {
        var visual = ElementCompositionPreview.GetElementVisual(pill);
        var size = pill.RenderSize;
        if (size.Width > 0 && size.Height > 0)
        {
            visual.CenterPoint = new Vector3((float)(size.Width / 2.0), (float)(size.Height / 2.0), 0f);
        }

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Scale));
            visual.Scale = new Vector3(targetScaleX, targetScaleY, 1f);
            return;
        }

        var (damping, period, _) = GetSpringParams(motion);
        var spring = visual.Compositor.CreateSpringVector3Animation();
        spring.DampingRatio = damping;
        spring.Period = period;
        spring.FinalValue = new Vector3(targetScaleX, targetScaleY, 1f);
        visual.StartAnimation(nameof(visual.Scale), spring);
    }

    public static void AnimatePillSpringPulse(UIElement pill, MotionLevel motion, float kickScaleX = 1.045f, float kickScaleY = 1.08f)
    {
        if (motion == MotionLevel.Off) return;
        var visual = ElementCompositionPreview.GetElementVisual(pill);
        var size = pill.RenderSize;
        if (size.Width > 0 && size.Height > 0)
        {
            visual.CenterPoint = new Vector3((float)(size.Width / 2.0), (float)(size.Height / 2.0), 0f);
        }

        var (damping, period, _) = GetSpringParams(motion);
        visual.Scale = new Vector3(kickScaleX, kickScaleY, 1f);
        var spring = visual.Compositor.CreateSpringVector3Animation();
        spring.DampingRatio = damping;
        spring.Period = period;
        spring.FinalValue = Vector3.One;
        visual.StartAnimation(nameof(visual.Scale), spring);
    }

    public static void AnimateContentCrossFade(UIElement content, MotionLevel motion)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(content, true);
        var visual = ElementCompositionPreview.GetElementVisual(content);

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Opacity));
            visual.StopAnimation("Translation");
            visual.Opacity = 1f;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var duration = TimeSpan.FromMilliseconds(motion == MotionLevel.Calm ? 200 : (motion == MotionLevel.Lively ? 105 : 140));

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = duration;

        var trans = compositor.CreateVector3KeyFrameAnimation();
        trans.InsertKeyFrame(0f, new Vector3(0f, 5f, 0f));
        trans.InsertKeyFrame(1f, Vector3.Zero, easing);
        trans.Duration = duration;

        visual.StartAnimation(nameof(visual.Opacity), fade);
        visual.StartAnimation("Translation", trans);
    }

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

    private static (float Width, float Height) ResolveVisualSize(UIElement element)
    {
        var width = element.RenderSize.Width;
        var height = element.RenderSize.Height;

        if ((width <= 0 || height <= 0) && element is FrameworkElement fe)
        {
            if (width <= 0 && double.IsFinite(fe.Width) && fe.Width > 0) width = fe.Width;
            if (height <= 0 && double.IsFinite(fe.Height) && fe.Height > 0) height = fe.Height;
            if (width <= 0 && double.IsFinite(fe.ActualWidth) && fe.ActualWidth > 0) width = fe.ActualWidth;
            if (height <= 0 && double.IsFinite(fe.ActualHeight) && fe.ActualHeight > 0) height = fe.ActualHeight;
        }

        return (
            double.IsFinite(width) && width > 0 ? (float)width : 0f,
            double.IsFinite(height) && height > 0 ? (float)height : 0f);
    }

    private static float GetMagicSwooshDamping(MotionLevel motion) =>
        motion switch
        {
            MotionLevel.Calm => 0.80f,
            MotionLevel.Lively => 0.64f,
            _ => 0.72f
        };

    public static void AnimateMagicSwooshIn(UIElement card, double fromDeltaX, double fromDeltaY, MotionLevel motion)
    {
        if (card is null) return;

        ElementCompositionPreview.SetIsTranslationEnabled(card, true);
        var visual = ElementCompositionPreview.GetElementVisual(card);

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Opacity));
            visual.StopAnimation(nameof(visual.Scale));
            visual.StopAnimation("Translation");
            visual.Opacity = 1f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var (w, h) = ResolveVisualSize(card);
        if (w > 0f && h > 0f)
        {
            visual.CenterPoint = new Vector3(w / 2f, h / 2f, 0f);
        }

        var dx = double.IsFinite(fromDeltaX) ? (float)fromDeltaX : 0f;
        var dy = double.IsFinite(fromDeltaY) ? (float)fromDeltaY : 0f;
        var damping = GetMagicSwooshDamping(motion);
        var period = TimeSpan.FromMilliseconds(44);
        var compositor = visual.Compositor;

        // Interrupt any running animations cleanly before starting the spring swoosh-in.
        visual.StopAnimation(nameof(visual.Opacity));
        visual.StopAnimation(nameof(visual.Scale));
        visual.StopAnimation("Translation");

        visual.Scale = new Vector3(0.22f, 0.22f, 1f);
        visual.Properties.InsertVector3("Translation", new Vector3(dx, dy, 0f));
        visual.Opacity = 0f;

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.DampingRatio = damping;
        scaleSpring.Period = period;
        scaleSpring.FinalValue = Vector3.One;

        var transSpring = compositor.CreateSpringVector3Animation();
        transSpring.DampingRatio = damping;
        transSpring.Period = period;
        transSpring.FinalValue = Vector3.Zero;

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(140);

        visual.StartAnimation(nameof(visual.Scale), scaleSpring);
        visual.StartAnimation("Translation", transSpring);
        visual.StartAnimation(nameof(visual.Opacity), fade);
    }

    public static void AnimateMagicSwooshOut(UIElement card, double toDeltaX, double toDeltaY, MotionLevel motion, Action onComplete)
    {
        if (card is null)
        {
            onComplete?.Invoke();
            return;
        }

        ElementCompositionPreview.SetIsTranslationEnabled(card, true);
        var visual = ElementCompositionPreview.GetElementVisual(card);

        if (motion == MotionLevel.Off)
        {
            visual.StopAnimation(nameof(visual.Opacity));
            visual.StopAnimation(nameof(visual.Scale));
            visual.StopAnimation("Translation");
            visual.Opacity = 0f;
            visual.Scale = Vector3.One;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            onComplete?.Invoke();
            return;
        }

        var (w, h) = ResolveVisualSize(card);
        if (w > 0f && h > 0f)
        {
            visual.CenterPoint = new Vector3(w / 2f, h / 2f, 0f);
        }

        var dx = double.IsFinite(toDeltaX) ? (float)toDeltaX : 0f;
        var dy = double.IsFinite(toDeltaY) ? (float)toDeltaY : 0f;
        var durationMs = motion switch
        {
            MotionLevel.Calm => 210,
            MotionLevel.Lively => 120,
            _ => 165
        };

        var compositor = visual.Compositor;
        var easeInCubic = compositor.CreateCubicBezierEasingFunction(new Vector2(0.32f, 0f), new Vector2(0.67f, 0f));

        // Do not lock frame 0 so calling AnimateMagicSwooshOut mid-flight interrupts smoothly from current pose.
        var batch = compositor.CreateScopedBatch(Microsoft.UI.Composition.CompositionBatchTypes.Animation);

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.InsertKeyFrame(1f, new Vector3(0.22f, 0.22f, 1f), easeInCubic);
        scaleAnim.Duration = TimeSpan.FromMilliseconds(durationMs);

        var transAnim = compositor.CreateVector3KeyFrameAnimation();
        transAnim.InsertKeyFrame(1f, new Vector3(dx, dy, 0f), easeInCubic);
        transAnim.Duration = TimeSpan.FromMilliseconds(durationMs);

        var fadeAnim = compositor.CreateScalarKeyFrameAnimation();
        fadeAnim.InsertKeyFrame(1f, 0f, easeInCubic);
        fadeAnim.Duration = TimeSpan.FromMilliseconds(Math.Max(90, (int)(durationMs * 0.9)));

        visual.StartAnimation(nameof(visual.Scale), scaleAnim);
        visual.StartAnimation("Translation", transAnim);
        visual.StartAnimation(nameof(visual.Opacity), fadeAnim);

        var completed = false;
        batch.Completed += (_, _) =>
        {
            if (completed) return;
            completed = true;
            onComplete?.Invoke();
        };
        batch.End();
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

    public static void StripWin32Frame(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        var style = GetWindowLong(hwnd, GwlStyle);
        style &= ~(WsCaption | WsThickFrame | WsMinimizeBox | WsMaximizeBox | WsSysMenu | WsBorder | WsDlgFrame);
        style |= WsPopup;
        _ = SetWindowLong(hwnd, GwlStyle, style);

        var exStyle = GetWindowLong(hwnd, GwlExStyle);
        exStyle &= ~(WsExDlgModalFrame | WsExWindowEdge | WsExClientEdge | WsExStaticEdge);
        _ = SetWindowLong(hwnd, GwlExStyle, exStyle);

        var margins = new MarginsNative { Left = 0, Right = 0, Top = 0, Bottom = 0 };
        try { _ = DwmExtendFrameIntoClientArea(hwnd, ref margins); } catch { }

        ApplyDwmCornerPreference(hwnd, round: false);

        _ = SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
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
            var noCaption = DwmwaColorNone;
            _ = DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref noCaption, sizeof(uint));
        }
        catch
        {
            // Ignore on older Windows 10 builds.
        }
    }

    public static void ApplyPillRegionFromWindowRect(IntPtr hwnd, double cornerRadiusDip)
    {
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var wr)) return;
        var w = wr.Right - wr.Left;
        var h = wr.Bottom - wr.Top;
        var r = (int)Math.Round(cornerRadiusDip * GetDpiScale(hwnd));
        ApplyPillRegion(hwnd, w, h, r);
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
        // CreateRoundRectRgn excludes the bottom/right boundary pixel, so pass widthPx+1 / heightPx+1.
        var rgn = CreateRoundRectRgn(0, 0, widthPx + 1, heightPx + 1, diameter, diameter);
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
