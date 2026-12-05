namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Test/harness controls for Concurrent execution. Production callers leave this null.
/// Hooks must not be used to alter approved research protocol behavior in official runs.
/// </summary>
public sealed class ConcurrentExecuteControls
{
    /// <summary>Invoked once when a worker body begins (before any sample work).</summary>
    public Action? OnWorkerEntered { get; init; }

    /// <summary>
    /// Invoked before each sample inside a started worker.
    /// Throw to simulate a mid-partition failure after workers have started.
    /// </summary>
    public Action<int>? BeforeSample { get; init; }

    /// <summary>Invoked after a successful destination write for sample index.</summary>
    public Action<int>? AfterDestinationWrite { get; init; }

    public ExecutePhaseLog? PhaseLog { get; init; }
}
