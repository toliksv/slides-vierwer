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
    public void Process_SetsLinearLuminanceCurve_WhenFirstIterationForSlides()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false);
        context.Iteration = 1;
        context.Adjustments.ToneCurve.LuminancePoints = Array.Empty<int>();

        // Act
        handler.Handle(context);

        // Assert — для слайдов кривая строго линейная
        Assert.NotEmpty(context.Adjustments.ToneCurve.LuminancePoints);
        Assert.Equal(4, context.Adjustments.ToneCurve.LuminancePoints.Length);
        Assert.Equal(new[] { 0, 0, 65535, 65535 },
            context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_SetsLinearCurves_ForNegativeWithWideHistogram()
    {
        // Arrange — негатив, но размах гистограммы >= 0.60
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: true, p02G: 0.20, p98G: 0.85);
        context.Iteration = 1;
        context.Adjustments.ToneCurve.LuminancePoints = Array.Empty<int>();

        // Act
        handler.Handle(context);

        // Assert — для обычного негатива кривая линейная
        Assert.Equal(new[] { 0, 0, 65535, 65535 },
            context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_SetsFlatNegativeSigmoidCurve_WhenFirstIterationAndNegative()
    {
        // Arrange — негатив с плоской гистограммой: P98_G - P02_G = 0.55 - 0.05 = 0.50 < 0.60
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: true, p02G: 0.05, p98G: 0.55);
        context.Iteration = 1;
        context.Adjustments.ToneCurve.LuminancePoints = Array.Empty<int>();

        // Act
        handler.Handle(context);

        // Assert — для плоского негатива S-кривая
        Assert.Equal(10, context.Adjustments.ToneCurve.LuminancePoints.Length);
        Assert.Equal(new[] { 0, 0, 16384, 14500, 32768, 32768, 49152, 51000, 65535, 65535 },
            context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_SetsLinearChannelCurves_OnFirstIteration()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false);
        context.Iteration = 1;

        // Act
        handler.Handle(context);

        // Assert — все поканальные кривые строго линейные
        Assert.Equal(new[] { 0, 0, 65535, 65535 }, context.Adjustments.ToneCurve.RedPoints);
        Assert.Equal(new[] { 0, 0, 65535, 65535 }, context.Adjustments.ToneCurve.GreenPoints);
        Assert.Equal(new[] { 0, 0, 65535, 65535 }, context.Adjustments.ToneCurve.BluePoints);
    }

    [Fact]
    public void Process_DoesNotChangeCurves_WhenNotFirstIteration()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var existingPoints = new[] { 0, 0, 32768, 32768, 65535, 65535 };
        var context = CreateContext(isNegative: false);
        context.Iteration = 2;
        context.Adjustments.ToneCurve.LuminancePoints = existingPoints;

        // Act
        handler.Handle(context);

        // Assert — кривые не меняются после 1-й итерации
        Assert.Equal(existingPoints, context.Adjustments.ToneCurve.LuminancePoints);
    }

    [Fact]
    public void Process_LogContainsToneCurveMessage()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false);

        // Act
        handler.Handle(context);

        // Assert
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("ToneCurve"));
    }

    [Fact]
    public void Process_LogContainsFlatNegativeInfo()
    {
        // Arrange — плоский негатив
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: true, p02G: 0.05, p98G: 0.50);

        // Act
        handler.Handle(context);

        // Assert — в логе указано S-кривая
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("Lum=S"));
    }

    [Fact]
    public void Process_LogContainsLinearInfoForSlides()
    {
        // Arrange
        var handler = new ToneCurveHandler();
        var context = CreateContext(isNegative: false);

        // Act
        handler.Handle(context);

        // Assert — в логе указано линейная кривая
        Assert.NotEmpty(context.Log);
        Assert.Contains(context.Log, l => l.Contains("Lum=Lin"));
    }

    [Fact]
    public void Process_StepScale_IsAvailable_ForFutureUse()
    {
        // Arrange & Act — verify StepScale values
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
        double p02G = 0.10, double p98G = 0.80)
    {
        return new OptimizationContext
        {
            IsNegative = isNegative,
            Adjustments = new CaptureOneAdjustments(),
            Metrics = new FrameMetrics
            {
                P02_G = p02G,
                P98_G = p98G
            }
        };
    }
}
