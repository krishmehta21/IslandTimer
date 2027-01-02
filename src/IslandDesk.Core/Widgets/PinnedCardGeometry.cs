namespace IslandDesk.Core.Widgets;

public readonly record struct CardPlacement(
    double X,
    double Y,
    double UntuckedX,
    bool IsTucked,
    int TuckSide);

public readonly record struct CardDimensions(
    double Width,
    double Height);

/// <summary>
/// Pure geometry math for pinned desktop widget cards (DIP units, no WinUI dependencies).
/// Handles finite sanitization, bounds clamping, edge-snapping, edge-tucking, and 60%-200% scaling.
/// </summary>
public static class PinnedCardGeometry
{
    public const double EdgeSnapThresholdDip = 20.0;
    public const double EdgeSnapMarginDip = 16.0;
    public const double EdgeTuckTriggerDip = 8.0;
    public const double EdgeTuckPeekDip = 6.0;
    public const double CollapsedHeightDip = 48.0;

    public const double MinScaleFactor = 0.6;
    public const double MaxScaleFactor = 2.0;
    public const double DefaultScaleFactor = 1.0;
    public const double ScaleStep = 0.1;

    public const double MinBaseWidthDip = 240.0;
    public const double MaxBaseWidthDip = 760.0;
    public const double MinBaseHeightDip = 200.0;
    public const double MaxBaseHeightDip = 820.0;

    public const double DefaultWidthDip = 360.0;
    public const double DefaultHeightDip = 420.0;
    public const double DefaultTopOffsetDip = 68.0;
    public const double DefaultRightMarginDip = 24.0;
    public const double DefaultClampMarginDip = 8.0;

    public static double SanitizeFinite(double value, double fallback) =>
        double.IsFinite(value) ? value : fallback;

    public static double SanitizeDpiScale(double dpiScale) =>
        double.IsFinite(dpiScale) && dpiScale > 0.1 ? dpiScale : 1.0;

    public static double ClampScaleFactor(double scaleFactor)
    {
        if (!double.IsFinite(scaleFactor) || scaleFactor <= 0.0)
        {
            return DefaultScaleFactor;
        }

        return Math.Clamp(scaleFactor, MinScaleFactor, MaxScaleFactor);
    }

    public static double StepScaleFactor(double currentScaleFactor, double delta)
    {
        var current = ClampScaleFactor(currentScaleFactor);
        var safeDelta = SanitizeFinite(delta, 0.0);
        return ClampScaleFactor(Math.Round(current + safeDelta, 2));
    }

    public static double ClampBaseWidth(double width) =>
        ClampDimension(width, MinBaseWidthDip, MaxBaseWidthDip, DefaultWidthDip);

    public static double ClampBaseHeight(double height) =>
        ClampDimension(height, MinBaseHeightDip, MaxBaseHeightDip, DefaultHeightDip);

    public static CardDimensions ComputeScaledSize(
        double baseWidth,
        double baseHeight,
        double scaleFactor,
        bool isCollapsed)
    {
        var scale = ClampScaleFactor(scaleFactor);
        var w = ClampBaseWidth(baseWidth) * scale;
        var h = isCollapsed
            ? CollapsedHeightDip
            : ClampBaseHeight(baseHeight) * scale;
        return new CardDimensions(w, h);
    }

    public static (double X, double Y) ClampPosition(
        double x,
        double y,
        double width,
        double height,
        double monitorWidth,
        double monitorHeight,
        double margin = 0.0)
    {
        var monW = SanitizeNonNegative(monitorWidth);
        var monH = SanitizeNonNegative(monitorHeight);
        if (monW <= 0.0 || monH <= 0.0)
        {
            return (0.0, 0.0);
        }

        var safeW = SanitizeNonNegative(width);
        var safeH = SanitizeNonNegative(height);
        var safeMargin = SanitizeNonNegative(margin);

        var maxX = Math.Max(0.0, monW - safeW);
        var maxY = Math.Max(0.0, monH - safeH);

        var minX = Math.Min(safeMargin, maxX);
        var minY = Math.Min(safeMargin, maxY);
        var clampedMaxX = Math.Max(minX, maxX - safeMargin);
        var clampedMaxY = Math.Max(minY, maxY - safeMargin);

        var clampedX = Math.Clamp(SanitizeFinite(x, minX), minX, clampedMaxX);
        var clampedY = Math.Clamp(SanitizeFinite(y, minY), minY, clampedMaxY);
        return (clampedX, clampedY);
    }

    public static CardPlacement ComputeInitialPlacement(
        double? savedX,
        double? savedY,
        double width,
        double height,
        double monitorWidth,
        double monitorHeight,
        bool savedIsTucked = false,
        int savedTuckSide = 0)
    {
        var monW = SanitizeNonNegative(monitorWidth);
        var monH = SanitizeNonNegative(monitorHeight);
        var safeW = SanitizeNonNegative(width);
        var safeH = SanitizeNonNegative(height);

        if (monW <= 0.0 || monH <= 0.0)
        {
            return new CardPlacement(0.0, 0.0, 0.0, false, 0);
        }

        var hasSavedPosition = savedX.HasValue &&
                               savedY.HasValue &&
                               double.IsFinite(savedX.Value) &&
                               double.IsFinite(savedY.Value) &&
                               (savedX.Value > 0.0 || savedY.Value > 0.0);

        double baseX;
        double baseY;
        if (hasSavedPosition)
        {
            (baseX, baseY) = ClampPosition(
                savedX!.Value,
                savedY!.Value,
                safeW,
                safeH,
                monW,
                monH,
                DefaultClampMarginDip);
        }
        else
        {
            var defaultX = Math.Max(EdgeSnapMarginDip, monW - safeW - DefaultRightMarginDip);
            (baseX, baseY) = ClampPosition(
                defaultX,
                DefaultTopOffsetDip,
                safeW,
                safeH,
                monW,
                monH,
                0.0);
        }

        if (savedIsTucked && savedTuckSide != 0 && safeW < monW)
        {
            var side = savedTuckSide < 0 ? -1 : 1;
            var untuckedX = ComputeUntuckedX(side, safeW, monW, EdgeSnapMarginDip);
            var tuckedX = ComputeTuckedX(side, safeW, monW, EdgeTuckPeekDip);
            return new CardPlacement(tuckedX, baseY, untuckedX, true, side);
        }

        return new CardPlacement(baseX, baseY, baseX, false, 0);
    }

    public static (double X, double Y) ClampDuringDrag(
        double x,
        double y,
        double width,
        double height,
        double monitorWidth,
        double monitorHeight,
        double peekDip = EdgeTuckPeekDip)
    {
        var monW = SanitizeNonNegative(monitorWidth);
        var monH = SanitizeNonNegative(monitorHeight);
        if (monW <= 0.0 || monH <= 0.0)
        {
            return (0.0, 0.0);
        }

        var safeW = SanitizeNonNegative(width);
        var safeH = SanitizeNonNegative(height);
        var safePeek = SanitizeNonNegative(peekDip);

        var minX = Math.Min(0.0, -safeW + safePeek);
        var maxX = Math.Max(minX, monW - safePeek);
        var maxY = Math.Max(0.0, monH - safeH);

        var clampedX = Math.Clamp(SanitizeFinite(x, 0.0), minX, maxX);
        var clampedY = Math.Clamp(SanitizeFinite(y, 0.0), 0.0, maxY);
        return (clampedX, clampedY);
    }

    public static double ComputeTuckedX(
        int tuckSide,
        double width,
        double monitorWidth,
        double peekDip = EdgeTuckPeekDip)
    {
        var safeW = SanitizeNonNegative(width);
        var monW = SanitizeNonNegative(monitorWidth);
        var safePeek = SanitizeNonNegative(peekDip);
        return tuckSide < 0
            ? -safeW + safePeek
            : Math.Max(0.0, monW - safePeek);
    }

    public static double ComputeUntuckedX(
        int tuckSide,
        double width,
        double monitorWidth,
        double marginDip = EdgeSnapMarginDip)
    {
        var safeW = SanitizeNonNegative(width);
        var monW = SanitizeNonNegative(monitorWidth);
        var safeMargin = SanitizeNonNegative(marginDip);
        var maxX = Math.Max(0.0, monW - safeW);

        return tuckSide < 0
            ? Math.Clamp(safeMargin, 0.0, maxX)
            : Math.Clamp(monW - safeW - safeMargin, 0.0, maxX);
    }

    public static CardPlacement ApplySnapOrTuck(
        double x,
        double y,
        double width,
        double height,
        double monitorWidth,
        double monitorHeight,
        double snapThreshold = EdgeSnapThresholdDip,
        double snapMargin = EdgeSnapMarginDip,
        double tuckTrigger = EdgeTuckTriggerDip,
        double tuckPeek = EdgeTuckPeekDip)
    {
        var monW = SanitizeNonNegative(monitorWidth);
        var monH = SanitizeNonNegative(monitorHeight);
        if (monW <= 0.0 || monH <= 0.0)
        {
            return new CardPlacement(0.0, 0.0, 0.0, false, 0);
        }

        var safeW = SanitizeNonNegative(width);
        var safeH = SanitizeNonNegative(height);
        var safeX = SanitizeFinite(x, 0.0);
        var safeY = SanitizeFinite(y, 0.0);
        var safeThreshold = SanitizeNonNegative(snapThreshold);
        var safeMargin = SanitizeNonNegative(snapMargin);
        var safeTrigger = SanitizeNonNegative(tuckTrigger);
        var safePeek = SanitizeNonNegative(tuckPeek);

        var maxX = Math.Max(0.0, monW - safeW);
        var maxY = Math.Max(0.0, monH - safeH);

        // Snap/clamp Y first since tucking only applies horizontally.
        double finalY;
        if (safeY <= safeThreshold)
        {
            finalY = Math.Clamp(safeMargin, 0.0, maxY);
        }
        else if (Math.Abs((safeY + safeH) - monH) <= safeThreshold)
        {
            finalY = Math.Clamp(monH - safeH - safeMargin, 0.0, maxY);
        }
        else
        {
            finalY = Math.Clamp(safeY, 0.0, maxY);
        }

        // Only engage edge-tuck when the card fits horizontally on the monitor.
        if (safeW < monW)
        {
            if (safeX <= -safeTrigger)
            {
                var untuckedX = ComputeUntuckedX(-1, safeW, monW, safeMargin);
                var tuckedX = ComputeTuckedX(-1, safeW, monW, safePeek);
                return new CardPlacement(tuckedX, finalY, untuckedX, true, -1);
            }

            if (safeX + safeW >= monW + safeTrigger)
            {
                var untuckedX = ComputeUntuckedX(1, safeW, monW, safeMargin);
                var tuckedX = ComputeTuckedX(1, safeW, monW, safePeek);
                return new CardPlacement(tuckedX, finalY, untuckedX, true, 1);
            }
        }

        double finalX;
        if (safeX <= safeThreshold)
        {
            finalX = Math.Clamp(safeMargin, 0.0, maxX);
        }
        else if (Math.Abs((safeX + safeW) - monW) <= safeThreshold)
        {
            finalX = Math.Clamp(monW - safeW - safeMargin, 0.0, maxX);
        }
        else
        {
            finalX = Math.Clamp(safeX, 0.0, maxX);
        }

        return new CardPlacement(finalX, finalY, finalX, false, 0);
    }

    public static CardPlacement RescaleForMonitorChange(
        CardPlacement current,
        double width,
        double height,
        double oldMonitorWidth,
        double oldMonitorHeight,
        double newMonitorWidth,
        double newMonitorHeight)
    {
        var newMonW = SanitizeNonNegative(newMonitorWidth);
        var newMonH = SanitizeNonNegative(newMonitorHeight);
        if (newMonW <= 0.0 || newMonH <= 0.0)
        {
            return new CardPlacement(0.0, 0.0, 0.0, false, 0);
        }

        var safeW = SanitizeNonNegative(width);
        var safeH = SanitizeNonNegative(height);
        var ratioX = double.IsFinite(oldMonitorWidth) && oldMonitorWidth > 100.0
            ? newMonW / oldMonitorWidth
            : 1.0;
        var ratioY = double.IsFinite(oldMonitorHeight) && oldMonitorHeight > 100.0
            ? newMonH / oldMonitorHeight
            : 1.0;

        var (_, clampedY) = ClampPosition(
            0.0,
            SanitizeFinite(current.Y, 0.0) * ratioY,
            safeW,
            safeH,
            newMonW,
            newMonH,
            0.0);

        if (current.IsTucked && current.TuckSide != 0 && safeW < newMonW)
        {
            var side = current.TuckSide < 0 ? -1 : 1;
            var untuckedX = ComputeUntuckedX(side, safeW, newMonW, EdgeSnapMarginDip);
            var tuckedX = ComputeTuckedX(side, safeW, newMonW, EdgeTuckPeekDip);
            return new CardPlacement(tuckedX, clampedY, untuckedX, true, side);
        }

        var (clampedX, _) = ClampPosition(
            SanitizeFinite(current.X, 0.0) * ratioX,
            clampedY,
            safeW,
            safeH,
            newMonW,
            newMonH,
            0.0);

        return new CardPlacement(clampedX, clampedY, clampedX, false, 0);
    }

    private static double ClampDimension(double value, double min, double max, double fallback)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return Math.Clamp(fallback, min, max);
        }

        return Math.Clamp(value, min, max);
    }

    private static double SanitizeNonNegative(double value) =>
        double.IsFinite(value) && value > 0.0 ? value : 0.0;
}
