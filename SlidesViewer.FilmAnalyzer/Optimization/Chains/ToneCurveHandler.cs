using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;

namespace SlidesViewer.FilmAnalyzer.Optimization.Chains;

/// <summary>
/// Тоновая кривая: линейные поканальные кривые + мягкая S-кривая светлоты
/// только для плоских сканов негативов (Kodak).
/// </summary>
public class ToneCurveHandler : OptimizationHandlerBase
{
    /// <summary>
    /// Линейная кривая: 0,0 → 65535,65535.
    /// </summary>
    private static readonly int[] LinearCurve = { 0, 0, 65535, 65535 };

    /// <summary>
    /// Мягкая S-кривая для плоских негативов: (P98_G - P02_G) < 0.60.
    /// </summary>
    private static readonly int[] FlatNegativeSigmoidCurve =
        { 0, 0, 16384, 14500, 32768, 32768, 49152, 51000, 65535, 65535 };

    public override int Order => 4;

    protected override void Process(OptimizationContext context)
    {
        var adj = context.Adjustments.ToneCurve;
        var m = context.Metrics;

        // На 1-й итерации задаём кривые
        if (context.Iteration == 1)
        {
            // S-кривая светлоты только для плоских негативов
            bool isFlatNegative = context.IsNegative && (m.P98_G - m.P02_G) < 0.60;
            adj.LuminancePoints = isFlatNegative ? FlatNegativeSigmoidCurve : LinearCurve;

            // Все поканальные кривые — строго линейные
            adj.RedPoints = LinearCurve;
            adj.GreenPoints = LinearCurve;
            adj.BluePoints = LinearCurve;
        }

        context.RecordChange("ToneCurve",
            $"Lum={((context.IsNegative && (m.P98_G - m.P02_G) < 0.60) ? "S" : "Lin")} Red/Green/Blue=Lin (P98_G-P02_G={m.P98_G - m.P02_G:F2})");
    }
}
