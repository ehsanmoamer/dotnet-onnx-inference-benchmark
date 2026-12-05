namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Result of one strategy Execute/warm-up pass.
/// Elapsed is meaningful only when the call requested timing; it is not a performance finding by itself.
/// </summary>
public sealed record ScenarioExecuteResult(
    string ScenarioId,
    TimeSpan Elapsed,
    int SamplesProcessed,
    int WorkerCount,
    int BatchSize,
    int BatchOrPartitionCount,
    bool Timed);
