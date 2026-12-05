using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Official Sequential (<c>S1</c>) Execute path for the study suite.
/// Distinct from <see cref="SequentialDurationExecutor"/> (WP3 duration estimation only).
/// Preconditions and session validation run outside the Stopwatch.
/// </summary>
public static class SequentialOfficialExecutor
{
    public static ScenarioExecuteResult Execute(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (officialSlot is not null && !ReferenceEquals(officialSlot.Buffer, destinationOutput))
        {
            throw new ArgumentException(
                "When an official slot is supplied, destinationOutput must be that slot's buffer.",
                nameof(destinationOutput));
        }

        // --- Untimed preconditions (protocol: outside Execute timing) ---
        ExecutorPreconditions.ValidateApprovedSessionOptions(sessionOptions);
        phaseLog?.Record(ExecutePhase.ApprovedSessionValidated);
        ExecutorPreconditions.ValidateShared(contract, dataset, destinationOutput);
        phaseLog?.Record(ExecutePhase.SharedPreconditionsValidated);
        cancellationToken.ThrowIfCancellationRequested();

        Stopwatch? sw = timeIt ? Stopwatch.StartNew() : null;
        phaseLog?.Record(ExecutePhase.TimingStarted);
        try
        {
            for (var i = 0; i < dataset.SampleCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RunOneSample(session, contract, dataset, destinationOutput, i);
            }

            phaseLog?.Record(ExecutePhase.TimedWorkCompleted);
            officialSlot?.MarkComplete();
        }
        catch
        {
            officialSlot?.MarkPartialOrFailed();
            throw;
        }
        finally
        {
            sw?.Stop();
            phaseLog?.Record(ExecutePhase.TimingStopped);
        }

        phaseLog?.Record(ExecutePhase.ExecutorReturning);
        return new ScenarioExecuteResult(
            ScenarioId: ExperimentScenarios.S1,
            Elapsed: sw?.Elapsed ?? TimeSpan.Zero,
            SamplesProcessed: dataset.SampleCount,
            WorkerCount: 1,
            BatchSize: 1,
            BatchOrPartitionCount: dataset.SampleCount,
            Timed: timeIt);
    }

    private static void RunOneSample(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        int sampleIndex)
    {
        var sampleMemory = dataset.Values.AsMemory(
            sampleIndex * dataset.ElementsPerSample,
            dataset.ElementsPerSample);
        var tensor = new DenseTensor<float>(
            sampleMemory,
            [1, contract.Channels, contract.Height, contract.Width]);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(contract.InputName, tensor)
        };

        using var results = session.Run(inputs);
        OutputCopyGuard.CopyVerified(
            results,
            contract.OutputName,
            expectedBatchSize: 1,
            outputWidth: contract.OutputWidth,
            destination: destinationOutput,
            destinationSampleOffset: sampleIndex);
    }
}
