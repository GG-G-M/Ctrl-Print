namespace CtrlPrint.Analysis;

using System.Runtime.InteropServices;
using CtrlPrint.Core;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;

/// <summary>A user-facing intake failure (corrupt, encrypted or unsupported file).</summary>
public sealed class DocumentIntakeException : Exception
{
    public DocumentIntakeException(string message, Exception? inner = null) : base(message, inner) { }
}

public sealed record DocumentReport(
    string FileName,
    string Extension,
    long SizeBytes,
    int PageCount,
    PaperSize? DetectedPaper,
    double WidthMm,
    double HeightMm,
    IReadOnlyList<PageAnalysis> Pages);

/// <summary>Fast geometry-only result shown as soon as a file is dropped (page count + paper size).</summary>
public sealed record DocumentProbe(
    int PageCount,
    PaperSize? DetectedPaper,
    double WidthMm,
    double HeightMm);

/// <summary>
/// Drop-in document analysis (FR-01 → FR-05): counts pages, reads paper geometry from the PDF MediaBox,
/// renders each page with PDFium at ~150 DPI and classifies its colour tier.
/// Supports PDF, PNG, JPG/JPEG, BMP and WebP images (single page; paper is chosen by the operator).
/// </summary>
public static class DocumentIntake
{
    public const int DefaultDpi = 150;

    public static readonly string[] SupportedExtensions = { ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".webp" };

    public static bool IsSupported(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Reads page count and paper geometry only — fast enough to run before rendering starts.</summary>
    public static DocumentProbe Probe(string path)
    {
        if (!File.Exists(path))
            throw new DocumentIntakeException("That file no longer exists.");

        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".pdf")
        {
            try
            {
                using var document = PdfDocument.Open(path);
                if (document.NumberOfPages == 0) throw new DocumentIntakeException("This PDF has no pages.");
                var first = document.GetPage(1);
                var widthMm = PaperSizes.PointsToMm((double)first.Width);
                var heightMm = PaperSizes.PointsToMm((double)first.Height);
                return new DocumentProbe(document.NumberOfPages, PaperSizes.DetectMm(widthMm, heightMm), widthMm, heightMm);
            }
            catch (DocumentIntakeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new DocumentIntakeException("Can't read this PDF — it may be password-protected or damaged. Enter the pages manually.", ex);
            }
        }

        if (SupportedExtensions.Contains(extension))
        {
            try
            {
                using var stream = File.OpenRead(path);
                using var codec = SKCodec.Create(stream);
                if (codec is null) throw new DocumentIntakeException("Can't read this image. Try a PNG or JPG.");
                return new DocumentProbe(1, null, 0, 0);
            }
            catch (DocumentIntakeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new DocumentIntakeException("Can't read this image. Try a PNG or JPG.", ex);
            }
        }

        throw new DocumentIntakeException("Unsupported file type. Drop a PDF, PNG or JPG.");
    }

    public static DocumentReport Analyse(
        string path,
        ColourThresholds? thresholds = null,
        int dpi = DefaultDpi,
        IProgress<PageAnalysis>? progress = null)
    {
        if (!File.Exists(path))
            throw new DocumentIntakeException("That file no longer exists.");

        var thresholdsValue = thresholds ?? ColourThresholds.Balanced;
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var fileName = Path.GetFileName(path);
        var sizeBytes = new FileInfo(path).Length;

        if (extension == ".pdf") return AnalysePdf(path, fileName, sizeBytes, thresholdsValue, dpi, progress);
        if (SupportedExtensions.Contains(extension))
            return AnalyseImage(path, fileName, extension, sizeBytes, thresholdsValue, progress);

        throw new DocumentIntakeException("Unsupported file type. Drop a PDF, PNG or JPG.");
    }

    private static DocumentReport AnalysePdf(
        string path,
        string fileName,
        long sizeBytes,
        ColourThresholds thresholds,
        int dpi,
        IProgress<PageAnalysis>? progress)
    {
        int pageCount;
        double widthPt, heightPt;
        try
        {
            using var document = PdfDocument.Open(path);
            pageCount = document.NumberOfPages;
            if (pageCount == 0) throw new DocumentIntakeException("This PDF has no pages.");
            var first = document.GetPage(1);
            widthPt = (double)first.Width;
            heightPt = (double)first.Height;
        }
        catch (DocumentIntakeException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DocumentIntakeException("Can't read this PDF — it may be password-protected or damaged. Enter the pages manually.", ex);
        }

        var bytes = File.ReadAllBytes(path);
        var pages = new List<PageAnalysis>(pageCount);

        for (var pageNo = 1; pageNo <= pageCount; pageNo++)
        {
            try
            {
                using var bitmap = Conversion.ToImage(bytes, page: pageNo - 1, options: new RenderOptions(dpi));
                var analysis = AnalyseBitmap(bitmap, pageNo, thresholds);
                pages.Add(analysis);
                progress?.Report(analysis);
            }
            catch (Exception ex)
            {
                throw new DocumentIntakeException($"Can't render page {pageNo} of this PDF. Enter the pages manually.", ex);
            }
        }

        var widthMm = PaperSizes.PointsToMm(widthPt);
        var heightMm = PaperSizes.PointsToMm(heightPt);

        return new DocumentReport(
            fileName,
            ".pdf",
            sizeBytes,
            pageCount,
            PaperSizes.DetectMm(widthMm, heightMm),
            widthMm,
            heightMm,
            pages);
    }

    private static DocumentReport AnalyseImage(
        string path,
        string fileName,
        string extension,
        long sizeBytes,
        ColourThresholds thresholds,
        IProgress<PageAnalysis>? progress)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var bitmap = SKBitmap.Decode(stream);
            if (bitmap is null) throw new DocumentIntakeException("Can't read this image. Try a PNG or JPG.");

            var page = AnalyseBitmap(bitmap, 1, thresholds);
            progress?.Report(page);

            // Images carry no physical page box we trust; paper is operator-selected (defaults to A4).
            return new DocumentReport(fileName, extension, sizeBytes, 1, null, 0, 0, new[] { page });
        }
        catch (DocumentIntakeException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DocumentIntakeException("Can't read this image. Try a PNG or JPG.", ex);
        }
    }

    private static PageAnalysis AnalyseBitmap(SKBitmap source, int pageNo, ColourThresholds thresholds)
    {
        using var bgra = source.ColorType == SKColorType.Bgra8888 ? null : source.Copy(SKColorType.Bgra8888);
        var bitmap = bgra ?? source;

        var width = bitmap.Width;
        var height = bitmap.Height;
        if (width <= 0 || height <= 0)
            throw new DocumentIntakeException("This page has no drawable pixels.");

        var pixelCount = checked(width * height);
        var raw = new byte[pixelCount * 4];
        var ptr = bitmap.GetPixels();
        if (ptr == IntPtr.Zero)
            throw new DocumentIntakeException("This page has no drawable pixels.");
        Marshal.Copy(ptr, raw, 0, raw.Length);

        var rgb = new byte[pixelCount * 3];
        for (int i = 0, j = 0; i < raw.Length; i += 4)
        {
            rgb[j++] = raw[i + 2];
            rgb[j++] = raw[i + 1];
            rgb[j++] = raw[i];
        }

        var (metrics, tier) = ColourAnalyzer.AnalyseAndClassify(rgb, width, height, thresholds);
        return new PageAnalysis(pageNo, metrics.AreaPct, metrics.BboxPct, metrics.LargestRegionPct, tier);
    }
}
