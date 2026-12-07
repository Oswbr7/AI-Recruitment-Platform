using BuildingBlocks.Application.Abstractions.AI;

namespace BuildingBlocks.Tests.Observability;

/// <summary>
/// Routing de modelos por tarea (AiOptions.ResolveModel): una tarea con
/// entrada en Ai:Models resuelve a su modelo; sin entrada o sin mapa cae en
/// el modelo por defecto. Config-driven: rotar modelos = cambiar config.
/// </summary>
public class AiOptionsResolveModelTests
{
    private const string Default = "llama3.2";

    private static AiOptions CreateOptions(Dictionary<string, string>? models) =>
        new() { Model = Default, Models = models };

    [Fact]
    public void ResolveModel_TaskWithMapping_UsesMappedModel()
    {
        var options = CreateOptions(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["JobInsights"] = "llama3.2:3b",
        });

        Assert.Equal("llama3.2:3b", options.ResolveModel(AiTask.JobInsights));
    }

    [Fact]
    public void ResolveModel_TaskWithoutMapping_FallsBackToDefault()
    {
        var options = CreateOptions(new Dictionary<string, string>
        {
            ["JobInsights"] = "llama3.2:3b",
        });

        Assert.Equal(Default, options.ResolveModel(AiTask.CvParsing));
    }

    [Fact]
    public void ResolveModel_NoModelsMap_FallsBackToDefault()
    {
        var options = CreateOptions(null);

        Assert.Equal(Default, options.ResolveModel(AiTask.MatchingRerank));
        Assert.Equal(Default, options.ResolveModel(AiTask.General));
    }

    [Fact]
    public void ResolveModel_MappedValueEmpty_FallsBackToDefault()
    {
        var options = CreateOptions(new Dictionary<string, string>
        {
            ["JobInsights"] = "",
        });

        Assert.Equal(Default, options.ResolveModel(AiTask.JobInsights));
    }
}
