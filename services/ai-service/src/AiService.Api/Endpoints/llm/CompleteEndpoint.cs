using BuildingBlocks.Application.Common.Http;

namespace AiService.Api.Endpoints.Llm;

/// <summary>
/// Gateway LLM consolidado (docs/ai-roadmap.md): los servicios consumidores
/// (job/candidate/interview) enrutan aquí sus completions en vez de llamar a
/// Ollama cada uno por su lado. Un solo punto para modelo, timeout,
/// reintentos, logging de costos y fallback de proveedores. El JWT del
/// usuario se propaga en el header Authorization (los handlers de los
/// servicios llaman dentro de un request autenticado).
/// </summary>
public sealed class CompleteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/llm/complete", Handle)
            .WithName("LlmComplete")
            .WithTags("Llm")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        CompleteRequest request,
        BuildingBlocks.Application.Abstractions.AI.ILlmClient llm,
        BuildingBlocks.Application.Abstractions.AI.AiOptions options,
        CancellationToken cancellationToken)
    {
        if (!options.Enabled)
            return Results.Json(
                Result.Failure("La IA no está habilitada en el gateway (Ai:Enabled=false)."),
                statusCode: StatusCodes.Status409Conflict);

        if (string.IsNullOrWhiteSpace(request.SystemPrompt) ||
            string.IsNullOrWhiteSpace(request.UserPrompt))
        {
            return Results.BadRequest(
                Result.Failure("systemPrompt y userPrompt son requeridos."));
        }

        var content = await llm.CompleteAsync(
            request.SystemPrompt,
            request.UserPrompt,
            cancellationToken);

        return Results.Ok(Result<string>.Ok(content));
    }
}

public sealed record CompleteRequest(
    string SystemPrompt,
    string UserPrompt);
