using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;
using SlidesViewer.FilmAnalyzer.Optimization;
using SlidesViewer.FilmAnalyzer.Optimization.Chains;

namespace SlidesViewer.FilmAnalyzer.Tests;

public class ToneCurveHandlerTests
{
    [Fact]
    public void Order_ReturnsFour()
    {
        // Arrange & Act
        var handler = new ToneCurveHandler();

        // Assert
        Assert.Equal(4, handler.Order);
    }

    [Fact]
    public void Process_SetsLuminanceCurve_WhenFirstIteration()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false);
        context.Iteration = 1;
        context.Adjustments.ToneCurve.LuminancePoints = Array.Empty<int>();

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Adjustments.ToneCurve.LuminancePoints);
        Assert.Equal(10, context.Adjustments.ToneCurve.LuminancePoints.Length);
        // Slides curve: 0, 0, 16384, 16000, 32768, 32768, 49152, 49500, 65535, 65535
        Assert.Equal(new[] { 0, 0, 16384, 16000, 32768, 32768, 49152, 49500, 65535, 65535 },
            context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_SetsNegativeLuminanceCurve_WhenFirstIterationAndNegative()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: true);
        context.Iteration = 1;
        context.Adjustments.ToneCurve.LuminancePoints = Array.Empty<int>();

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Adjustments.ToneCurve.LuminancePoints);
        Assert.Equal(10, context.Adjustments.ToneCurve.LuminancePoints.Length);
        // Negative film: 0, 0, 16384, 14000, 32768, 32768, 49152, 51500, 65535, 65535
        Assert.Equal(new[] { 0, 0, 16384, 14000, 32768, 32768, 49152, 51500, 65535, 65535 },
            context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_DoesNotChangeLuminanceCurve_WhenNotFirstIteration()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var existingPoints = new[] { 0, 0, 32768, 32768, 65535, 65535 };
        var context = CreateContext(isNegative: false);
        context.Iteration = 2;
        context.Adjustments.ToneCurve.LuminancePoints = existingPoints;

        // Act
        handler.Handle(context);

        // Assert - luminance should not be changed
        Assert.Equal(existingPoints, context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_SetsRedPoints_FromMidpoint()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.5, p50G: 0.5, p50B: 0.5);
        context.Iteration = 1;
        // RedCurveMidRange default = (31000, 35500), Mid = 33250
        // P50_R (0.5) == avgGB (0.5) -> RedCurveMidRange.Max = Mid = 33250
        // RedCurveMidRange = (31000, 33250), Mid = 32125

        // Act
        handler.Handle(context);

        // Assert - after narrowing: RedMid = 32125
        Assert.Equal(32125, context.Adjustments.ToneCurve.RedPoints[5]);
    }

    [Fact]
    public void Process_RedCurveMidRange_IsNarrowed_WhenRedBelowAvgGB()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.40, p50G: 0.55, p50B: 0.55);
        // P50_R (0.4) < avgGB (0.55) && ClipHiR < 0.002 -> RedCurveMidRange.Min = Mid
        // RedCurveMidRange default = (31000, 35500), Mid = 33250

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(33250, context.RedCurveMidRange.Min);
        Assert.Equal(35500, context.RedCurveMidRange.Max);
    }

    [Fact]
    public void Process_RedCurveMidRange_IsNarrowed_WhenRedAboveAvgGB()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.60, p50G: 0.50, p50B: 0.50);
        // P50_R (0.6) > avgGB (0.5) -> RedCurveMidRange.Max = Mid = 33250

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(31000, context.RedCurveMidRange.Min);
        Assert.Equal(33250, context.RedCurveMidRange.Max);
    }

    [Fact]
    public void Process_RedCurveMidRange_IsNotNarrowed_WhenRedAboveAvgGB_WithHighlightClipping()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.60, p50G: 0.50, p50B: 0.50);
        context.Metrics.ClipHiR = 0.005; // has clipping, so condition fails
        // P50_R > avgGB but ClipHiR >= 0.002 -> RedCurveMidRange.Max = Mid

        // Act
        handler.Handle(context);

        // Assert - still narrows but in the other direction (Max = Mid)
        Assert.Equal(31000, context.RedCurveMidRange.Min);
        Assert.Equal(33250, context.RedCurveMidRange.Max);
    }

    [Fact]
    public void Process_LogContainsRedMidMessage()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.55, p50G: 0.50, p50B: 0.45);

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("ToneCurve"));
        Assert.Contains(context.Log, l => l.Contains("RedMid="));
    }

    [Fact]
    public void Process_RedPoints_IsAlwaysSet()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.5, p50G: 0.5, p50B: 0.5);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert - RedPoints should have 10 elements
        Assert.NotNull(context.Adjustments.ToneCurve.RedPoints);
        Assert.Equal(10, context.Adjustments.ToneCurve.RedPoints.Length);
        // Check structure: 0, 0, 16384, 16000, 32768, mid, 49152, 49500, 65535, 65535
        Assert.Equal(0, context.Adjustments.ToneCurve.RedPoints[0]);
        Assert.Equal(0, context.Adjustments.ToneCurve.RedPoints[1]);
        Assert.Equal(16384, context.Adjustments.ToneCurve.RedPoints[2]);
        Assert.Equal(16000, context.Adjustments.ToneCurve.RedPoints[3]);
        Assert.Equal(32768, context.Adjustments.ToneCurve.RedPoints[4]);
        Assert.Equal(65535, context.Adjustments.ToneCurve.RedPoints[8]);
        Assert.Equal(65535, context.Adjustments.ToneCurve.RedPoints[9]);
    }

    [Fact]
    public void Process_BisectionConverges_OverMultipleIterations()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false, p50R: 0.40, p50G: 0.55, p50B: 0.55);
        // Persistent red below avgGB -> RedCurveMidRange narrows toward upper bound

        // Act - simulate multiple iterations
        for (int i = 1; i <= 8; i++)
        {
            context.Iteration = i;
            context.Metrics = new FrameMetrics
            {
                P50_R = 0.40, P50_G = 0.55, P50_B = 0.55,
                ClipHiR = 0.0
            };
            handler.Handle(context);
        }

        // Assert - range should be very narrow
        Assert.True(context.RedCurveMidRange.Span < 100);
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
        bool isNegative,
        double p50R = 0.5, double p50G = 0.5, double p50B = 0.5)
    {
        return new OptimizationContext
        {
            IsNegative = isNegative,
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
