namespace CtrlPrint.Storage;

using CtrlPrint.Core;

/// <summary>Shop profile and behaviour settings stored as key/value rows.</summary>
public sealed record ShopSettings(
    string ShopName = "Reyes Print & Copy",
    string Address = "Davao City",
    string Operator = "Ana",
    string Currency = "₱",
    string ThresholdPreset = "balanced",
    bool AutoDeleteFiles = false,
    string TicketFooter = "Thank you — please check your printout before leaving.")
{
    public ColourThresholds Thresholds => ColourThresholds.FromPreset(ThresholdPreset);
}

public sealed record JobPageRecord(
    int PageNo,
    ColourTier Tier,
    double AreaPct,
    double BboxPct,
    double LargestRegionPct,
    PrintMode ChosenMode,
    bool Overridden);

public sealed record JobChargeRecord(
    string Description,
    int Sides,
    decimal UnitRate,
    decimal Amount);

/// <summary>A saved job, including its immutable rate-card snapshot and per-page modes.</summary>
public sealed record JobRecord(
    long Id,
    int JobNo,
    string CustomerName,
    JobStatus Status,
    PaperSize Paper,
    int Copies,
    bool Duplex,
    PrintMode PrintMode,
    CustomerChoice? Choice,
    int PageCount,
    int BwSides,
    int ColourSides,
    int Sheets,
    bool HasSmallColour,
    decimal Subtotal,
    decimal AddOnsTotal,
    decimal Total,
    int RateCardVersion,
    string Note,
    string FileName,
    long FileSizeBytes,
    IReadOnlyList<JobPageRecord> Pages,
    IReadOnlyList<JobChargeRecord> Charges,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClaimedAt);

/// <summary>Everything needed to persist a priced draft as a queued job.</summary>
public sealed record JobDraft(
    string CustomerName,
    string Note,
    string FileName,
    string OriginalPath,
    long FileSizeBytes,
    int FilePageCount,
    PaperSize? PaperDetected,
    RateCard RateCard,
    PricingRequest Request,
    PricingResult Result);

public sealed record TodaySummary(
    decimal Sales,
    int JobCount,
    int Pages,
    int BwPages,
    int SmallColourPages,
    int FullColourPages,
    int ReadyCount,
    IReadOnlyList<JobRecord> Queue,
    IReadOnlyList<JobRecord> Recent);
