using BuildingBlocks.Application.Abstractions.Storage;
using CandidateService.Domain.Repositories;

namespace CandidateService.Api.Endpoints.Candidates;

/// <summary>Descarga el CV del candidato (el archivo original).</summary>
public sealed class DownloadCvEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/candidates/{id:guid}/cv", Handle)
            .WithName("DownloadCv")
            .WithTags("Candidates")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ICandidateRepository candidates,
        IFileStorage storage,
        CancellationToken cancellationToken)
    {
        var candidate = await candidates.GetByIdAsync(id, cancellationToken);

        if (candidate is null)
            return Results.NotFound();

        if (candidate.CvStorageKey is null || candidate.CvContentType is null)
            return Results.NotFound();

        var stream = await storage.OpenReadAsync(candidate.CvStorageKey, cancellationToken);

        if (stream is null)
            return Results.NotFound();

        return Results.File(
            stream,
            candidate.CvContentType,
            candidate.CvFileName ?? "cv");
    }
}
