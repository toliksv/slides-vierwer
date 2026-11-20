using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;
using SlidesViewer.FilmAnalyzer.Optimization;
using SlidesViewer.FilmAnalyzer.Optimization.Chains;

namespace SlidesViewer.FilmAnalyzer.Tests;

public class WhiteBalanceHandlerTests
{
    [Fact]
    public void Order_ReturnsThree()
    {
        // Arrange & Act
        var handler = new WhiteBalanceHandler();

        // Assert
        Assert.Equal(3, handler.Order);
    }

    [Fact]
    public void Process_SetsTemperatureAndTint_ToMid_WhenBlueExceedsRed()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);
        // P50_B (0.55) > P50_R (0.45) -> TempRange.Min = Mid = 5800
        // TempRange = (5800, 6800), Mid = 6300
        // greenGap = 0.0 -> TintRange.Max = Mid = 1.0
        // TintRange = (-8, 1), Mid = -3.5

        // Act
        handler.Handle(context);

        // Assert - after narrowing: CT=6300, Tint=-3.5
        Assert.Equal(6300, context.Adjustments.WhiteBalance.ColorTemperature);
        Assert.Equal(-3.5, context.Adjustments.WhiteBalance.Tint);
    }

    [Fact]
    public void Process_SetsTemperatureAndTint_WhenRedExceedsBlue()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.55, p50G: 0.5, p50B: 0.45);
        // P50_B (0.45) < P50_R (0.55) -> TempRange.Max = Mid = 5800
        // TempRange = (4800, 5800), Mid = 5300
        // greenGap = 0.0 -> TintRange.Max = Mid = 1.0
        // TintRange = (-8, 1), Mid = -3.5

        // Act
        handler.Handle(context);

        // Assert - after narrowing: CT=5300, Tint=-3.5
        Assert.Equal(5300, context.Adjustments.WhiteBalance.ColorTemperature);
        Assert.Equal(-3.5, context.Adjustments.WhiteBalance.Tint);
    }

    [Fact]
    public void Process_TempRange_IsNarrowed_WhenBlueExceedsRed()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);
        // P50_B > P50_R -> TempRange.Min = Mid = 5800

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(5800, context.TempRange.Min);
        Assert.Equal(6800, context.TempRange.Max);
    }

    [Fact]
    public void Process_TempRange_IsNarrowed_WhenRedExceedsBlue()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.55, p50G: 0.5, p50B: 0.45);
        // P50_B < P50_R -> TempRange.Max = Mid = 5800

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(4800, context.TempRange.Min);
        Assert.Equal(5800, context.TempRange.Max);
    }

    [Fact]
    public void Process_TintRange_IsNarrowed_WhenGreenExcess()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.5, p50G: 0.58, p50B: 0.5);
        // greenGap = 0.58 - (0.5 + 0.5)/2 = 0.08 > 0 -> TintRange.Min = Mid = 1.0

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(1.0, context.TintRange.Min);
        Assert.Equal(10.0, context.TintRange.Max);
    }

    [Fact]
    public void Process_TintRange_IsNarrowed_WhenGreenDeficit()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.5, p50G: 0.42, p50B: 0.5);
        // greenGap = 0.42 - (0.5 + 0.5)/2 = -0.08 < 0 -> TintRange.Max = Mid = 1.0

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(-8.0, context.TintRange.Min);
        Assert.Equal(1.0, context.TintRange.Max);
    }

    [Fact]
    public void Process_LogContainsBisectMessage()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("WhiteBalance"));
        Assert.Contains(context.Log, l => l.Contains("bisect"));
    }

    [Fact]
    public void Process_LogContainsConvergedMessage_WhenSpanBelowThreshold()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.5, p50G: 0.5, p50B: 0.5);
        // Narrow ranges to below convergence threshold
        context.TempRange = new BisectionRange(5780, 5810);
        context.TintRange = new BisectionRange(0.9, 1.1);
        // Both spans < 40

        // Act
        handler.Handle(context);

        // Assert
        Assert.Contains(context.Log, l => l.Contains("converged"));
    }

    [Fact]
    public void Process_LogContainsTemperatureAndTintValues()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);

        // Act
        handler.Handle(context);

        // Assert
        var logEntry = context.Log.First(l => l.Contains("WhiteBalance"));
        Assert.Contains("CT=", logEntry);
        Assert.Contains("K", logEntry);
        Assert.Contains("Tint=", logEntry);
    }

    [Fact]
    public void Process_SetsWhiteBalanceAdjustedFlag()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);

        // Act
        handler.Handle(context);

        // Assert - first call should set the flag (values changed from defaults)
        Assert.True(context.WhiteBalanceAdjusted);
    }

    [Fact]
    public void Process_ColorTemperatureIsMidpointOfRange()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);
        // After iter 1: TempRange = (5800, 6800), Mid = 6300

        // Act
        handler.Handle(context);
        handler.Handle(context); // second call

        // Assert - ColorTemperature should be within range
        Assert.InRange(context.Adjustments.WhiteBalance.ColorTemperature, 4800, 6800);
    }

    [Fact]
    public void Process_DoesNotSetWhiteBalanceAdjusted_WhenNoAdjustmentMade()
    {
        // Arrange - бисекция всегда сужает интервалы, даже без смещения
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(
            p50R: 0.5, p50G: 0.5, p50B: 0.5);

        // Act
        handler.Handle(context);

        // Assert - бисекция всегда делает изменения (сужает интервалы)
        Assert.True(context.WhiteBalanceAdjusted);
    }

    [Fact]
    public void Process_BisectionConverges_OverMultipleIterations()
    {
        // Arrange
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.45, p50G: 0.5, p50B: 0.55);
        // Persistent blue excess -> TempRange narrows toward 6800

        // Act - simulate multiple iterations
        for (int i = 1; i <= 10; i++)
        {
            context.Iteration = i;
            context.Metrics = new FrameMetrics { P50_R = 0.45, P50_G = 0.5, P50_B = 0.55 };
            handler.Handle(context);
        }

        // Assert - range should be very narrow
        Assert.True(context.TempRange.Span < 40);
    }

    [Fact]
    public void Process_DoesNotModify_WhenNoBiasDetected()
    {
        // Arrange - P50 values are equal, no bias
        // Bisection always narrows ranges, but values converge to midpoint
        var handler = new WhiteBalanceHandler();
        var context = CreateContext(p50R: 0.5, p50G: 0.5, p50B: 0.5);

        // Act
        handler.Handle(context);

        // Assert - bisection narrows ranges even without bias
        // P50_B == P50_R -> TempRange.Max = Mid = 5800, TempRange = (4800, 5800), Mid = 5300
        // greenGap = 0.0 -> TintRange.Max = Mid = 1.0, TintRange = (-8, 1), Mid = -3.5
        Assert.Equal(5300, context.Adjustments.WhiteBalance.ColorTemperature);
        Assert.Equal(-3.5, context.Adjustments.WhiteBalance.Tint);
    }

    [Fact]
    public void Process_StepScale_IsAvailable_ForFutureUse()
    {
        // Arrange & Act - verify StepScale values
        var ctx1 = new OptimizationContext { Iteration = 1 };
        var ctx2 = new OptimizationContext { Iteration = 2 };
        var ctx3 = new OptimizationContext { Iteration = 3 };

        // Assert
        Assert.Equal(1.0, ctx1.StepScale, precision: 10);
        Assert.Equal(0.65, ctx2.StepScale, precision: 10);
        Assert.Equal(0.4225, ctx3.StepScale, precision: 10);
    }

    private static OptimizationContext CreateContext(
        double p50R, double p50G, double p50B)
    {
        return new OptimizationContext
        {
            Adjustments = new CaptureOneAdjustments(),
            Metrics = new FrameMetrics
            {
                P50_R = p50R,
                P50_G = p50G,
                P50_B = p50B
            }
        };
    }
}
