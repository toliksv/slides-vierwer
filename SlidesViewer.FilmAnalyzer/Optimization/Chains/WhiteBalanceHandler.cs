using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;

namespace SlidesViewer.FilmAnalyzer.Optimization.Chains;

/// <summary>
/// Баланс белого методом деления пополам.
/// Останавливается, когда (Max - Min) < 40 для Temp и Tint.
/// </summary>
public class WhiteBalanceHandler : OptimizationHandlerBase
{
    private const double TempConvergenceThreshold = 40.0;

    public override int Order => 3;

    protected override void Process(OptimizationContext context)
    {
        var m = context.Metrics;
        var adj = context.Adjustments.WhiteBalance;

        // Цветовая температура: если P50_B > P50_R (холодный/бирюзовый сдвиг) -> греем
        if (m.P50_B > m.P50_R)
        {
            context.TempRange.Min = context.TempRange.Mid;
        }
        else
        {
            context.TempRange.Max = context.TempRange.Mid;
        }

        // Оттенок: если избыток зелёного в бирюзе -> добавляем мадженту
        double greenGap = m.P50_G - (m.P50_R + m.P50_B) / 2.0;
        if (greenGap > 0.0)
        {
            context.TintRange.Min = context.TintRange.Mid;
        }
        else
        {
            context.TintRange.Max = context.TintRange.Mid;
        }

        adj.ColorTemperature = (int)context.TempRange.Mid;
        adj.Tint = context.TintRange.Mid;
        context.WhiteBalanceAdjusted = true;

        // Остановка, если интервал достаточно мал
        if (context.TempRange.Span < TempConvergenceThreshold && context.TintRange.Span < TempConvergenceThreshold)
        {
            context.RecordChange("WhiteBalance", $"converged CT={adj.ColorTemperature:F0}K Tint={adj.Tint:F2}");
        }
        else
        {
            context.RecordChange("WhiteBalance", $"bisect CT={adj.ColorTemperature:F0}K Tint={adj.Tint:F2}");
        }
    }
}
