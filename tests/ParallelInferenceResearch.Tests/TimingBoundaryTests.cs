using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

public class TimingBoundaryTests
{
    [Fact]
    public void Sequential_preconditions_complete_before_timing_starts()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = TestModelFixture.CreateNaNDestination(32, contract.OutputWidth);
        var log = new ExecutePhaseLog();

        SequentialOfficialExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            destination,
            timeIt: true,
            phaseLog: log);

        log.AssertOrder(
            ExecutePhase.ApprovedSessionValidated,
            ExecutePhase.SharedPreconditionsValidated,
            ExecutePhase.TimingStarted,
            ExecutePhase.TimedWorkCompleted,
            ExecutePhase.TimingStopped,
            ExecutePhase.ExecutorReturning);

        Assert.True(log.HappenedBefore(ExecutePhase.SharedPreconditionsValidated, ExecutePhase.TimingStarted));
    }

    [Fact]
    public void Concurrent_partition_setup_completes_before_timing_and_task_scheduling()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = TestModelFixture.CreateNaNDestination(32, contract.OutputWidth);
        var log = new ExecutePhaseLog();

        ConcurrentExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            destination,
            workerCount: 4,
            timeIt: true,
            controls: new ConcurrentExecuteControls { PhaseLog = log });

        log.AssertOrder(
            ExecutePhase.ApprovedSessionValidated,
            ExecutePhase.SharedPreconditionsValidated,
            ExecutePhase.PartitionSetupCompleted,
            ExecutePhase.TimingStarted,
            ExecutePhase.TasksScheduled,
            ExecutePhase.TimedWorkCompleted,
            ExecutePhase.TimingStopped);

        Assert.True(log.HappenedBefore(ExecutePhase.PartitionSetupCompleted, ExecutePhase.TimingStarted));
        Assert.True(log.HappenedBefore(ExecutePhase.TimingStarted, ExecutePhase.TasksScheduled));
    }

    [Fact]
    public void Batch_preconditions_complete_before_timing_starts()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = TestModelFixture.CreateNaNDestination(32, contract.OutputWidth);
        var log = new ExecutePhaseLog();

        BatchStrategyExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            destination,
            batchSize: 8,
            timeIt: true,
            phaseLog: log);

        log.AssertOrder(
            ExecutePhase.ApprovedSessionValidated,
            ExecutePhase.SharedPreconditionsValidated,
            ExecutePhase.TimingStarted,
            ExecutePhase.TimedWorkCompleted,
            ExecutePhase.TimingStopped);

        Assert.True(log.HappenedBefore(ExecutePhase.SharedPreconditionsValidated, ExecutePhase.TimingStarted));
    }
}
