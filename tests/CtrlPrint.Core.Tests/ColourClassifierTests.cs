using CtrlPrint.Core;

namespace CtrlPrint.Core.Tests;

public class ColourClassifierTests
{
    [Fact]
    public void BalancedThresholds_Classify_Bw_Small_Full()
    {
        var t = ColourThresholds.Balanced;

        Assert.Equal(ColourTier.Bw, t.Classify(0.29, 10, 0.1));
        Assert.Equal(ColourTier.SmallColour, t.Classify(0.3, 10, 0.1)); // boundary: noise floor is exclusive
        Assert.Equal(ColourTier.SmallColour, t.Classify(0.9, 12, 0.8));
        Assert.Equal(ColourTier.SmallColour, t.Classify(1.4, 1.8, 1.3));
        Assert.Equal(ColourTier.SmallColour, t.Classify(2.1, 2.2, 2.0)); // stamp — compact region stays small
        Assert.Equal(ColourTier.SmallColour, t.Classify(5.0, 40, 1.0));

        Assert.Equal(ColourTier.FullColour, t.Classify(5.01, 10, 5));
        Assert.Equal(ColourTier.FullColour, t.Classify(18, 40, 15));
        Assert.Equal(ColourTier.FullColour, t.Classify(4.0, 40, 3.0)); // large block over 2% region + wide bbox
    }

    [Fact]
    public void Presets_ControlTheRegionRule()
    {
        // Compact region inside a wide 40% bbox: Strict (0.5%) escalates to full colour early,
        // Balanced (2%) only above 2%, Lenient (5%) only above 5%.
        Assert.Equal(ColourTier.FullColour, ColourThresholds.Strict.Classify(1.2, 40, 1.2));
        Assert.Equal(ColourTier.SmallColour, ColourThresholds.Balanced.Classify(1.2, 40, 1.2));
        Assert.Equal(ColourTier.FullColour, ColourThresholds.Strict.Classify(4.0, 40, 1.2));
        Assert.Equal(ColourTier.SmallColour, ColourThresholds.Balanced.Classify(4.0, 40, 1.2));
        Assert.Equal(ColourTier.SmallColour, ColourThresholds.Lenient.Classify(4.0, 40, 1.2));
        Assert.Equal(ColourTier.FullColour, ColourThresholds.Lenient.Classify(4.0, 40, 5.1));
    }

    [Fact]
    public void Analyzer_GrayscaleImage_IsBw()
    {
        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(Grey(50, 50), 50, 50);

        Assert.Equal(0, metrics.AreaPct);
        Assert.Equal(ColourTier.Bw, tier);
    }

    [Fact]
    public void Analyzer_SmallRedLogo_IsSmallColour()
    {
        // 100×100 px page with a 10×12 red logo = 1.2% area, compact bbox.
        var rgb = Grey(100, 100);
        FillRect(rgb, 100, 10, 10, 10, 12, 200, 30, 30);

        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(rgb, 100, 100);

        Assert.InRange(metrics.AreaPct, 1.15, 1.25);
        Assert.InRange(metrics.BboxPct, 1.15, 1.25);
        Assert.InRange(metrics.LargestRegionPct, 1.15, 1.25);
        Assert.Equal(ColourTier.SmallColour, tier);
    }

    [Fact]
    public void Analyzer_AntiAliasedGreyText_IsNotColour()
    {
        // Three grey pixels (pure grey, equal channels) must not count as colour.
        var rgb = Grey(20, 20);
        FillRect(rgb, 20, 2, 2, 4, 4, 90, 90, 90);
        FillRect(rgb, 20, 10, 10, 2, 2, 150, 150, 150);

        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(rgb, 20, 20);

        Assert.Equal(0, metrics.AreaPct);
        Assert.Equal(ColourTier.Bw, tier);
    }

    [Fact]
    public void Analyzer_LargeColourPhoto_IsFullColour()
    {
        // 100×100 page with a 40×40 colour photo block = 16% area.
        var rgb = Grey(100, 100);
        FillRect(rgb, 100, 30, 30, 40, 40, 30, 120, 220);

        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(rgb, 100, 100);

        Assert.InRange(metrics.AreaPct, 15.9, 16.1);
        Assert.InRange(metrics.LargestRegionPct, 15.9, 16.1);
        Assert.Equal(ColourTier.FullColour, tier);
    }

    [Fact]
    public void Analyzer_TwoSeparateSmallColourRegions_ReportsLargestRegion()
    {
        var rgb = Grey(100, 100);
        FillRect(rgb, 100, 5, 5, 10, 10, 220, 40, 40);   // 1%
        FillRect(rgb, 100, 60, 60, 15, 10, 30, 160, 40);  // 1.5%

        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(rgb, 100, 100);

        Assert.InRange(metrics.AreaPct, 2.45, 2.55);
        Assert.InRange(metrics.LargestRegionPct, 1.45, 1.55);
        Assert.Equal(ColourTier.SmallColour, tier);
    }

    private static byte[] Grey(int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (var i = 0; i < rgb.Length; i++) rgb[i] = 250;
        return rgb;
    }

    private static void FillRect(byte[] rgb, int width, int x0, int y0, int w, int h, byte r, byte g, byte b)
    {
        for (var y = y0; y < y0 + h; y++)
        for (var x = x0; x < x0 + w; x++)
        {
            var p = (y * width + x) * 3;
            rgb[p] = r;
            rgb[p + 1] = g;
            rgb[p + 2] = b;
        }
    }
}
