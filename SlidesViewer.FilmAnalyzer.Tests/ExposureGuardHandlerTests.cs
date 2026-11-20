using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;
using SlidesViewer.FilmAnalyzer.Optimization;
using SlidesViewer.FilmAnalyzer.Optimization.Chains;

namespace SlidesViewer.FilmAnalyzer.Tests;

public class ExposureGuardHandlerTests
{
    [Fact]
    public void Order_ReturnsTwo()
    {
        // Arrange & Act
        var handler = new ExposureGuardHandler();

        // Assert
        Assert.Equal(2, handler.Order);
    }

    [Fact]
    public void Process_SetsExposure_ToMid_OnFirstCall()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0, clipHiG: 0, clipHiB: 0);
        // ExposureRange default is (-1.2, 0.5), Mid = -0.35
        // Handler narrows Min to Mid first, then reads new Mid = 0.075

        // Act
        handler.Handle(context);

        // Assert - ExposureRange = (-0.35, 0.5), Mid = 0.075
        Assert.InRange(context.Adjustments.Exposure.Exposure, 0.07, 0.08);
    }

    [Fact]
    public void Process_ReducesExposureRange_WhenHighlightClippingDetected()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0.01, clipHiG: 0, clipHiB: 0);
        // ExposureRange = (-1.2, 0.5), Mid = -0.35
        // maxClipHi = 0.01 > 0.002 -> ExposureRange.Max = Mid = -0.35

        // Act
        handler.Handle(context);

        // Assert - ExposureRange = (-1.2, -0.35), Mid = -0.775
        Assert.Equal(-1.2, context.ExposureRange.Min);
        Assert.Equal(-0.35, context.ExposureRange.Max);
        Assert.InRange(context.Adjustments.Exposure.Exposure, -0.78, -0.77);
    }

    [Fact]
    public void Process_IncreasesExposureRange_WhenNoHighlightClipping()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0, clipHiG: 0, clipHiB: 0);
        // ExposureRange = (-1.2, 0.5), Mid = -0.35
        // maxClipHi = 0 <= 0.002 -> ExposureRange.Min = Mid = -0.35

        // Act
        handler.Handle(context);

        // Assert - ExposureRange = (-0.35, 0.5), Mid = 0.075
        Assert.Equal(-0.35, context.ExposureRange.Min);
        Assert.Equal(0.5, context.ExposureRange.Max);
        Assert.InRange(context.Adjustments.Exposure.Exposure, 0.07, 0.08);
    }

    [Fact]
    public void Process_LogContainsBisectMessage()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0.01, clipHiG: 0, clipHiB: 0);

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("Exposure"));
        Assert.Contains(context.Log, l => l.Contains("bisect"));
    }

    [Fact]
    public void Process_LogContainsConvergedMessage_WhenSpanBelowThreshold()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0, clipHiG: 0, clipHiB: 0);
        // Narrow the range to below convergence threshold
        context.ExposureRange = new BisectionRange(-0.02, 0.01);
        // Span = 0.03 < 0.04

        // Act
        handler.Handle(context);

        // Assert
        Assert.Contains(context.Log, l => l.Contains("converged"));
    }

    [Fact]
    public void Process_ExposureIsClampedByRangeBounds()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0.5, clipHiG: 0, clipHiB: 0);
        // Large clipping -> ExposureRange.Max = Mid
        // After several iterations exposure would converge toward lower bound

        // Act
        handler.Handle(context);

        // Assert - exposure should be within range bounds
        Assert.InRange(context.Adjustments.Exposure.Exposure, -1.2, 0.5);
    }

    [Fact]
    public void Process_LogContainsClippingValue()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0, clipHiG: 0, clipHiB: 0.012);

        // Act
        handler.Handle(context);

        // Assert
        var logEntry = context.Log.First(l => l.Contains("Exposure"));
        Assert.Contains("clipHi=", logEntry);
    }

    [Fact]
    public void Process_ShadowsNotInvolved_InBisection()
    {
        // Arrange - bisection doesn't consider clipLo, only clipHi
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0, clipHiG: 0, clipHiB: 0);
        context.ShadowAdjusted = true;

        // Act
        handler.Handle(context);

        // Assert - log should not mention clipLo
        var logEntry = context.Log.First(l => l.Contains("Exposure"));
        Assert.DoesNotContain("clipLo=", logEntry);
    }

    [Fact]
    public void Process_BisectionConverges_OverMultipleIterations()
    {
        // Arrange
        var handler = new ExposureGuardHandler();
        var context = CreateContext(clipHiR: 0.05, clipHiG: 0, clipHiB: 0);
        // Persistent clipping -> range narrows toward lower bound

        // Act - simulate multiple iterations
        for (int i = 1; i <= 8; i++)
        {
            context.Iteration = i;
            context.Metrics = new FrameMetrics { ClipHiR = 0.05, ClipHiG = 0, ClipHiB = 0 };
            handler.Handle(context);
        }

        // Assert - range should be very narrow
        Assert.True(context.ExposureRange.Span < 0.01);
    }

    private static OptimizationContext CreateContext(
        double clipHiR, double clipHiG, double clipHiB)
    {
        return new OptimizationContext
        {
            Adjustments = new CaptureOneAdjustments(),
            Metrics = new FrameMetrics
            {
                ClipHiR = clipHiR,
                ClipHiG = clipHiG,
                ClipHiB = clipHiB
            }
        };
    }
}
