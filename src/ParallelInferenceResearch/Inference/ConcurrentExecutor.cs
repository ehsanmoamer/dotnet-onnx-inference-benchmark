using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Concurrent strategy (<c>C2</c>/<c>C4</c>/<c>C8</c>): contiguous partitions, one <c>Task.Run</c>
/// per worker, <c>Task.WaitAll</c> inside timed Execute. Does not change ORT session thread settings.
/// After cancellation or worker failure, all started workers are drained before Execute returns.
/// </summary>
public static class ConcurrentExecutor
{
    public static ScenarioExecuteResult Execute(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        int workerCount,
        bool timeIt,
        OfficialBufferSlot? officialSlot = null,
        CancellationToken cancellationToken = default,
        ConcurrentExecuteControls? controls = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (workerCount is not (2 or 4 or 8))
        {
            throw new ArgumentOutOfRangeException(
                nameof(workerCount),
                workerCount,
                "Approved Concurrent worker counts are 2, 4, or 8.");
        }

        if (officialSlot is not null && !ReferenceEquals(officialSlot.Buffer, destinationOutput))
        {
            throw new ArgumentException(
                "When an official slot is supplied, destinationOutput must be that slot's buffer.",
                nameof(destinationOutput));
        }

        var scenarioId = workerCount switch
        {
            2 => ExperimentScenarios.C2,
            4 => ExperimentScenarios.C4,
            8 => ExperimentScenarios.C8,
            _ => throw new InvalidOperationException("Unreachable worker count.")
        };

        var phaseLog = controls?.PhaseLog;

        // --- Untimed preconditions / partition setup ---
        ExecutorPreconditions.ValidateApprovedSessionOptions(sessionOptions);
        phaseLog?.Record(ExecutePhase.ApprovedSessionValidated);
        ExecutorPreconditions.ValidateShared(contract, dataset, destinationOutput);
        phaseLog?.Record(ExecutePhase.SharedPreconditionsValidated);
        var partitions = WorkloadPartition.CreateContiguousPartitions(dataset.SampleCount, workerCount);
        phaseLog?.Record(ExecutePhase.PartitionSetupCompleted);
        cancellationToken.ThrowIfCancellationRequested();

        Stopwatch? sw = timeIt ? Stopwatch.StartNew() : null;
        phaseLog?.Record(ExecutePhase.TimingStarted);

        Task[]? tasks = null;
        Exception? failure = null;
        try
        {
            // Do not pass cancellationToken to Task.Run: started workers must always be schedulable
            // so they can be drained; cooperative cancel is checked inside RunPartition.
            tasks = new Task[workerCount];
            for (var w = 0; w < workerCount; w++)
            {
                var range = partitions[w];
                tasks[w] = Task.Run(
                    () => RunPartition(
                        session,
                        contract,
                        dataset,
                        destinationOutput,
                        range,
                        cancellationToken,
                        controls));
            }

            phaseLog?.Record(ExecutePhase.TasksScheduled);

            try
            {
                Task.WaitAll(tasks, cancellationToken);
            }
            catch (OperationCanceledException ex)
            {
                failure = ex;
            }
            catch (AggregateException ex)
            {
                failure = new InvalidOperationException(
                    $"Concurrent scenario {scenarioId} failed: one or more workers did not complete successfully.",
                    ex.Flatten());
            }

            // Drain all started workers before returning (success, cancel, or fault).
            DrainAll(tasks, scenarioId, ref failure);

            if (failure is not null)
            {
                throw failure;
            }

            foreach (var task in tasks)
            {
                if (!task.IsCompletedSuccessfully)
                {
                    throw new InvalidOperationException(
                        $"Concurrent scenario {scenarioId} incomplete: a worker task ended in state {task.Status}.");
                }
            }

            phaseLog?.Record(ExecutePhase.TimedWorkCompleted);
            officialSlot?.MarkComplete();
        }
        catch
        {
            officialSlot?.MarkPartialOrFailed();
            if (tasks is not null)
            {
                Exception? ignored = null;
                DrainAll(tasks, scenarioId, ref ignored);
            }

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
            WorkerCount: workerCount,
            BatchSize: 1,
            BatchOrPartitionCount: workerCount,
            Timed: timeIt);
    }

    private static void DrainAll(Task[] tasks, string scenarioId, ref Exception? failure)
    {
        try
        {
            Task.WaitAll(tasks);
        }
        catch (AggregateException ex)
        {
            var flat = ex.Flatten();
            if (failure is null)
            {
                failure = new InvalidOperationException(
                    $"Concurrent scenario {scenarioId} failed during worker drain.",
                    flat);
            }
            else if (failure is not OperationCanceledException)
            {
                failure = new AggregateException(failure, flat).Flatten();
            }
            // Prefer preserving OperationCanceledException as the primary signal when cancel was requested.
        }

        foreach (var task in tasks)
        {
            if (!task.IsCompleted)
            {
                var incomplete = new InvalidOperationException(
                    $"Concurrent scenario {scenarioId}: worker still not completed after drain (status={task.Status}).");
                failure = failure is null ? incomplete : new AggregateException(failure, incomplete).Flatten();
            }
        }
    }

    private static void RunPartition(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        SampleRange range,
        CancellationToken cancellationToken,
        ConcurrentExecuteControls? controls)
    {
        range.Validate(dataset.SampleCount);
        controls?.OnWorkerEntered?.Invoke();

        for (var i = range.StartInclusive; i < range.EndExclusive; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            controls?.BeforeSample?.Invoke(i);

            var sampleMemory = dataset.Values.AsMemory(
                i * dataset.ElementsPerSample,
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
                destinationSampleOffset: i);
            controls?.AfterDestinationWrite?.Invoke(i);
        }
    }
}
