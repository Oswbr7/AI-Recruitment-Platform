using BuildingBlocks.Application.Abstractions.AI;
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

        // Routing por tarea: string case-insensitive -> AiTask; inválido o
        // ausente cae en General (modelo por defecto). Nunca 400 por esto.
        var task = ParseTask(request.Task);

        var content = await llm.CompleteAsync(
            request.SystemPrompt,
            request.UserPrompt,
            task,
            cancellationToken);

        return Results.Ok(Result<string>.Ok(content));
    }

    private static AiTask ParseTask(string? task)
    {
        if (!string.IsNullOrWhiteSpace(task) &&
            Enum.TryParse<AiTask>(task.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return AiTask.General;
    }
}

/// <summary>
/// <paramref name="Task"/> es el nombre (case-insensitive) de un
/// <see cref="AiTask"/>: "jobInsights", "skillsExtraction", "cvParsing",
/// "matchingRerank", "interviewQuestions", "feedbackSummary". Ausente o
/// desconocido → General (modelo por defecto). El modelo por tarea se
/// configura en Ai:Models:{Tarea} de ESTE servicio (último salto).
/// </summary>
public sealed record CompleteRequest(
    string SystemPrompt,
    string UserPrompt,
    string? Task);
