using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class ConcurrentExecutorTests
{
    [Theory]
    [InlineData(2, ExperimentScenarios.C2)]
    [InlineData(4, ExperimentScenarios.C4)]
    [InlineData(8, ExperimentScenarios.C8)]
    public void Concurrent_processes_all_samples_exactly_once_with_correct_worker_count(
        int workerCount,
        string scenarioId)
    {
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 32;
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, sampleCount);
        var destination = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
        var slot = new OfficialBufferSlot(destination);

        var result = ConcurrentExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            destination,
            workerCount,
            timeIt: false,
            officialSlot: slot);

        Assert.Equal(scenarioId, result.ScenarioId);
        Assert.Equal(workerCount, result.WorkerCount);
        Assert.Equal(workerCount, result.BatchOrPartitionCount);
        Assert.Equal(sampleCount, result.SamplesProcessed);
        Assert.Equal(BufferCompleteness.Complete, slot.Completeness);
        Assert.All(destination, v => Assert.True(float.IsFinite(v)));
    }

    [Fact]
    public void Concurrent_worker_failure_after_workers_start_marks_partial_and_drains()
    {
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 32;
        const int workerCount = 4;
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, sampleCount);
        var destination = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
        var slot = new OfficialBufferSlot(destination);

        var entered = 0;
        var allEntered = new ManualResetEventSlim(false);
        var writeTimes = new ConcurrentDictionary<int, long>();

        var controls = new ConcurrentExecuteControls
        {
            OnWorkerEntered = () =>
            {
                if (Interlocked.Increment(ref entered) == workerCount)
                {
                    allEntered.Set();
                }
            },
            BeforeSample = sampleIndex =>
            {
                // Fail only after every worker has entered RunPartition (not a precondition failure).
                if (!allEntered.Wait(TimeSpan.FromSeconds(30)))
                {
                    throw new TimeoutException("Workers did not all enter before injected failure.");
                }

                if (sampleIndex == 0)
                {
                    throw new InvalidOperationException("Injected worker failure after workers started.");
                }
            },
            AfterDestinationWrite = sampleIndex =>
            {
                writeTimes[sampleIndex] = Stopwatch.GetTimestamp();
            }
        };

        Assert.ThrowsAny<Exception>(() =>
            ConcurrentExecutor.Execute(
                session,
                options,
                contract,
                dataset,
                destination,
                workerCount,
                timeIt: false,
                officialSlot: slot,
                controls: controls));

        Assert.Equal(BufferCompleteness.PartialOrFailed, slot.Completeness);
        Assert.Throws<InvalidOperationException>(slot.MarkComplete);
        Assert.Equal(workerCount, entered);

        var writesAtReturn = writeTimes.Count;
        var fingerprint = (float[])destination.Clone();
        Thread.Sleep(200);
        Assert.Equal(writesAtReturn, writeTimes.Count);
        Assert.Equal(fingerprint, destination);
    }

    [Fact]
    public async Task Concurrent_cancellation_after_workers_start_drains_before_return_and_stops_writes()
    {
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 32;
        const int workerCount = 4;
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, sampleCount);
        var destination = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
        var slot = new OfficialBufferSlot(destination);

        using var cts = new CancellationTokenSource();
        var entered = 0;
        var allEntered = new ManualResetEventSlim(false);
        var writeCount = 0;
        var lastWriteTicks = 0L;

        var controls = new ConcurrentExecuteControls
        {
            OnWorkerEntered = () =>
            {
                if (Interlocked.Increment(ref entered) == workerCount)
                {
                    allEntered.Set();
                }
            },
            BeforeSample = _ =>
            {
                // Ensure cancel happens only after workers have started.
                allEntered.Wait(TimeSpan.FromSeconds(30));
            },
            AfterDestinationWrite = _ =>
            {
                Interlocked.Increment(ref writeCount);
                Interlocked.Exchange(ref lastWriteTicks, Stopwatch.GetTimestamp());
            }
        };

        var executeTask = Task.Run(() =>
            ConcurrentExecutor.Execute(
                session,
                options,
                contract,
                dataset,
                destination,
                workerCount,
                timeIt: false,
                officialSlot: slot,
                cancellationToken: cts.Token,
                controls: controls));

        Assert.True(allEntered.Wait(TimeSpan.FromSeconds(30)), "Workers did not start before cancellation.");
        cts.Cancel();

        var ex = await Assert.ThrowsAnyAsync<Exception>(async () => await executeTask);
        Assert.True(
            ex is OperationCanceledException ||
            ex is AggregateException ||
            ex is InvalidOperationException,
            $"Unexpected exception type: {ex.GetType().FullName}");

        Assert.Equal(BufferCompleteness.PartialOrFailed, slot.Completeness);
        Assert.Equal(workerCount, Volatile.Read(ref entered));

        var countAtReturn = Volatile.Read(ref writeCount);
        var ticksAtReturn = Volatile.Read(ref lastWriteTicks);
        var fingerprint = (float[])destination.Clone();
        await Task.Delay(300);
        Assert.Equal(countAtReturn, Volatile.Read(ref writeCount));
        Assert.Equal(ticksAtReturn, Volatile.Read(ref lastWriteTicks));
        Assert.Equal(fingerprint, destination);
    }

    [Fact]
    public void Concurrent_rejects_unapproved_worker_counts()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = TestModelFixture.CreateNaNDestination(32, contract.OutputWidth);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ConcurrentExecutor.Execute(
                session,
                options,
                contract,
                dataset,
                destination,
                workerCount: 3,
                timeIt: false));
    }

    [Fact]
    public void Concurrent_rejects_non_approved_session_options_before_timing()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var badOptions = ModelContract.CreateApprovedSessionOptions();
        badOptions.IntraOpNumThreads = 4;
        using var session = new InferenceSession(modelPath, ModelContract.CreateApprovedSessionOptions());
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = TestModelFixture.CreateNaNDestination(32, contract.OutputWidth);
        var log = new ExecutePhaseLog();

        Assert.Throws<InvalidOperationException>(() =>
            ConcurrentExecutor.Execute(
                session,
                badOptions,
                contract,
                dataset,
                destination,
                workerCount: 2,
                timeIt: true,
                controls: new ConcurrentExecuteControls { PhaseLog = log }));

        var snap = log.Snapshot();
        Assert.DoesNotContain(snap, e => e.Phase == ExecutePhase.TimingStarted);
    }
}
