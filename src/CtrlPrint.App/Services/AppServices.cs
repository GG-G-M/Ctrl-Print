using CtrlPrint.Analysis;
using CtrlPrint.Core;

namespace CtrlPrint.App.Services;

/// <summary>Files dropped or picked for analysis are staged under the app data folder until the job is saved.</summary>
public sealed class AnalysisService
{
    public const long MaxFileBytes = 100 * 1024 * 1024;
    private readonly string _uploadsDirectory;

    public AnalysisService(string uploadsDirectory)
    {
        _uploadsDirectory = uploadsDirectory;
        Directory.CreateDirectory(_uploadsDirectory);
    }

    public string CreateUploadPath(string originalFileName)
    {
        var extension = Path.GetExtension(originalFileName);
        if (string.IsNullOrWhiteSpace(extension) || extension.Length > 10) extension = ".bin";
        return Path.Combine(_uploadsDirectory, $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}{extension.ToLowerInvariant()}");
    }

    public DocumentProbe Probe(string path) => DocumentIntake.Probe(path);

    public DocumentReport Analyse(string path, ColourThresholds thresholds, IProgress<PageAnalysis>? progress = null) =>
        DocumentIntake.Analyse(path, thresholds, DocumentIntake.DefaultDpi, progress);

    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / 1024.0 / 1024.0:0.0} MB",
        >= 1024 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes} B"
    };

    public static string FileTag(string fileName)
    {
        var ext = Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant();
        return string.IsNullOrEmpty(ext) ? "FILE" : ext;
    }
}

/// <summary>Compact paper names for tight UI (rate rows, job meta).</summary>
public static class PaperDisplay
{
    public static string Short(this PaperSize paper) => paper switch
    {
        PaperSize.A4 => "A4",
        PaperSize.Legal => "Legal",
        PaperSize.A3 => "A3",
        PaperSize.Photo4R => "Photo 4R",
        _ => paper.ToString()
    };
}

/// <summary>Lets the settings page tell the masthead to reload the shop profile.</summary>
public sealed class ShopNotifier
{
    public event Action? Changed;
    public void NotifyChanged() => Changed?.Invoke();
}
