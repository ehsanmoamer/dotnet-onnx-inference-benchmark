using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Official Batch strategy path for <c>B1</c>/<c>B8</c>/<c>B16</c>/<c>B32</c>.
/// One <c>Run</c> per batch; batch preparation (contiguous memory view) is inside timed Execute.
/// <c>B1</c> (batch size 1) is the single authoritative Batch path, including B1 reference generation.
/// </summary>
public static class BatchStrategyExecutor
{
    public static ScenarioExecuteResult Execute(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        int batchSize,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ExecutePhaseLog? phaseLog = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (batchSize is not (1 or 8 or 16 or 32))
        {
            throw new ArgumentOutOfRangeException(
                nameof(batchSize),
                batchSize,
                "Approved Batch sizes are 1, 8, 16, and 32.");
        }

        if (officialSlot is not null && !ReferenceEquals(officialSlot.Buffer, destinationOutput))
        {
            throw new ArgumentException(
                "When an official slot is supplied, destinationOutput must be that slot's buffer.",
                nameof(destinationOutput));
        }

        var scenarioId = batchSize switch
        {
            1 => ExperimentScenarios.B1,
            8 => ExperimentScenarios.B8,
            16 => ExperimentScenarios.B16,
            32 => ExperimentScenarios.B32,
            _ => throw new InvalidOperationException("Unreachable batch size.")
        };

        // --- Untimed preconditions ---
        ExecutorPreconditions.ValidateApprovedSessionOptions(sessionOptions);
        phaseLog?.Record(ExecutePhase.ApprovedSessionValidated);
        ExecutorPreconditions.ValidateShared(contract, dataset, destinationOutput);
        phaseLog?.Record(ExecutePhase.SharedPreconditionsValidated);
        var batchCount = ScenarioCatalog.ExpectedBatchCount(dataset.SampleCount, batchSize);
        cancellationToken.ThrowIfCancellationRequested();

        Stopwatch? sw = timeIt ? Stopwatch.StartNew() : null;
        phaseLog?.Record(ExecutePhase.TimingStarted);
        try
        {
            for (var batchIndex = 0; batchIndex < batchCount; batchIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var startSample = checked(batchIndex * batchSize);

                // Contiguous NCHW samples: preparation is a Memory view (no extra copy).
                var batchElements = checked(batchSize * dataset.ElementsPerSample);
                var batchMemory = dataset.Values.AsMemory(
                    startSample * dataset.ElementsPerSample,
                    batchElements);
                var tensor = new DenseTensor<float>(
                    batchMemory,
                    [batchSize, contract.Channels, contract.Height, contract.Width]);
                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor(contract.InputName, tensor)
                };

                using var results = session.Run(inputs);
                OutputCopyGuard.CopyVerified(
                    results,
                    contract.OutputName,
                    expectedBatchSize: batchSize,
                    outputWidth: contract.OutputWidth,
                    destination: destinationOutput,
                    destinationSampleOffset: startSample);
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
            ScenarioId: scenarioId,
            Elapsed: sw?.Elapsed ?? TimeSpan.Zero,
            SamplesProcessed: dataset.SampleCount,
            WorkerCount: 1,
            BatchSize: batchSize,
            BatchOrPartitionCount: batchCount,
            Timed: timeIt);
    }
}
