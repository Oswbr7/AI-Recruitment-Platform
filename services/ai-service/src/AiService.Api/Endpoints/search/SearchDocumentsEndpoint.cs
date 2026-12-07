using AiService.Application.Abstractions.Search;
using AiService.Application.Features.Search.SearchCandidates;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AiService.Api.Endpoints.Search;

/// <summary>
/// Búsqueda semántica sobre documentos indexados (E5): embebe la consulta
/// y devuelve el top-K por similitud coseno.
/// </summary>
public sealed class SearchDocumentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/search", Handle)
            .WithName("SearchDocuments")
            .WithTags("Search")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        ISender sender,
        CancellationToken cancellationToken,
        string q,
        string sourceType = "candidate",
        int limit = 5)
    {
        var results = await sender.Send(
            new SearchDocumentsQuery(q, sourceType, limit),
            cancellationToken);

        return Results.Ok(Result<IReadOnlyList<SearchHit>>.Ok(results));
    }
}
