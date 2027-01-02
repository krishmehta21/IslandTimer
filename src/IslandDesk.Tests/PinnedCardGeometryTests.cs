using IslandDesk.Core.Widgets;
using Xunit;

namespace IslandDesk.Tests;

public sealed class PinnedCardGeometryTests
{
    [Fact]
    public void ClampScaleFactor_Enforces60To200Percent_AndSanitizesInvalidValues()
    {
        Assert.Equal(0.6, PinnedCardGeometry.ClampScaleFactor(0.2));
        Assert.Equal(2.0, PinnedCardGeometry.ClampScaleFactor(3.5));
        Assert.Equal(1.25, PinnedCardGeometry.ClampScaleFactor(1.25));
        Assert.Equal(1.0, PinnedCardGeometry.ClampScaleFactor(double.NaN));
        Assert.Equal(1.0, PinnedCardGeometry.ClampScaleFactor(double.PositiveInfinity));
        Assert.Equal(1.0, PinnedCardGeometry.ClampScaleFactor(0.0));
        Assert.Equal(1.0, PinnedCardGeometry.ClampScaleFactor(-1.5));
    }

    [Fact]
    public void StepScaleFactor_RoundsAvoidsDrift_AndClampsBounds()
    {
        Assert.Equal(1.2, PinnedCardGeometry.StepScaleFactor(1.1, 0.1));
        Assert.Equal(0.6, PinnedCardGeometry.StepScaleFactor(0.65, -0.1));
        Assert.Equal(2.0, PinnedCardGeometry.StepScaleFactor(1.95, 0.1));
        Assert.Equal(1.0, PinnedCardGeometry.StepScaleFactor(1.0, double.NaN));
    }

    [Fact]
    public void ComputeScaledSize_ScalesProportionally_AndRespectsCollapsedHeight()
    {
        var normal = PinnedCardGeometry.ComputeScaledSize(360, 420, 1.5, isCollapsed: false);
        Assert.Equal(540, normal.Width, 6);
        Assert.Equal(630, normal.Height, 6);

        var minScale = PinnedCardGeometry.ComputeScaledSize(360, 420, 0.3, isCollapsed: false);
        Assert.Equal(216, minScale.Width, 6);
        Assert.Equal(252, minScale.Height, 6);

        var maxScale = PinnedCardGeometry.ComputeScaledSize(360, 420, 3.0, isCollapsed: false);
        Assert.Equal(720, maxScale.Width, 6);
        Assert.Equal(840, maxScale.Height, 6);

        var collapsed = PinnedCardGeometry.ComputeScaledSize(360, 420, 1.5, isCollapsed: true);
        Assert.Equal(540, collapsed.Width, 6);
        Assert.Equal(PinnedCardGeometry.CollapsedHeightDip, collapsed.Height, 6);
    }

    [Fact]
    public void ApplySnapOrTuck_SnapsWithin20DipTo16DipMargin()
    {
        var leftTop = PinnedCardGeometry.ApplySnapOrTuck(
            x: 18,
            y: 12,
            width: 360,
            height: 420,
            monitorWidth: 1920,
            monitorHeight: 1080);

        Assert.False(leftTop.IsTucked);
        Assert.Equal(0, leftTop.TuckSide);
        Assert.Equal(16, leftTop.X, 6);
        Assert.Equal(16, leftTop.Y, 6);
        Assert.Equal(16, leftTop.UntuckedX, 6);

        var rightBottom = PinnedCardGeometry.ApplySnapOrTuck(
            x: 1920 - 360 - 19,
            y: 1080 - 420 - 5,
            width: 360,
            height: 420,
            monitorWidth: 1920,
            monitorHeight: 1080);

        Assert.False(rightBottom.IsTucked);
        Assert.Equal(1920 - 360 - 16, rightBottom.X, 6);
        Assert.Equal(1080 - 420 - 16, rightBottom.Y, 6);
    }

    [Fact]
    public void ApplySnapOrTuck_TucksAt8DipTriggerWith6DipPeek()
    {
        var leftTuck = PinnedCardGeometry.ApplySnapOrTuck(
            x: -8,
            y: 120,
            width: 360,
            height: 420,
            monitorWidth: 1920,
            monitorHeight: 1080);

        Assert.True(leftTuck.IsTucked);
        Assert.Equal(-1, leftTuck.TuckSide);
        Assert.Equal(-354, leftTuck.X, 6); // -360 + 6 peek
        Assert.Equal(16, leftTuck.UntuckedX, 6);
        Assert.Equal(120, leftTuck.Y, 6);

        var rightTuck = PinnedCardGeometry.ApplySnapOrTuck(
            x: 1920 - 360 + 8,
            y: 120,
            width: 360,
            height: 420,
            monitorWidth: 1920,
            monitorHeight: 1080);

        Assert.True(rightTuck.IsTucked);
        Assert.Equal(1, rightTuck.TuckSide);
        Assert.Equal(1914, rightTuck.X, 6); // 1920 - 6 peek
        Assert.Equal(1920 - 360 - 16, rightTuck.UntuckedX, 6);
    }

    [Fact]
    public void ApplySnapOrTuck_DoesNotSnapOutsideThreshold_AndHandlesZeroOrTinyMonitor()
    {
        var free = PinnedCardGeometry.ApplySnapOrTuck(300, 250, 360, 420, 1920, 1080);
        Assert.False(free.IsTucked);
        Assert.Equal(300, free.X, 6);
        Assert.Equal(250, free.Y, 6);

        var zero = PinnedCardGeometry.ApplySnapOrTuck(double.NaN, double.NegativeInfinity, 360, 420, 0, 0);
        Assert.False(zero.IsTucked);
        Assert.Equal(0, zero.X, 6);
        Assert.Equal(0, zero.Y, 6);

        var tiny = PinnedCardGeometry.ApplySnapOrTuck(20, 20, 360, 420, 200, 180);
        Assert.False(tiny.IsTucked);
        Assert.Equal(0, tiny.X, 6);
        Assert.Equal(0, tiny.Y, 6);
    }

    [Fact]
    public void ClampPositionAndDrag_SanitizeNaNAndInfinity()
    {
        var pos = PinnedCardGeometry.ClampPosition(double.NaN, double.PositiveInfinity, 360, 420, 1920, 1080, 8);
        Assert.True(double.IsFinite(pos.X));
        Assert.True(double.IsFinite(pos.Y));
        Assert.Equal(8, pos.X, 6);
        Assert.Equal(8, pos.Y, 6);

        var dragLeft = PinnedCardGeometry.ClampDuringDrag(-9999, -50, 360, 420, 1920, 1080);
        Assert.Equal(-354, dragLeft.X, 6);
        Assert.Equal(0, dragLeft.Y, 6);

        var dragRight = PinnedCardGeometry.ClampDuringDrag(9999, 9999, 360, 420, 1920, 1080);
        Assert.Equal(1914, dragRight.X, 6);
        Assert.Equal(660, dragRight.Y, 6);
    }

    [Fact]
    public void ComputeInitialPlacement_HandlesNaNSavedCoordsAndRestoresTuck()
    {
        var fromNaN = PinnedCardGeometry.ComputeInitialPlacement(double.NaN, double.NaN, 360, 420, 1920, 1080);
        Assert.False(fromNaN.IsTucked);
        Assert.Equal(1920 - 360 - 24, fromNaN.X, 6);
        Assert.Equal(68, fromNaN.Y, 6);

        var tucked = PinnedCardGeometry.ComputeInitialPlacement(
            savedX: 16,
            savedY: 200,
            width: 360,
            height: 420,
            monitorWidth: 1920,
            monitorHeight: 1080,
            savedIsTucked: true,
            savedTuckSide: -1);
        Assert.True(tucked.IsTucked);
        Assert.Equal(-354, tucked.X, 6);
        Assert.Equal(16, tucked.UntuckedX, 6);
        Assert.Equal(200, tucked.Y, 6);
    }

    [Fact]
    public void RescaleForMonitorChange_PreservesTuckAndClampsUntucked()
    {
        var tucked = new CardPlacement(-354, 200, 16, true, -1);
        var rescaledTucked = PinnedCardGeometry.RescaleForMonitorChange(tucked, 360, 420, 1920, 1080, 1280, 720);
        Assert.True(rescaledTucked.IsTucked);
        Assert.Equal(-354, rescaledTucked.X, 6);
        Assert.Equal(16, rescaledTucked.UntuckedX, 6);
        Assert.True(rescaledTucked.Y <= 300);

        var untucked = new CardPlacement(1400, 600, 1400, false, 0);
        var rescaled = PinnedCardGeometry.RescaleForMonitorChange(untucked, 360, 420, 1920, 1080, 1280, 720);
        Assert.False(rescaled.IsTucked);
        Assert.InRange(rescaled.X, 0, 1280 - 360);
        Assert.InRange(rescaled.Y, 0, 720 - 420);
    }
}
