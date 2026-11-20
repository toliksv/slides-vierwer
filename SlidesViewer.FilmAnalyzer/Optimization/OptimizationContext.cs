using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;

namespace SlidesViewer.FilmAnalyzer.Optimization;

/// <summary>
/// Интервал для метода деления пополам.
/// </summary>
public class BisectionRange
{
    public double Min { get; set; }
    public double Max { get; set; }

    public double Mid => (Min + Max) * 0.5;

    /// <summary>
    /// Ширина текущего интервала.
    /// </summary>
    public double Span => Max - Min;

    public BisectionRange(double min, double max)
    {
        Min = min;
        Max = max;
    }
}

/// <summary>
/// Исходные значения P01/P99 по каналам, зафиксированные на 1-й итерации.
/// </summary>
public struct ChannelInitialValues
{
    public double P01_R { get; set; }
    public double P01_G { get; set; }
    public double P01_B { get; set; }
    public double P99_R { get; set; }
    public double P99_G { get; set; }
    public double P99_B { get; set; }
}

/// <summary>
/// Контекст, передаваемый по цепочке шагов оптимизации.
/// </summary>
public sealed class OptimizationContext
{
    public CaptureOneAdjustments Adjustments { get; init; } = null!;
    public FrameMetrics Metrics { get; set; } = new();
    public bool IsNegative { get; init; }
    public int Iteration { get; set; }

    /// <summary>
    /// Затухающий коэффициент шага: 1.0 → 0.65 → 0.42 → 0.27 → 0.18.
    /// </summary>
    public double StepScale => Math.Pow(0.65, Math.Max(0, Iteration - 1));

    /// <summary>
    /// Динамический диапазон, зафиксированный на первой итерации.
    /// </summary>
    public double InitialDynamicRange { get; set; }

    /// <summary>
    /// Интервал поиска экспозиции (EV).
    /// </summary>
    public BisectionRange ExposureRange { get; set; } = new(-1.2, 0.5);

    /// <summary>
    /// Интервал поиска цветовой температуры (K).
    /// </summary>
    public BisectionRange TempRange { get; set; } = new(4800.0, 6800.0);

    /// <summary>
    /// Интервал поиска оттенка (tint).
    /// </summary>
    public BisectionRange TintRange { get; set; } = new(-8.0, 10.0);

    /// <summary>
    /// Интервал поиска фактора теней (доля от P01, 0..85%).
    /// </summary>
    public BisectionRange ShadowFactorRange { get; set; } = new(0.0, 0.85);

    /// <summary>
    /// Интервал поиска средней точки красной кривой.
    /// </summary>
    public BisectionRange RedCurveMidRange { get; set; } = new(31000.0, 35500.0);

    /// <summary>
    /// Исходные значения P01/P99 по каналам, зафиксированные на 1-й итерации.
    /// </summary>
    public ChannelInitialValues InitialP01 { get; set; }
    public ChannelInitialValues InitialP99 { get; set; }

    public bool ShadowAdjusted { get; set; }
    public bool WhiteBalanceAdjusted { get; set; }
    public HashSet<string> ModifiedKeys { get; } = new();
    public List<string> Log { get; } = new();

    public void RecordChange(string key, string message)
    {
        ModifiedKeys.Add(key);
        Log.Add($"Iter {Iteration} [{key}]: {message}");
    }
}
