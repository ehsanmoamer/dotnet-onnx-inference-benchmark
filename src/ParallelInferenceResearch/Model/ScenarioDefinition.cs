namespace ParallelInferenceResearch.Model;

/// <summary>
/// Approved scenario metadata for the eight official IDs.
/// Does not invent scenarios; values match RESEARCH_PROTOCOL.md.
/// </summary>
public enum ScenarioStrategyKind
{
    Sequential = 0,
    Concurrent = 1,
    Batch = 2
}

public sealed record ScenarioDefinition(
    string Id,
    ScenarioStrategyKind Strategy,
    int WorkerCount,
    int BatchSize)
{
    public bool RequiresEvenPartition => Strategy == ScenarioStrategyKind.Concurrent;
    public bool RequiresEvenBatches => Strategy == ScenarioStrategyKind.Batch;
}

/// <summary>
/// Catalog of the eight approved scenarios. Configuration is fixed.
/// </summary>
public static class ScenarioCatalog
{
    public static ScenarioDefinition S1 { get; } =
        new(ExperimentScenarios.S1, ScenarioStrategyKind.Sequential, WorkerCount: 1, BatchSize: 1);

    public static ScenarioDefinition C2 { get; } =
        new(ExperimentScenarios.C2, ScenarioStrategyKind.Concurrent, WorkerCount: 2, BatchSize: 1);

    public static ScenarioDefinition C4 { get; } =
        new(ExperimentScenarios.C4, ScenarioStrategyKind.Concurrent, WorkerCount: 4, BatchSize: 1);

    public static ScenarioDefinition C8 { get; } =
        new(ExperimentScenarios.C8, ScenarioStrategyKind.Concurrent, WorkerCount: 8, BatchSize: 1);

    public static ScenarioDefinition B1 { get; } =
        new(ExperimentScenarios.B1, ScenarioStrategyKind.Batch, WorkerCount: 1, BatchSize: 1);

    public static ScenarioDefinition B8 { get; } =
        new(ExperimentScenarios.B8, ScenarioStrategyKind.Batch, WorkerCount: 1, BatchSize: 8);

    public static ScenarioDefinition B16 { get; } =
        new(ExperimentScenarios.B16, ScenarioStrategyKind.Batch, WorkerCount: 1, BatchSize: 16);

    public static ScenarioDefinition B32 { get; } =
        new(ExperimentScenarios.B32, ScenarioStrategyKind.Batch, WorkerCount: 1, BatchSize: 32);

    public static IReadOnlyList<ScenarioDefinition> All { get; } =
    [
        S1, C2, C4, C8, B1, B8, B16, B32
    ];

    public static ScenarioDefinition Get(string scenarioId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenarioId);
        foreach (var scenario in All)
        {
            if (string.Equals(scenario.Id, scenarioId, StringComparison.Ordinal))
            {
                return scenario;
            }
        }

        throw new ArgumentException(
            $"Unknown or unapproved scenario id '{scenarioId}'. Approved: {string.Join(", ", ExperimentScenarios.All)}.",
            nameof(scenarioId));
    }

    /// <summary>
    /// Fail-closed: every approved worker count and batch size must divide <paramref name="sampleCount"/>.
    /// </summary>
    public static void EnsureSampleCountCompatible(int sampleCount)
    {
        if (sampleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        foreach (var scenario in All)
        {
            if (sampleCount % scenario.WorkerCount != 0)
            {
                throw new InvalidOperationException(
                    $"Sample count {sampleCount} is not divisible by worker count {scenario.WorkerCount} for {scenario.Id}.");
            }

            if (sampleCount % scenario.BatchSize != 0)
            {
                throw new InvalidOperationException(
                    $"Sample count {sampleCount} is not divisible by batch size {scenario.BatchSize} for {scenario.Id}.");
            }
        }
    }

    public static int ExpectedBatchCount(int sampleCount, int batchSize)
    {
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize));
        }

        if (sampleCount % batchSize != 0)
        {
            throw new InvalidOperationException(
                $"Sample count {sampleCount} is not divisible by batch size {batchSize}; partial final batch is not permitted for approved sizes.");
        }

        return sampleCount / batchSize;
    }
}
