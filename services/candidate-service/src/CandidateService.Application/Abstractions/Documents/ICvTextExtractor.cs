namespace CandidateService.Application.Abstractions.Documents;

/// <summary>
/// Extracción de texto plano de CVs (PDF/DOCX) — Etapa 3,
/// docs/ai-roadmap.md. El texto alimenta el prompt de parsing con IA.
/// </summary>
public interface ICvTextExtractor
{
    /// <summary>
    /// Extrae el texto del CV. Lanza InvalidOperationException si el
    /// formato no está soportado o el archivo está corrupto.
    /// </summary>
    Task<string> ExtractAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken);
}
