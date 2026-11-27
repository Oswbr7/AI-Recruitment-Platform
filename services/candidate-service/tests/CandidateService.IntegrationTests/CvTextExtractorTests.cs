using System.IO.Compression;
using System.Text;
using CandidateService.Infrastructure.Services;

namespace CandidateService.Tests.Features.Candidates.Cv;

/// <summary>
/// Extracción de texto de CVs: DOCX (roundtrip en memoria) y PDF (generado
/// programáticamente con xref válido — prueba el path real de PdfPig).
/// </summary>
public class CvTextExtractorTests
{
    private readonly CvTextExtractor _extractor = new();

    [Fact]
    public async Task Extract_Docx_ReturnsText()
    {
        var bytes = BuildDocx("Hola Backend Developer .NET con PostgreSQL");

        using var stream = new MemoryStream(bytes);
        var text = await _extractor.ExtractAsync(
            stream,
            CvTextExtractor.DocxContentType,
            CancellationToken.None);

        Assert.Contains("Backend Developer", text);
        Assert.Contains("PostgreSQL", text);
    }

    [Fact]
    public async Task Extract_Pdf_ReturnsText()
    {
        var bytes = BuildMinimalPdf("Hola Mundo PDF");

        using var stream = new MemoryStream(bytes);
        var text = await _extractor.ExtractAsync(
            stream,
            CvTextExtractor.PdfContentType,
            CancellationToken.None);

        Assert.Contains("Hola Mundo PDF", text);
    }

    [Fact]
    public async Task Extract_UnsupportedFormat_Throws()
    {
        using var stream = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _extractor.ExtractAsync(stream, "image/png", CancellationToken.None));
    }

    /// <summary>DOCX mínimo válido: ZIP con [Content_Types].xml + word/document.xml.</summary>
    private static byte[] BuildDocx(string text)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="xml" ContentType="application/xml"/>
                </Types>
                """);
            WriteEntry(archive, "word/document.xml", $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body>
                </w:document>
                """);
        }
        return ms.ToArray();
    }

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    /// <summary>PDF de una página con texto, xref calculado (válido para PdfPig).</summary>
    private static byte[] BuildMinimalPdf(string text)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            null!, // contenido, se arma abajo
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        };

        var contentStream = $"BT /F1 18 Tf 72 720 Td ({text}) Tj ET";
        objects[3] = $"<< /Length {contentStream.Length} >>\nstream\n{contentStream}\nendstream";

        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();

        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(sb.ToString()));
            sb.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(sb.ToString());
        sb.Append($"xref\n0 {objects.Count + 1}\n");
        sb.Append("0000000000 65535 f \n");
        foreach (var offset in offsets)
            sb.Append($"{offset:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");

        return Encoding.ASCII.GetBytes(sb.ToString());
    }
}
