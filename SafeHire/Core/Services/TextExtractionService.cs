using DocumentFormat.OpenXml.Packaging;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;

namespace SafeHire.Core.Services;

public sealed class TextExtractionService : ITextExtractionService
{
    private readonly ILogger<TextExtractionService> _logger;

    public TextExtractionService(ILogger<TextExtractionService> logger)
    {
        _logger = logger;
    }

    public Task<string> ExtractTextAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        _logger.LogInformation("Extracting text from {FileName} ({Bytes} bytes, extension {Extension})", fileName, content.Length, extension);

        var text = extension switch
        {
            ".pdf" => ExtractPdfText(fileName, content),
            ".docx" => ExtractDocxText(content),
            ".txt" => System.Text.Encoding.UTF8.GetString(content),
            _ => System.Text.Encoding.UTF8.GetString(content)
        };
        text = NormalizeExtractedText(text);

        _logger.LogInformation("Extraction complete for {FileName}. Output chars: {Length}", fileName, text.Length);
        return Task.FromResult(text);
    }

    private string ExtractPdfText(string fileName, byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var reader = new PdfReader(stream);
        using var pdf = new PdfDocument(reader);

        var pages = new List<string>();
        var failedPages = 0;
        for (var i = 1; i <= pdf.GetNumberOfPages(); i++)
        {
            try
            {
                pages.Add(PdfTextExtractor.GetTextFromPage(pdf.GetPage(i)));
            }
            catch (Exception ex)
            {
                failedPages++;
                _logger.LogWarning(ex, "PDF extraction failed for {FileName} page {Page}. Skipping page.", fileName, i);
            }
        }

        if (pages.All(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                $"Unable to extract readable text from PDF '{fileName}'. The file appears to use unsupported drawing/clip structures.");
        }

        if (failedPages > 0)
        {
            _logger.LogWarning("PDF extraction for {FileName} completed with {FailedPages} failed pages out of {TotalPages}.",
                fileName, failedPages, pdf.GetNumberOfPages());
        }

        return string.Join(Environment.NewLine, pages);
    }

    private static string ExtractDocxText(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var document = WordprocessingDocument.Open(stream, false);
        return document.MainDocumentPart?.Document.Body?.InnerText ?? string.Empty;
    }

    private static string NormalizeExtractedText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var normalized = text
            .Replace('\0', ' ')
            .Replace('\u00A0', ' ')
            .Replace("ﬀ", "ff", StringComparison.Ordinal)
            .Replace("ﬁ", "fi", StringComparison.Ordinal)
            .Replace("ﬂ", "fl", StringComparison.Ordinal)
            .Replace("ﬃ", "ffi", StringComparison.Ordinal)
            .Replace("ﬄ", "ffl", StringComparison.Ordinal);

        normalized = new string(normalized
            .Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t')
            .ToArray());

        return normalized;
    }
}
