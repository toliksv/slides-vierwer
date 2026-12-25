using SlidesViewer.FilmAnalyzer.Dtos.Adjustments;
using SlidesViewer.FilmAnalyzer.Dtos.Optimizations;

namespace SlidesViewer.FilmAnalyzer.Optimization.Chains;

/// <summary>
/// Настройка поканальных уровней (чёрный / белый) с бисекционным поиском фактора теней.
/// </summary>
public class ChannelLevelsHandler : OptimizationHandlerBase
{
    public override int Order => 1;

    protected override void Process(OptimizationContext context)
    {
        var m = context.Metrics;
        var adj = context.Adjustments.Exposure;

        // На 1-й итерации отключаем HDR-ползунки и фиксируем исходные P01/P99
        if (context.Iteration == 1)
        {
            context.Adjustments.HdrToneMapping.ShadowRecovery = 0;
            context.Adjustments.HdrToneMapping.HighlightRecovery = 0;

            context.InitialP01 = new ChannelInitialValues
            {
                P01_R = m.P01_R,
                P01_G = m.P01_G,
                P01_B = m.P01_B,
            };
            context.InitialP99 = new ChannelInitialValues
            {
                P99_R = m.P99_R,
                P99_G = m.P99_G,
                P99_B = m.P99_B,
            };
        }

        var shadowFactor = context.ShadowFactorRange.Mid;
        bool changed = false;
        string shadowLog = "S=[";
        string highlightLog = "H=[";

        ProcessChannel(m, adj, shadowFactor, "R", ref changed, ref shadowLog, ref highlightLog);
        ProcessChannel(m, adj, shadowFactor, "G", ref changed, ref shadowLog, ref highlightLog);
        ProcessChannel(m, adj, shadowFactor, "B", ref changed, ref shadowLog, ref highlightLog);

        shadowLog += "]";
        highlightLog += "]";

        // Бисекция: если тени ушли в глухой чёрный — уменьшаем поджатие
        double maxClipLo = Math.Max(m.ClipLoR, Math.Max(m.ClipLoG, m.ClipLoB));
        if (maxClipLo > 0.015)
        {
            context.ShadowFactorRange.Max = context.ShadowFactorRange.Mid;
        }
        else
        {
            context.ShadowFactorRange.Min = context.ShadowFactorRange.Mid;
        }

        if (changed)
        {
            context.ShadowAdjusted = true;
            context.RecordChange("Levels", $"{shadowLog} {highlightLog}");
        }
    }

    private static void ProcessChannel(
        FrameMetrics m,
        ExposureAdjustment adj,
        double shadowFactor,
        string channel,
        ref bool changed,
        ref string shadowLog,
        ref string highlightLog)
    {
        double initialP01 = GetInitialP01(m, channel);
        double initialP99 = GetInitialP99(m, channel);

        // Shadow: clamp(initialP01 * shadowFactor, 0.0, 0.04) — бережный срез до 4%
        double shadowC = Math.Clamp(initialP01 * shadowFactor, 0.0, 0.04);
        // Highlight: clamp(InitialP99, 0.94, 1.00) — сохраняем контур гор
        double highlightC = Math.Clamp(initialP99, 0.94, 1.00);

        double oldShadow = GetShadow(adj, channel);
        double oldHighlight = GetHighlight(adj, channel);

        SetShadow(adj, channel, shadowC);
        SetHighlight(adj, channel, highlightC);

        if (Math.Abs(shadowC - oldShadow) > 1e-6 || Math.Abs(highlightC - oldHighlight) > 1e-6)
            changed = true;

        shadowLog += $"{shadowC:F2},";
        highlightLog += $"{highlightC:F2},";
    }

    private static double GetInitialP01(FrameMetrics m, string ch) =>
        ch == "R" ? m.P01_R : ch == "G" ? m.P01_G : m.P01_B;

    private static double GetInitialP99(FrameMetrics m, string ch) =>
        ch == "R" ? m.P99_R : ch == "G" ? m.P99_G : m.P99_B;

    private static double GetShadow(ExposureAdjustment adj, string ch) =>
        ch == "R" ? adj.ShadowR : ch == "G" ? adj.ShadowG : adj.ShadowB;

    private static void SetShadow(ExposureAdjustment adj, string ch, double val)
    {
        if (ch == "R") adj.ShadowR = val;
        else if (ch == "G") adj.ShadowG = val;
        else adj.ShadowB = val;
    }

    private static double GetHighlight(ExposureAdjustment adj, string ch) =>
        ch == "R" ? adj.HighlightR : ch == "G" ? adj.HighlightG : adj.HighlightB;

    private static void SetHighlight(ExposureAdjustment adj, string ch, double val)
    {
        if (ch == "R") adj.HighlightR = val;
        else if (ch == "G") adj.HighlightG = val;
        else adj.HighlightB = val;
    }
}
