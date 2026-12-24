using CtrlPrint.Analysis;
using CtrlPrint.Core;

namespace CtrlPrint.Core.Tests;

public class DocumentIntakeTests
{
    private static string SamplePdf()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", "Reyes_Thesis_Ch1-3.pdf");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("samples/Reyes_Thesis_Ch1-3.pdf not found next to the test run.");
    }

    [Theory]
    [InlineData(210, 297, PaperSize.A4)]
    [InlineData(297, 210, PaperSize.A4)]
    [InlineData(216, 356, PaperSize.Legal)]
    [InlineData(297, 420, PaperSize.A3)]
    [InlineData(102, 152, PaperSize.Photo4R)]
    [InlineData(595.28 / 72 * 25.4, 841.89 / 72 * 25.4, PaperSize.A4)]
    public void PaperSizes_DetectsKnownSizes(double w, double h, PaperSize expected)
    {
        Assert.Equal(expected, PaperSizes.DetectMm(w, h));
    }

    [Fact]
    public void PaperSizes_UnknownSize_ReturnsNull()
    {
        Assert.Null(PaperSizes.DetectMm(180, 250));
        Assert.Null(PaperSizes.DetectMm(0, 297));
    }

    [Fact]
    public void SampleThesisPdf_Reads24A4Pages_WithExpectedTiers()
    {
        var report = DocumentIntake.Analyse(SamplePdf());

        Assert.Equal("Reyes_Thesis_Ch1-3.pdf", report.FileName);
        Assert.Equal(24, report.PageCount);
        Assert.Equal(PaperSize.A4, report.DetectedPaper);
        Assert.InRange(report.WidthMm, 209.5, 210.5);
        Assert.InRange(report.HeightMm, 296.5, 297.5);
        Assert.Equal(24, report.Pages.Count);

        Assert.Equal(18, report.Pages.Count(p => p.Tier == ColourTier.Bw));
        Assert.Equal(3, report.Pages.Count(p => p.Tier == ColourTier.SmallColour));
        Assert.Equal(3, report.Pages.Count(p => p.Tier == ColourTier.FullColour));

        var smallPages = report.Pages.Where(p => p.Tier == ColourTier.SmallColour).Select(p => p.PageNumber).ToArray();
        Assert.Equal(new[] { 5, 9, 17 }, smallPages);

        var fullPages = report.Pages.Where(p => p.Tier == ColourTier.FullColour).Select(p => p.PageNumber).ToArray();
        Assert.Equal(new[] { 4, 11, 22 }, fullPages);

        var p5 = report.Pages[4];
        Assert.InRange(p5.AreaPct, 1.2, 1.65);
        var p9 = report.Pages[8];
        Assert.InRange(p9.AreaPct, 0.75, 1.1);
        var p17 = report.Pages[16];
        Assert.InRange(p17.AreaPct, 1.9, 2.3);
        var p4 = report.Pages[3];
        Assert.InRange(p4.AreaPct, 30, 38);
    }

    [Fact]
    public void SampleThesisPdf_Quotes112Bw_And127Colour_WithBinding()
    {
        var report = DocumentIntake.Analyse(SamplePdf());
        var request = new PricingRequest(
            report.DetectedPaper ?? PaperSize.A4,
            1,
            true,
            report.Pages,
            new[] { "binding" },
            PrintMode.Auto,
            CustomerChoice.Bw);

        var pair = PricingEngine.QuoteBoth(request, RateCard.Sample());

        Assert.True(pair.HasSmallColour);
        Assert.Equal(112.00m, pair.BwChoice!.Total);
        Assert.Equal(127.00m, pair.ColourChoice!.Total);
        Assert.Equal(15.00m, pair.Savings);
    }

    [Fact]
    public void Probe_SampleThesisPdf_ReadsCountAndPaperWithoutRendering()
    {
        var probe = DocumentIntake.Probe(SamplePdf());

        Assert.Equal(24, probe.PageCount);
        Assert.Equal(PaperSize.A4, probe.DetectedPaper);
        Assert.InRange(probe.WidthMm, 209.5, 210.5);
        Assert.InRange(probe.HeightMm, 296.5, 297.5);
    }

    [Fact]
    public void UnsupportedFile_ThrowsFriendlyError()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ctrlprint-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "not a print job");
        try
        {
            Assert.Throws<DocumentIntakeException>(() => DocumentIntake.Analyse(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
