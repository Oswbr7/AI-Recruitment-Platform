using BuildingBlocks.Application.Abstractions.AI;

namespace JobService.IntegrationTests;

/// <summary>
/// ILlmClient determinístico para tests: respuesta JSON fija y válida.
/// Ningún test depende de un LLM vivo.
/// </summary>
public sealed class FakeLlmClient : ILlmClient
{
    public const string ValidJson = """
        {
          "summary": "Vacante senior de backend para un equipo de plataforma.",
          "requiredSkills": [".NET", "PostgreSQL", "Docker"],
          "skills": [".NET", "PostgreSQL", "Docker"],
          "seniorityEstimate": "Senior",
          "interviewFocus": ["Arquitectura limpia", "Diseño de APIs", "Testing"]
        }
        """;

    public int Calls { get; private set; }

    public Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        AiTask task = AiTask.General,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(ValidJson);
    }
}
