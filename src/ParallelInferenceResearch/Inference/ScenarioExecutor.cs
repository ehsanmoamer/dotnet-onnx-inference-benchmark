using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Dispatches the eight approved scenarios to Sequential / Concurrent / Batch executors.
/// Official M7 entrypoints accept <see cref="ApprovedInferenceSession"/> only.
/// Does not run the official five-repetition campaign, calibration, or B1 reference generation.
/// </summary>
public static class ScenarioExecutor
{
    /// <summary>Official entrypoint: approved wrapper only (no foreign Session/options pairing).</summary>
    public static ScenarioExecuteResult Execute(
        string scenarioId,
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null,
        ConcurrentExecuteControls? concurrentControls = null)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        approvedSession.GetOrtHandles(out var session, out var sessionOptions);
        return Execute(
            scenarioId,
            session,
            sessionOptions,
            approvedSession.Contract,
            dataset,
            destinationOutput,
            timeIt,
            officialSlot,
            cancellationToken,
            phaseLog,
            concurrentControls);
    }

    /// <summary>Official entrypoint: approved wrapper only.</summary>
    public static ScenarioExecuteResult Execute(
        ScenarioDefinition scenario,
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null,
        ConcurrentExecuteControls? concurrentControls = null)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        approvedSession.GetOrtHandles(out var session, out var sessionOptions);
        return Execute(
            scenario,
            session,
            sessionOptions,
            approvedSession.Contract,
            dataset,
            destinationOutput,
            timeIt,
            officialSlot,
            cancellationToken,
            phaseLog,
            concurrentControls);
    }

    /// <summary>
    /// Legacy dual-parameter surface retained for M3 unit tests and non-official tooling.
    /// Official campaign/runner paths must use the <see cref="ApprovedInferenceSession"/> overloads.
    /// </summary>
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

    /// <summary>Official warm-up entrypoint: approved wrapper only.</summary>
    public static ScenarioExecuteResult WarmUp(
        ScenarioDefinition scenario,
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset,
        float[] throwawayDestination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        ArgumentNullException.ThrowIfNull(throwawayDestination);
        approvedSession.GetOrtHandles(out var session, out var sessionOptions);
        return Execute(
            scenario,
            session,
            sessionOptions,
            approvedSession.Contract,
            dataset,
            throwawayDestination,
            timeIt: false,
            officialSlot: null,
            cancellationToken);
    }

    /// <summary>
    /// Same-strategy untimed warm-up pass (protocol: warm-up matches the scenario under test).
    /// Uses a throwaway destination; never an official pool slot.
    /// Legacy dual-parameter surface for tests/tooling; official path uses the wrapper overload.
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
