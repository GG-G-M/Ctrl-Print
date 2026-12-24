namespace CtrlPrint.Core;

public enum PaperSize
{
    A4,
    Legal,
    A3,
    Photo4R
}

public static class PaperSizeExtensions
{
    public static string Label(this PaperSize paper) => paper switch
    {
        PaperSize.A4 => "A4 · Short",
        PaperSize.Legal => "Legal · Long",
        PaperSize.A3 => "A3",
        PaperSize.Photo4R => "Photo 4R",
        _ => paper.ToString()
    };
}

public enum ColourTier
{
    Bw,
    SmallColour,
    FullColour
}

public enum PrintMode
{
    Auto,
    Bw,
    Colour
}

public enum CustomerChoice
{
    Bw,
    Colour
}

public enum AddOnKind
{
    Fixed,
    Percent
}

public enum JobStatus
{
    Draft,
    Queued,
    Printing,
    Ready,
    Claimed,
    Void
}

public sealed record RateRow(PaperSize Paper, decimal BwPerSide, decimal ColourPerSide, decimal DuplexDiscountPct = 0m);

public sealed record AddOn(string Id, string Name, AddOnKind Kind, decimal Amount, bool Active = true);

public sealed record RateCard(
    string Name,
    int Version,
    IReadOnlyList<RateRow> Rows,
    IReadOnlyList<AddOn> AddOns)
{
    public RateRow Row(PaperSize paper) =>
        Rows.FirstOrDefault(r => r.Paper == paper)
        ?? throw new InvalidOperationException($"Rate card '{Name}' has no row for {paper}.");

    public AddOn? FindAddOn(string id) =>
        AddOns.FirstOrDefault(a => a.Id == id && a.Active);

    /// <summary>The sample card used in every mockup (A4 ₱3/₱8, Legal ₱4/₱10, A3 ₱6/₱15, Photo 4R ₱12/₱20).</summary>
    public static RateCard Sample() => new(
        "Reyes Print & Copy — default",
        1,
        new[]
        {
            new RateRow(PaperSize.A4, 3m, 8m),
            new RateRow(PaperSize.Legal, 4m, 10m),
            new RateRow(PaperSize.A3, 6m, 15m),
            new RateRow(PaperSize.Photo4R, 12m, 20m),
        },
        new[]
        {
            new AddOn("binding", "Binding", AddOnKind.Fixed, 25m),
            new AddOn("lamination", "Lamination", AddOnKind.Fixed, 20m),
            new AddOn("rush", "Rush", AddOnKind.Percent, 20m),
        });
}

/// <summary>Per-page colour analysis result. <see cref="Override"/> lets the operator force a tier by hand.</summary>
public sealed record PageAnalysis(
    int PageNumber,
    double AreaPct,
    double BboxPct,
    double LargestRegionPct,
    ColourTier Tier,
    ColourTier? Override = null)
{
    public ColourTier EffectiveTier => Override ?? Tier;
}

public sealed record PricingRequest(
    PaperSize Paper,
    int Copies,
    bool Duplex,
    IReadOnlyList<PageAnalysis> Pages,
    IReadOnlyList<string> AddOnIds,
    PrintMode Mode,
    CustomerChoice Choice);

public sealed record PricingLine(string Description, int Sides, decimal UnitRate, decimal Amount);

public sealed record PricingResult(
    PaperSize Paper,
    int Copies,
    bool Duplex,
    int Pages,
    int BwSides,
    int ColourSides,
    int Sheets,
    decimal BwRate,
    decimal ColourRate,
    IReadOnlyList<PricingLine> Lines,
    decimal Subtotal,
    decimal AddOnsTotal,
    decimal Total,
    CustomerChoice? Choice,
    bool HasSmallColour);
