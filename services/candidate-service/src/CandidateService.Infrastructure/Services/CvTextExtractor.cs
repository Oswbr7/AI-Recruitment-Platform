using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using CandidateService.Application.Abstractions.Documents;
using UglyToad.PdfPig;

namespace CandidateService.Infrastructure.Services;

/// <summary>
/// Extracción de texto de CVs:
/// - PDF: UglyToad.PdfPig (texto por página, concatenado).
/// - DOCX: ZIP nativo — word/document.xml con tags XML eliminados.
/// </summary>
public sealed partial class CvTextExtractor : ICvTextExtractor
{
    public const string PdfContentType = "application/pdf";

    public const string DocxContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public async Task<string> ExtractAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken)
    {
        return contentType switch
        {
            PdfContentType => ExtractPdf(content),
            DocxContentType => await ExtractDocxAsync(content, cancellationToken),
            _ => throw new InvalidOperationException(
                $"Formato de CV no soportado: '{contentType}'. Usa PDF o DOCX."),
        };
    }

    private static string ExtractPdf(Stream content)
    {
        try
        {
            using var document = PdfDocument.Open(content);
            var builder = new StringBuilder();

            foreach (var page in document.GetPages())
                builder.AppendLine(page.Text);

            return builder.ToString();
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException(
                "No se pudo leer el PDF (¿está corrupto o protegido?).", ex);
        }
    }

    private static async Task<string> ExtractDocxAsync(
        Stream content,
        CancellationToken cancellationToken)
    {
        try
        {
            using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            var entry = archive.GetEntry("word/document.xml")
                ?? throw new InvalidOperationException("El DOCX no contiene word/document.xml.");

            using var reader = new StreamReader(entry.Open());
            var xml = await reader.ReadToEndAsync(cancellationToken);

            // Los tags de Word separan runs; los convertimos en espacios y
            // limpiamos entidades básicas.
            var text = XmlTagRegex().Replace(xml, " ");
            return System.Net.WebUtility.HtmlDecode(text);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidOperationException(
                "No se pudo leer el DOCX (¿está corrupto?).", ex);
        }
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex XmlTagRegex();
}
