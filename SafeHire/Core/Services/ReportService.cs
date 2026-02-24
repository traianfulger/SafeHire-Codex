using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SafeHire.Core.Models;

namespace SafeHire.Core.Services;

public sealed class ReportService(ILogger<ReportService> logger) : IReportService
{
    public Task<byte[]> GenerateBatchReportAsync(BatchAuditResult result, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Generating PDF report for {Count} candidates.", result.Candidates.Count);
        QuestPDF.Settings.License = LicenseType.Community;

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(24);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Column(column =>
                {
                    column.Item().Text("SafeHire Private Agentic Audit").FontSize(20).Bold();
                    column.Item().Text($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm}").FontColor(Colors.Grey.Darken1);
                });

                page.Content().Column(column =>
                {
                    column.Spacing(10);

                    column.Item().Text("Ranked Candidates").FontSize(14).Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2.5f);
                            cols.RelativeColumn(4.5f);
                            cols.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Alias").Bold();
                            header.Cell().Text("Source").Bold();
                            header.Cell().Text("Score").Bold();
                        });

                        foreach (var candidate in result.Candidates)
                        {
                            table.Cell().Text(NormalizeForReport(FormatAlias(candidate.CandidateAlias)));
                            table.Cell().Text(NormalizeForReport(candidate.OriginalFileName));
                            table.Cell().Text(candidate.WeightedScore.ToString());
                        }
                    });

                    foreach (var candidate in result.Candidates)
                    {
                        column.Item().PaddingTop(8).Text($"{NormalizeForReport(FormatAlias(candidate.CandidateAlias))} audit path").FontSize(12).Bold();
                        foreach (var finding in candidate.Findings)
                        {
                            column.Item().Text($"- {NormalizeForReport(finding.ProofPoint)}: {finding.Score} | {NormalizeForReport(finding.Reasoning)}");
                        }
                    }
                });
            });
        }).GeneratePdf();

        logger.LogInformation("PDF report generation complete. Bytes: {Bytes}", bytes.Length);
        return Task.FromResult(bytes);
    }

    private static string NormalizeForReport(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value
            .Replace('\0', ' ')
            .Replace('\u00A0', ' ')
            .Replace("ﬀ", "ff", StringComparison.Ordinal)
            .Replace("ﬁ", "fi", StringComparison.Ordinal)
            .Replace("ﬂ", "fl", StringComparison.Ordinal);

        normalized = new string(normalized.Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t').ToArray());
        return normalized.Trim();
    }

    private static string FormatAlias(string alias)
    {
        return alias.Replace("{{", string.Empty, StringComparison.Ordinal)
            .Replace("}}", string.Empty, StringComparison.Ordinal);
    }
}
