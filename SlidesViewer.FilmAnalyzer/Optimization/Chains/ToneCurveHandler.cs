using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;

namespace SlidesViewer.FilmAnalyzer.Optimization.Chains;

/// <summary>
/// Тоновая кривая с бисекционным подбором средней точки красной кривой.
/// </summary>
public class ToneCurveHandler : OptimizationHandlerBase
{
    /// <summary>
    /// Базовая кривая для слайдов: 0,0; 16384,16000; 32768,32768; 49152,49500; 65535,65535.
    /// </summary>
    private static readonly int[] SlidesLuminanceCurve =
        { 0, 0, 16384, 16000, 32768, 32768, 49152, 49500, 65535, 65535 };

    public override int Order => 4;

    protected override void Process(OptimizationContext context)
    {
        var adj = context.Adjustments.ToneCurve;
        var m = context.Metrics;

        // На 1-й итерации задаём базовую кривую светлоты
        if (context.Iteration == 1)
        {
            int[] points = context.IsNegative
                ? new[] { 0, 0, 16384, 14000, 32768, 32768, 49152, 51500, 65535, 65535 }
                : SlidesLuminanceCurve;
            adj.LuminancePoints = points;
        }

        // Бисекция для средней точки красной кривой
        // Если P50_R ниже среднего по G/B и нет пересвета по R -> поднимаем кривую
        double avgGB = (m.P50_G + m.P50_B) / 2.0;
        if (m.P50_R < avgGB && m.ClipHiR < 0.002)
        {
            context.RedCurveMidRange.Min = context.RedCurveMidRange.Mid;
        }
        else
        {
            context.RedCurveMidRange.Max = context.RedCurveMidRange.Mid;
        }

        int redMidY = (int)context.RedCurveMidRange.Mid;
        adj.RedPoints = new[] { 0, 0, 16384, 16000, 32768, redMidY, 49152, 49500, 65535, 65535 };

        context.RecordChange("ToneCurve", $"RedMid={redMidY} (P50_R={m.P50_R:F3} avgGB={avgGB:F3} clipHiR={m.ClipHiR:P1})");
    }
}
