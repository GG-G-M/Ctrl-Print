namespace CtrlPrint.Core;

/// <summary>
/// Thresholds for the three colour tiers (Requirements §2.1).
/// B&amp;W: area &lt; NoisePct (anti-aliasing noise).
/// Full colour: area &gt; SmallMaxAreaPct, or a large block (bbox &gt; FullBlockBboxPct with a region &gt; RegionPresetPct).
/// Everything in between is Small colour and triggers the customer ask.
/// </summary>
public sealed record ColourThresholds(
    double NoisePct = 0.3,
    double SmallMaxAreaPct = 5.0,
    double FullBlockBboxPct = 25.0,
    double RegionPresetPct = 2.0)
{
    public static ColourThresholds Strict => new(0.3, 5.0, 25.0, 0.5);
    public static ColourThresholds Balanced => new(0.3, 5.0, 25.0, 2.0);
    public static ColourThresholds Lenient => new(0.3, 5.0, 25.0, 5.0);

    public static ColourThresholds FromPreset(string? preset) => (preset ?? "").Trim().ToLowerInvariant() switch
    {
        "strict" => Strict,
        "lenient" => Lenient,
        _ => Balanced
    };

    public ColourTier Classify(double areaPct, double bboxPct, double largestRegionPct)
    {
        if (areaPct < NoisePct) return ColourTier.Bw;
        if (areaPct > SmallMaxAreaPct) return ColourTier.FullColour;
        if (bboxPct > FullBlockBboxPct && largestRegionPct > RegionPresetPct) return ColourTier.FullColour;
        return ColourTier.SmallColour;
    }
}

public sealed record PageColourMetrics(double AreaPct, double BboxPct, double LargestRegionPct);

/// <summary>Pure pixel-level colour detector over tightly packed RGB24 data.</summary>
public static class ColourAnalyzer
{
    public static PageColourMetrics Analyse(ReadOnlySpan<byte> rgb, int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Image must have positive width and height.");
        if (rgb.Length < width * height * 3)
            throw new ArgumentException("RGB buffer is smaller than width × height × 3.", nameof(rgb));

        var total = (long)width * height;
        var mask = new bool[total];
        long colourCount = 0;
        int minX = width, minY = height, maxX = -1, maxY = -1;

        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var p = (row + x) * 3;
                byte r = rgb[p], g = rgb[p + 1], b = rgb[p + 2];
                int max = Math.Max(r, Math.Max(g, b));
                int min = Math.Min(r, Math.Min(g, b));
                int chroma = max - min;

                // Saturated enough to be colour (not grey), and not near-black or pure white.
                if (chroma >= 24 && max >= 40 && chroma * 100 >= max * 15)
                {
                    mask[row + x] = true;
                    colourCount++;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (colourCount == 0)
            return new PageColourMetrics(0, 0, 0);

        var areaPct = colourCount * 100.0 / total;
        var bboxArea = (long)(maxX - minX + 1) * (maxY - minY + 1);
        var bboxPct = bboxArea * 100.0 / total;
        var largest = LargestConnectedRegion(mask, width, height);
        var largestPct = largest * 100.0 / total;

        return new PageColourMetrics(areaPct, bboxPct, largestPct);
    }

    private static long LargestConnectedRegion(bool[] mask, int width, int height)
    {
        long largest = 0;
        var stack = new Stack<int>();

        for (var start = 0; start < mask.Length; start++)
        {
            if (!mask[start]) continue;
            long count = 0;
            mask[start] = false;
            stack.Push(start);

            while (stack.Count > 0)
            {
                var idx = stack.Pop();
                count++;
                var x = idx % width;
                var y = idx / width;

                if (x > 0) Visit(idx - 1);
                if (x < width - 1) Visit(idx + 1);
                if (y > 0) Visit(idx - width);
                if (y < height - 1) Visit(idx + width);
            }

            if (count > largest) largest = count;
        }

        return largest;

        void Visit(int next)
        {
            if (!mask[next]) return;
            mask[next] = false;
            stack.Push(next);
        }
    }

    /// <summary>Analyse and classify in one call using the shop's thresholds.</summary>
    public static (PageColourMetrics Metrics, ColourTier Tier) AnalyseAndClassify(
        ReadOnlySpan<byte> rgb, int width, int height, ColourThresholds? thresholds = null)
    {
        var metrics = Analyse(rgb, width, height);
        var tier = (thresholds ?? ColourThresholds.Balanced)
            .Classify(metrics.AreaPct, metrics.BboxPct, metrics.LargestRegionPct);
        return (metrics, tier);
    }
}
