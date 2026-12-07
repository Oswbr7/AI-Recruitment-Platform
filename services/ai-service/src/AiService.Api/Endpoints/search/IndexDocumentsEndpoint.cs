using AiService.Application.Features.Search.IndexDocuments;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AiService.Api.Endpoints.Search;

/// <summary>
/// Indexa documentos para búsqueda semántica (E5): el caller envía los
/// textos (candidatos/vacantes que ya tiene); el ai-service los embebe con
/// nomic-embed-text y los guarda en pgvector. Upsert por (tipo, id).
/// La primera indexación de un lote puede tardar ~1s por documento.
/// </summary>
public sealed class IndexDocumentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/search/index", Handle)
            .WithName("IndexDocuments")
            .WithTags("Search")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        IndexDocumentsCommand command,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return Results.Ok(Result<IndexDocumentsResult>.Ok(
            result,
            $"{result.Indexed} document(s) indexed."));
    }
}
