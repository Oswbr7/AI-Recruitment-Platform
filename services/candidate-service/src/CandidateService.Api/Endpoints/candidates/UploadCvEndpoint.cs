using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Candidates.UploadCv;
using MediatR;

namespace CandidateService.Api.Endpoints.Candidates;

/// <summary>
/// Sube el CV del candidato (multipart/form-data, campo "file"). PDF o
/// DOCX, máximo 10 MB (StorageOptions:MaxFileSizeMb). Etapa 3,
/// docs/ai-roadmap.md.
/// </summary>
public sealed class UploadCvEndpoint : IEndpoint
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/candidates/{id:guid}/cv", Handle)
            .WithName("UploadCv")
            .WithTags("Candidates")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"))
            // Minimal API con IFormFile exige antiforgery por defecto; la
            // auth aquí es JWT Bearer (no cookies), no aplica.
            .DisableAntiforgery();
    }

    private static async Task<IResult> Handle(
        Guid id,
        IFormFile file,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0)
            return Results.BadRequest(Result.Failure("El archivo está vacío."));

        if (file.Length > MaxFileSizeBytes)
            return Results.BadRequest(Result.Failure("El CV supera el máximo de 10 MB."));

        await using var stream = file.OpenReadStream();

        var response = await sender.Send(
            new UploadCvCommand(id, file.FileName, file.ContentType, stream),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Candidate not found."));

        return Results.Ok(Result<Application.Features.Candidates.GetCandidates.CandidateResponse>.Ok(
            response,
            "CV uploaded."));
    }
}
