namespace SeedDemo;

/// <summary>
/// Lógica pura del walker de transiciones de Applications del seed
/// (extraída para testeo, C7). La cadena del pipeline es
/// Applied → Reviewing → Interviewing → Offered; Rejected/Withdrawn son
/// directos desde cualquier estado no terminal.
/// </summary>
public static class SeedLogic
{
    private static readonly IReadOnlyDictionary<string, string> Forward =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Applied"] = "start-review",
            ["Reviewing"] = "to-interviewing",
            ["Interviewing"] = "offer",
        };

    private static readonly IReadOnlyDictionary<string, string> VerbToStatus =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["start-review"] = "Reviewing",
            ["to-interviewing"] = "Interviewing",
            ["offer"] = "Offered",
            ["reject"] = "Rejected",
            ["withdraw"] = "Withdrawn",
        };

    /// <summary>
    /// El siguiente verbo para avanzar del estado actual al objetivo.
    /// Rejected/Withdrawn son directos desde cualquier no-terminal.
    /// </summary>
    public static string NextTransitionVerb(string currentStatus, string targetStatus)
    {
        if (targetStatus.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            return "reject";

        if (targetStatus.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase))
            return "withdraw";

        if (Forward.TryGetValue(currentStatus, out var verb))
            return verb;

        throw new InvalidOperationException(
            $"No hay transición definida de '{currentStatus}' a '{targetStatus}'.");
    }

    /// <summary>
    /// La lista completa de verbos para llegar del estado actual al objetivo
    /// (vacía si ya está en el objetivo).
    /// </summary>
    public static IReadOnlyList<string> PlanTransitions(string currentStatus, string targetStatus)
    {
        var verbs = new List<string>();
        var current = currentStatus;

        while (!string.Equals(current, targetStatus, StringComparison.OrdinalIgnoreCase))
        {
            var verb = NextTransitionVerb(current, targetStatus);
            verbs.Add(verb);
            current = VerbToStatus[verb];
        }

        return verbs;
    }
}
