namespace CtrlPrint.Core;

public sealed record QuotePair(
    bool HasSmallColour,
    PricingResult? BwChoice,
    PricingResult? ColourChoice,
    decimal Savings)
{
    /// <summary>Shown when no page needs the customer ask — the single price.</summary>
    public PricingResult? Single => HasSmallColour ? null : (BwChoice ?? ColourChoice);
}

/// <summary>
/// Prices a job from its per-page tiers and the shop's rate card (Requirements §2.3).
/// Charge by the mode actually printed; small-colour pages follow <see cref="CustomerChoice"/> in Auto mode.
/// </summary>
public static class PricingEngine
{
    public static PricingResult Price(PricingRequest request, RateCard card)
    {
        if (request.Copies < 1)
            throw new ArgumentOutOfRangeException(nameof(request), "Copies must be at least 1.");
        if (request.Pages.Count == 0)
            throw new ArgumentOutOfRangeException(nameof(request), "A job needs at least one page.");

        var row = card.Row(request.Paper);
        var pages = request.Pages.Count;
        int bwPages = 0, colourPages = 0;
        var hasSmallColour = false;

        foreach (var page in request.Pages)
        {
            var tier = page.EffectiveTier;
            if (tier == ColourTier.SmallColour) hasSmallColour = true;

            var printedColour = request.Mode switch
            {
                PrintMode.Bw => false,
                PrintMode.Colour => true,
                _ => tier switch
                {
                    ColourTier.FullColour => true,
                    ColourTier.SmallColour => request.Choice == CustomerChoice.Colour,
                    _ => false
                }
            };

            if (printedColour) colourPages++; else bwPages++;
        }

        var bwSides = bwPages * request.Copies;
        var colourSides = colourPages * request.Copies;
        var sheetsPerCopy = request.Duplex ? (pages + 1) / 2 : pages;
        var sheets = sheetsPerCopy * request.Copies;

        var bwCharge = bwSides * row.BwPerSide;
        var colourCharge = colourSides * row.ColourPerSide;
        var printSubtotal = bwCharge + colourCharge;

        if (request.Duplex && row.DuplexDiscountPct > 0m)
            printSubtotal -= Round(printSubtotal * row.DuplexDiscountPct / 100m);

        var lines = new List<PricingLine>
        {
            new($"{bwSides} B&W sides × ₱{row.BwPerSide:0.00}", bwSides, row.BwPerSide, Round(bwCharge)),
            new($"{colourSides} colour sides × ₱{row.ColourPerSide:0.00}", colourSides, row.ColourPerSide, Round(colourCharge)),
        };

        if (request.Duplex && row.DuplexDiscountPct > 0m)
        {
            var discount = Round(printSubtotal - Round(bwCharge + colourCharge));
            lines.Add(new($"Duplex discount {row.DuplexDiscountPct:0.#}%", 0, 0m, discount));
        }

        decimal addOnsTotal = 0m;
        foreach (var id in request.AddOnIds.Distinct())
        {
            var addOn = card.FindAddOn(id)
                ?? throw new InvalidOperationException($"Unknown or inactive add-on '{id}'.");
            var amount = addOn.Kind == AddOnKind.Percent
                ? Round(printSubtotal * addOn.Amount / 100m)
                : Round(addOn.Amount);
            addOnsTotal += amount;
            lines.Add(new(addOn.Kind == AddOnKind.Percent
                ? $"{addOn.Name} +{addOn.Amount:0.#}%"
                : addOn.Name, 1, addOn.Kind == AddOnKind.Percent ? addOn.Amount : amount, amount));
        }

        var subtotal = Round(printSubtotal);
        var total = Round(subtotal + addOnsTotal);

        return new PricingResult(
            request.Paper,
            request.Copies,
            request.Duplex,
            pages,
            bwSides,
            colourSides,
            sheets,
            row.BwPerSide,
            row.ColourPerSide,
            lines,
            subtotal,
            Round(addOnsTotal),
            total,
            request.Choice,
            hasSmallColour);
    }

    /// <summary>
    /// Computes both quotes for the small-colour ask: small-colour pages as B&amp;W and as Colour.
    /// When no page is small colour the pair carries one price (both equal).
    /// </summary>
    public static QuotePair QuoteBoth(PricingRequest request, RateCard card)
    {
        var bwQuote = Price(request with { Choice = CustomerChoice.Bw }, card);
        var colourQuote = Price(request with { Choice = CustomerChoice.Colour }, card);
        return new QuotePair(
            bwQuote.HasSmallColour || colourQuote.HasSmallColour,
            bwQuote,
            colourQuote,
            colourQuote.Total - bwQuote.Total);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
