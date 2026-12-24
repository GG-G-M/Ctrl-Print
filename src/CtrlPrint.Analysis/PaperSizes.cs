namespace CtrlPrint.Analysis;

using CtrlPrint.Core;

/// <summary>Maps PDF page geometry (points or millimetres) to the shop's paper classes.</summary>
public static class PaperSizes
{
    private const double PointsPerMm = 72.0 / 25.4;
    private const double ToleranceMm = 4.0;

    private static readonly (PaperSize Paper, double ShortMm, double LongMm)[] Known =
    {
        (PaperSize.A4, 210, 297),
        (PaperSize.Legal, 216, 356),
        (PaperSize.A3, 297, 420),
        (PaperSize.Photo4R, 102, 152),
    };

    public static double PointsToMm(double points) => points / PointsPerMm;

    /// <summary>Detects a known paper size, treating portrait and landscape alike. Returns null for custom sizes.</summary>
    public static PaperSize? DetectMm(double widthMm, double heightMm)
    {
        if (widthMm <= 0 || heightMm <= 0) return null;
        var shortSide = Math.Min(widthMm, heightMm);
        var longSide = Math.Max(widthMm, heightMm);

        foreach (var (paper, knownShort, knownLong) in Known)
        {
            if (Math.Abs(shortSide - knownShort) <= ToleranceMm && Math.Abs(longSide - knownLong) <= ToleranceMm)
                return paper;
        }

        return null;
    }

    public static PaperSize? DetectPoints(double widthPoints, double heightPoints) =>
        DetectMm(PointsToMm(widthPoints), PointsToMm(heightPoints));
}
