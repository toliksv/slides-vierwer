using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;
using SlidesViewer.FilmAnalyzer.Optimization;
using SlidesViewer.FilmAnalyzer.Optimization.Chains;

namespace SlidesViewer.FilmAnalyzer.Tests;

public class ChannelLevelsHandlerTests
{
    [Fact]
    public void Order_ReturnsOne()
    {
        // Arrange & Act
        var handler = new ChannelLevelsHandler();

        // Assert
        Assert.Equal(1, handler.Order);
    }

    [Fact]
    public void Process_SetsInitialP01P99_OnFirstIteration()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(
            p01R: 0.1, p01G: 0.12, p01B: 0.08,
            p99R: 0.9, p99G: 0.92, p99B: 0.88);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.1, context.InitialP01.P01_R);
        Assert.Equal(0.12, context.InitialP01.P01_G);
        Assert.Equal(0.08, context.InitialP01.P01_B);
        Assert.Equal(0.9, context.InitialP99.P99_R);
        Assert.Equal(0.92, context.InitialP99.P99_G);
        Assert.Equal(0.88, context.InitialP99.P99_B);
    }

    [Fact]
    public void Process_DisablesHdrToneMapping_OnFirstIteration()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert — HDR отключён
        Assert.Equal(0, context.Adjustments.HdrToneMapping.ShadowRecovery);
        Assert.Equal(0, context.Adjustments.HdrToneMapping.HighlightRecovery);
    }

    [Fact]
    public void Process_CalculatesShadowFromInitialP01AndShadowFactor()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;
        // ShadowFactorRange default is (0.0, 0.85), Mid = 0.425
        // ShadowC = clamp(0.1 * 0.425, 0.0, 0.04) = 0.04

        // Act
        handler.Handle(context);

        // Assert
        Assert.InRange(context.Adjustments.Exposure.ShadowR, 0.039, 0.041);
        Assert.InRange(context.Adjustments.Exposure.ShadowG, 0.039, 0.041);
        Assert.InRange(context.Adjustments.Exposure.ShadowB, 0.039, 0.041);
    }

    [Fact]
    public void Process_CalculatesHighlightFromInitialP99_ClampedTo094()
    {
        // Arrange - P99 < 0.94, should be clamped to 0.94
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.94, context.Adjustments.Exposure.HighlightR);
        Assert.Equal(0.94, context.Adjustments.Exposure.HighlightG);
        Assert.Equal(0.94, context.Adjustments.Exposure.HighlightB);
    }

    [Fact]
    public void Process_CalculatesHighlightFromInitialP99_NoClamp_WhenAbove094()
    {
        // Arrange - P99 > 0.94, should not be clamped
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.97, p99G: 0.98, p99B: 0.96);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.97, context.Adjustments.Exposure.HighlightR);
        Assert.Equal(0.98, context.Adjustments.Exposure.HighlightG);
        Assert.Equal(0.96, context.Adjustments.Exposure.HighlightB);
    }

    [Fact]
    public void Process_ShadowFactorRange_IsNarrowed_WhenNoShadowClipping()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;
        // No clipLo -> ShadowFactorRange.Min = Mid = 0.425

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.425, context.ShadowFactorRange.Min);
        Assert.Equal(0.85, context.ShadowFactorRange.Max);
    }

    [Fact]
    public void Process_ShadowFactorRange_IsNarrowed_WhenShadowClippingDetected()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(
            clipLoR: 0.02, clipLoG: 0.01, clipLoB: 0.005,
            p01R: 0.1, p01G: 0.1, p01B: 0.1,
            p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;
        // maxClipLo = 0.02 > 0.015 -> ShadowFactorRange.Max = Mid = 0.425

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.0, context.ShadowFactorRange.Min);
        Assert.Equal(0.425, context.ShadowFactorRange.Max);
    }

    [Fact]
    public void Process_SetsShadowAdjustedFlag_WhenValuesChanged()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.True(context.ShadowAdjusted);
    }

    [Fact]
    public void Process_LogContainsLevelsMessage()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("Levels"));
    }

    [Fact]
    public void Process_ShadowIsClampedToMax004()
    {
        // Arrange - large P01 * shadowFactor could exceed 0.04
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.5, p01G: 0.5, p01B: 0.5, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;
        // ShadowC = clamp(0.5 * 0.425, 0.0, 0.04) = 0.04

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.04, context.Adjustments.Exposure.ShadowR);
        Assert.Equal(0.04, context.Adjustments.Exposure.ShadowG);
        Assert.Equal(0.04, context.Adjustments.Exposure.ShadowB);
    }

    [Fact]
    public void Process_ShadowIsClampedToMin00()
    {
        // Arrange - very small P01
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.0, p01G: 0.0, p01B: 0.0, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert
        Assert.Equal(0.0, context.Adjustments.Exposure.ShadowR);
        Assert.Equal(0.0, context.Adjustments.Exposure.ShadowG);
        Assert.Equal(0.0, context.Adjustments.Exposure.ShadowB);
    }

    [Fact]
    public void Process_ModifiesLevels_OnEveryIteration()
    {
        // Arrange - bisection processes on every iteration
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        context.Iteration = 3;
        // After iter 1 and 2, ShadowFactorRange will have been narrowed
        context.ShadowFactorRange = new BisectionRange(0.2, 0.6);

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.True(context.ShadowAdjusted);
    }

    [Fact]
    public void Process_BisectionConverges_OverMultipleIterations()
    {
        // Arrange
        var handler = new ChannelLevelsHandler();
        var context = CreateContext(p01R: 0.1, p01G: 0.1, p01B: 0.1, p99R: 0.9, p99G: 0.9, p99B: 0.9);
        // No clipping -> range narrows toward upper bound each iteration

        // Act - simulate multiple iterations
        for (int i = 1; i <= 8; i++)
        {
            context.Iteration = i;
            context.Metrics = new FrameMetrics
            {
                P01_R = 0.1, P01_G = 0.1, P01_B = 0.1,
                P99_R = 0.9, P99_G = 0.9, P99_B = 0.9,
                ClipLoR = 0, ClipLoG = 0, ClipLoB = 0
            };
            handler.Handle(context);
        }

        // Assert - range should be very narrow (converged)
        Assert.True(context.ShadowFactorRange.Span < 0.01);
    }

    [Fact]
    public void Process_StepScale_IsAvailable_ForFutureUse()
    {
        // Arrange & Act - verify StepScale values
        var ctx1 = new OptimizationContext { Iteration = 1 };
        var ctx2 = new OptimizationContext { Iteration = 2 };
        var ctx3 = new OptimizationContext { Iteration = 3 };
        var ctx4 = new OptimizationContext { Iteration = 4 };
        var ctx5 = new OptimizationContext { Iteration = 5 };

        // Assert
        Assert.Equal(1.0, ctx1.StepScale, precision: 10);
        Assert.Equal(0.65, ctx2.StepScale, precision: 10);
        Assert.Equal(0.4225, ctx3.StepScale, precision: 10);
        Assert.Equal(0.274625, ctx4.StepScale, precision: 10);
        Assert.Equal(0.17850625, ctx5.StepScale, precision: 10);
    }

    private static OptimizationContext CreateContext(
        double p01R = 0.1, double p01G = 0.1, double p01B = 0.1,
        double p99R = 0.9, double p99G = 0.9, double p99B = 0.9,
        double clipLoR = 0, double clipLoG = 0, double clipLoB = 0)
    {
        return new OptimizationContext
        {
            Adjustments = new CaptureOneAdjustments(),
            Metrics = new FrameMetrics
            {
                ClipLoR = clipLoR,
                ClipLoG = clipLoG,
                ClipLoB = clipLoB,
                P01_R = p01R,
                P01_G = p01G,
                P01_B = p01B,
                P99_R = p99R,
                P99_G = p99G,
                P99_B = p99B
            }
        };
    }
}
