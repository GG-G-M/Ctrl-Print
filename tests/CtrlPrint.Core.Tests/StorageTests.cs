using CtrlPrint.Core;
using CtrlPrint.Storage;

namespace CtrlPrint.Core.Tests;

public class StorageTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"ctrlprint-test-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_path)) File.Delete(_path);
    }

    private CtrlPrintStore NewStore()
    {
        var store = new CtrlPrintStore(_path);
        store.Initialize();
        return store;
    }

    private static (PricingRequest Request, PricingResult Result) SampleQuote()
    {
        var pages = new[]
        {
            new PageAnalysis(1, 0.05, 2, 0.02, ColourTier.Bw),
            new PageAnalysis(2, 1.4, 1.8, 1.3, ColourTier.SmallColour),
            new PageAnalysis(3, 34, 62, 30, ColourTier.FullColour),
        };
        var request = new PricingRequest(PaperSize.A4, 1, true, pages, new[] { "binding" }, PrintMode.Auto, CustomerChoice.Bw);
        return (request, PricingEngine.Price(request, RateCard.Sample()));
    }

    [Fact]
    public void Initialize_SeedsSampleCardAndSettings()
    {
        var store = NewStore();

        var card = store.GetRateCard();
        Assert.Equal(1, card.Version);
        Assert.Equal(4, card.Rows.Count);
        Assert.Equal(3m, card.Row(PaperSize.A4).BwPerSide);
        Assert.Equal(8m, card.Row(PaperSize.A4).ColourPerSide);
        Assert.NotNull(card.FindAddOn("binding"));

        var settings = store.GetSettings();
        Assert.Equal("Reyes Print & Copy", settings.ShopName);
        Assert.Equal("balanced", settings.ThresholdPreset);
        Assert.True(File.Exists(_path));

        // Idempotent re-initialisation does not duplicate the seed card.
        store.Initialize();
        Assert.Equal(1, store.GetRateCard().Version);
    }

    [Fact]
    public void SaveJob_StoresSnapshotPagesAndCharges_AndIncrementsJobNumber()
    {
        var store = NewStore();
        var (request, result) = SampleQuote();
        var draft = new JobDraft("Reyes, J.", "Ch 1–3", "thesis.pdf", @"C:\tmp\thesis.pdf", 123456, 3, PaperSize.A4, store.GetRateCard(), request, result);
        var now = new DateTimeOffset(2026, 12, 25, 19, 38, 0, TimeSpan.FromHours(8));

        var job = store.SaveJob(draft, now);

        Assert.Equal(1042, job.JobNo);
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal(39.00m, job.Total); // 2 B&W × ₱3 + 1 colour × ₱8 + binding ₱25
        Assert.Equal(1, job.RateCardVersion);

        var loaded = store.GetJob(job.Id)!;
        Assert.Equal("Reyes, J.", loaded.CustomerName);
        Assert.Equal(3, loaded.Pages.Count);
        Assert.Equal(PrintMode.Colour, loaded.Pages[2].ChosenMode); // full colour stays colour
        Assert.Equal(PrintMode.Bw, loaded.Pages[1].ChosenMode);     // small colour printed B&W
        Assert.Equal(3, loaded.Charges.Count);                      // B&W, colour, binding
        Assert.Equal(6m, loaded.Charges[0].Amount);
        Assert.Equal(8m, loaded.Charges[1].Amount);
        Assert.Equal(25m, loaded.Charges[2].Amount);

        var (request2, result2) = SampleQuote();
        var second = store.SaveJob(draft with { CustomerName = "Lim, K.", Request = request2, Result = result2 }, now);
        Assert.Equal(1043, second.JobNo);
    }

    [Fact]
    public void GetToday_AggregatesSalesPagesMixQueueAndReady()
    {
        var store = NewStore();
        var (request, result) = SampleQuote();
        var draft = new JobDraft("Reyes, J.", "", "thesis.pdf", "", 100, 3, PaperSize.A4, store.GetRateCard(), request, result);
        var now = new DateTimeOffset(2026, 12, 25, 19, 38, 0, TimeSpan.FromHours(8));
        var job = store.SaveJob(draft, now);

        store.UpdateJobStatus(job.Id, JobStatus.Ready, now.AddMinutes(5));
        var today = store.GetToday(now.AddHours(1));

        Assert.Equal(39.00m, today.Sales);
        Assert.Equal(1, today.JobCount);
        Assert.Equal(3, today.Pages);
        Assert.Equal(1, today.BwPages);
        Assert.Equal(1, today.SmallColourPages);
        Assert.Equal(1, today.FullColourPages);
        Assert.Equal(1, today.ReadyCount);
        Assert.Empty(today.Queue);
        Assert.Single(today.Recent);

        var yesterday = store.GetToday(now.AddDays(-1));
        Assert.Equal(0m, yesterday.Sales);
    }

    [Fact]
    public void SaveRateCard_CreatesNewVersion_AndOldJobsKeepTheirSnapshotVersion()
    {
        var store = NewStore();
        var (request, result) = SampleQuote();
        var draft = new JobDraft("Dela Cruz", "", "a.pdf", "", 10, 3, PaperSize.A4, store.GetRateCard(), request, result);
        var job = store.SaveJob(draft);

        var oldCard = store.GetRateCard();
        var updated = oldCard with
        {
            Name = "Reyes Print & Copy — 2027",
            Rows = oldCard.Rows.Select(r => r.Paper == PaperSize.A4 ? r with { BwPerSide = 3.5m, ColourPerSide = 9m } : r).ToList()
        };
        var saved = store.SaveRateCard(updated);

        Assert.Equal(2, saved.Version);
        Assert.Equal(2, store.GetRateCard().Version);
        Assert.Equal(3.5m, store.GetRateCard().Row(PaperSize.A4).BwPerSide);
        Assert.Equal(1, store.GetJob(job.Id)!.RateCardVersion);
    }

    [Fact]
    public void Settings_RoundTrip()
    {
        var store = NewStore();
        var settings = store.GetSettings() with { ShopName = "Davao Print Hub", ThresholdPreset = "lenient", AutoDeleteFiles = true };
        store.SaveSettings(settings);

        var loaded = store.GetSettings();
        Assert.Equal("Davao Print Hub", loaded.ShopName);
        Assert.Equal("lenient", loaded.ThresholdPreset);
        Assert.True(loaded.AutoDeleteFiles);
        Assert.Equal(ColourThresholds.Lenient, loaded.Thresholds);
    }
}
