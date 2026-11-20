using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;

namespace SlidesViewer.FilmAnalyzer.Optimization.Chains;

/// <summary>
/// Корректировка экспозиции методом деления пополам.
/// Останавливается, когда (Max - Min) < 0.04.
/// </summary>
public class ExposureGuardHandler : OptimizationHandlerBase
{
    private const double ConvergenceThreshold = 0.04;

    public override int Order => 2;

    protected override void Process(OptimizationContext context)
    {
        var m = context.Metrics;
        var adj = context.Adjustments.Exposure;
        double maxClipHi = Math.Max(m.ClipHiR, Math.Max(m.ClipHiG, m.ClipHiB));

        // Бисекция: если есть пересвет — снижаем экспозицию
        if (maxClipHi > 0.002)
        {
            context.ExposureRange.Max = context.ExposureRange.Mid;
        }
        else
        {
            context.ExposureRange.Min = context.ExposureRange.Mid;
        }

        double newExposure = context.ExposureRange.Mid;
        adj.Exposure = newExposure;

        // Остановка, если интервал достаточно мал
        if (context.ExposureRange.Span < ConvergenceThreshold)
        {
            context.RecordChange("Exposure", $"converged={newExposure:F2} EV (span={context.ExposureRange.Span:F3})");
        }
        else
        {
            context.RecordChange("Exposure", $"bisect={newExposure:F2} EV (clipHi={maxClipHi:P1})");
        }
    }
}
