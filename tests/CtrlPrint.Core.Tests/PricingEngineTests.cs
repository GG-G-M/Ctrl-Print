using CtrlPrint.Core;

namespace CtrlPrint.Core.Tests;

public class PricingEngineTests
{
    private static readonly RateCard Card = RateCard.Sample();

    private static IReadOnlyList<PageAnalysis> ThesisPages() =>
        new[]
        {
            new PageAnalysis(1, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(2, 0.10, 5.0, 0.04, ColourTier.Bw),
            new PageAnalysis(3, 0.04, 1.0, 0.01, ColourTier.Bw),
            new PageAnalysis(4, 34.0, 62.0, 30.0, ColourTier.FullColour),
            new PageAnalysis(5, 1.4, 1.8, 1.3, ColourTier.SmallColour),
            new PageAnalysis(6, 0.02, 1.0, 0.01, ColourTier.Bw),
            new PageAnalysis(7, 0.08, 2.0, 0.03, ColourTier.Bw),
            new PageAnalysis(8, 0.06, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(9, 0.9, 12.0, 0.8, ColourTier.SmallColour),
            new PageAnalysis(10, 0.03, 1.0, 0.02, ColourTier.Bw),
            new PageAnalysis(11, 22.0, 45.0, 19.0, ColourTier.FullColour),
            new PageAnalysis(12, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(13, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(14, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(15, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(16, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(17, 2.1, 2.2, 2.0, ColourTier.SmallColour),
            new PageAnalysis(18, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(19, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(20, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(21, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(22, 41.0, 70.0, 36.0, ColourTier.FullColour),
            new PageAnalysis(23, 0.05, 2.0, 0.02, ColourTier.Bw),
            new PageAnalysis(24, 0.05, 2.0, 0.02, ColourTier.Bw),
        };

    private static PricingRequest ThesisRequest(CustomerChoice choice = CustomerChoice.Bw) => new(
        PaperSize.A4, 1, true, ThesisPages(), new[] { "binding" }, PrintMode.Auto, choice);

    [Fact]
    public void SampleThesisQuote_BwChoice_Is112()
    {
        var result = PricingEngine.Price(ThesisRequest(CustomerChoice.Bw), Card);

        Assert.Equal(24, result.Pages);
        Assert.Equal(21, result.BwSides);
        Assert.Equal(3, result.ColourSides);
        Assert.Equal(12, result.Sheets);
        Assert.Equal(63.00m, result.Lines[0].Amount);
        Assert.Equal(24.00m, result.Lines[1].Amount);
        Assert.Equal(25.00m, result.AddOnsTotal);
        Assert.Equal(112.00m, result.Total);
        Assert.True(result.HasSmallColour);
    }

    [Fact]
    public void SampleThesisQuote_ColourChoice_Is127_AndSaves15()
    {
        var pair = PricingEngine.QuoteBoth(ThesisRequest(CustomerChoice.Bw), Card);

        Assert.True(pair.HasSmallColour);
        Assert.Equal(112.00m, pair.BwChoice!.Total);
        Assert.Equal(127.00m, pair.ColourChoice!.Total);
        Assert.Equal(15.00m, pair.Savings);
        Assert.Null(pair.Single);

        var colour = pair.ColourChoice!;
        Assert.Equal(18, colour.BwSides);
        Assert.Equal(6, colour.ColourSides);
        Assert.Equal(54.00m, colour.Lines[0].Amount);
        Assert.Equal(48.00m, colour.Lines[1].Amount);
        Assert.Equal(127.00m, colour.Total);
    }

    [Fact]
    public void Copies_MultiplySides_AndSheetsPerCopy()
    {
        // Food Menu: 6 pages full colour × 4 copies, A4 duplex, no add-ons.
        var pages = Enumerable.Range(1, 6)
            .Select(i => new PageAnalysis(i, 30, 60, 25, ColourTier.FullColour))
            .ToArray();
        var request = new PricingRequest(PaperSize.A4, 4, true, pages, Array.Empty<string>(), PrintMode.Auto, CustomerChoice.Bw);

        var result = PricingEngine.Price(request, Card);

        Assert.Equal(24, result.ColourSides);
        Assert.Equal(12, result.Sheets); // 3 sheets per copy × 4 copies
        Assert.Equal(192.00m, result.Total);
        Assert.False(result.HasSmallColour);
    }

    [Fact]
    public void OddPageDuplex_RoundsSheetsUpPerCopy()
    {
        var pages = Enumerable.Range(1, 3)
            .Select(i => new PageAnalysis(i, 0, 0, 0, ColourTier.Bw))
            .ToArray();
        var request = new PricingRequest(PaperSize.Legal, 3, true, pages, Array.Empty<string>(), PrintMode.Auto, CustomerChoice.Bw);

        var result = PricingEngine.Price(request, Card);

        Assert.Equal(9, result.BwSides);
        Assert.Equal(6, result.Sheets); // 2 sheets per copy × 3
        Assert.Equal(36.00m, result.Total); // 9 × ₱4
    }

    [Fact]
    public void PrintModeBw_ForcesEveryPageToBw_AndRushIsPercentOfSubtotal()
    {
        var pages = new[]
        {
            new PageAnalysis(1, 40, 80, 35, ColourTier.FullColour),
            new PageAnalysis(2, 0, 0, 0, ColourTier.Bw),
        };
        var request = new PricingRequest(PaperSize.A4, 1, false, pages, new[] { "rush" }, PrintMode.Bw, CustomerChoice.Colour);

        var result = PricingEngine.Price(request, Card);

        Assert.Equal(2, result.BwSides);
        Assert.Equal(0, result.ColourSides);
        Assert.Equal(6.00m, result.Subtotal);
        Assert.Equal(1.20m, result.AddOnsTotal); // 20% of ₱6
        Assert.Equal(7.20m, result.Total);
    }

    [Fact]
    public void PaperRates_AreAppliedPerSide()
    {
        var pages = new[] { new PageAnalysis(1, 0, 0, 0, ColourTier.Bw) };
        var request = new PricingRequest(PaperSize.A3, 2, false, pages, Array.Empty<string>(), PrintMode.Auto, CustomerChoice.Bw);

        var result = PricingEngine.Price(request, Card);

        Assert.Equal(2, result.BwSides);
        Assert.Equal(6.00m, result.BwRate);
        Assert.Equal(12.00m, result.Total);
    }

    [Fact]
    public void PageOverride_ChangesTier()
    {
        var pages = new[]
        {
            new PageAnalysis(1, 34, 60, 30, ColourTier.FullColour, Override: ColourTier.Bw),
        };
        var request = new PricingRequest(PaperSize.A4, 1, false, pages, Array.Empty<string>(), PrintMode.Auto, CustomerChoice.Bw);

        var result = PricingEngine.Price(request, Card);

        Assert.Equal(1, result.BwSides);
        Assert.Equal(0, result.ColourSides);
        Assert.Equal(3.00m, result.Total);
    }

    [Fact]
    public void MissingRateRow_Throws()
    {
        var card = new RateCard("Empty", 1, Array.Empty<RateRow>(), Array.Empty<AddOn>());
        var pages = new[] { new PageAnalysis(1, 0, 0, 0, ColourTier.Bw) };
        var request = new PricingRequest(PaperSize.A4, 1, false, pages, Array.Empty<string>(), PrintMode.Auto, CustomerChoice.Bw);

        Assert.Throws<InvalidOperationException>(() => PricingEngine.Price(request, card));
    }
}
