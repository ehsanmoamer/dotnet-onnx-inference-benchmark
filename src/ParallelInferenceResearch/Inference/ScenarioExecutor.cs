using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Dispatches the eight approved scenarios to Sequential / Concurrent / Batch executors.
/// Does not run the official five-repetition campaign, calibration, or B1 reference generation.
/// </summary>
public static class ScenarioExecutor
{
    public static ScenarioExecuteResult Execute(
        string scenarioId,
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null,
        ConcurrentExecuteControls? concurrentControls = null)
    {
        var scenario = ScenarioCatalog.Get(scenarioId);
        return Execute(
            scenario,
            session,
            sessionOptions,
            contract,
            dataset,
            destinationOutput,
            timeIt,
            officialSlot,
            cancellationToken,
            phaseLog,
            concurrentControls);
    }

    public static ScenarioExecuteResult Execute(
        ScenarioDefinition scenario,
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null,
        ConcurrentExecuteControls? concurrentControls = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        return scenario.Strategy switch
        {
            ScenarioStrategyKind.Sequential => SequentialOfficialExecutor.Execute(
                session,
                sessionOptions,
                contract,
                dataset,
                destinationOutput,
                timeIt,
                officialSlot,
                cancellationToken,
                phaseLog),

            ScenarioStrategyKind.Concurrent => ConcurrentExecutor.Execute(
                session,
                sessionOptions,
                contract,
                dataset,
                destinationOutput,
                scenario.WorkerCount,
                timeIt,
                officialSlot,
                cancellationToken,
                concurrentControls ?? (phaseLog is null
                    ? null
                    : new ConcurrentExecuteControls { PhaseLog = phaseLog })),

            ScenarioStrategyKind.Batch => BatchStrategyExecutor.Execute(
                session,
                sessionOptions,
                contract,
                dataset,
                destinationOutput,
                scenario.BatchSize,
                timeIt,
                officialSlot,
                cancellationToken,
                phaseLog),

            _ => throw new InvalidOperationException($"Unsupported strategy kind {scenario.Strategy}.")
        };
    }

    /// <summary>
    /// Same-strategy untimed warm-up pass (protocol: warm-up matches the scenario under test).
    /// Uses a throwaway destination; never an official pool slot.
    /// </summary>
    public static ScenarioExecuteResult WarmUp(
        ScenarioDefinition scenario,
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] throwawayDestination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(throwawayDestination);
        return Execute(
            scenario,
            session,
            sessionOptions,
            contract,
            dataset,
            throwawayDestination,
            timeIt: false,
            officialSlot: null,
            cancellationToken);
    }
}
