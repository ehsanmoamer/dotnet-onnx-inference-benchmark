using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class ScenarioExecutorIntegrationTests
{
    [Fact]
    public void All_eight_scenarios_execute_with_approved_session_and_output_copy_guard()
    {
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 32;
        using var options = ModelContract.CreateApprovedSessionOptions();
        Assert.Equal(ExecutionMode.ORT_SEQUENTIAL, options.ExecutionMode);
        Assert.Equal(1, options.IntraOpNumThreads);
        Assert.Equal(1, options.InterOpNumThreads);

        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        Assert.Contains("ORT_SEQUENTIAL", contract.SessionConfiguration, StringComparison.Ordinal);
        Assert.Contains("IntraOpNumThreads=1", contract.SessionConfiguration, StringComparison.Ordinal);

        var dataset = TestModelFixture.CreateSyntheticDataset(contract, sampleCount);
        ScenarioCatalog.EnsureSampleCountCompatible(sampleCount);

        foreach (var scenario in ScenarioCatalog.All)
        {
            var destination = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
            var slot = new OfficialBufferSlot(destination);

            var warm = ScenarioExecutor.WarmUp(
                scenario,
                session,
                options,
                contract,
                dataset,
                TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth));
            Assert.False(warm.Timed);
            Assert.Equal(scenario.Id, warm.ScenarioId);

            var result = ScenarioExecutor.Execute(
                scenario,
                session,
                options,
                contract,
                dataset,
                destination,
                timeIt: true,
                officialSlot: slot);

            Assert.Equal(scenario.Id, result.ScenarioId);
            Assert.Equal(scenario.WorkerCount, result.WorkerCount);
            Assert.Equal(scenario.BatchSize, result.BatchSize);
            Assert.Equal(sampleCount, result.SamplesProcessed);
            Assert.True(result.Timed);
            Assert.True(result.Elapsed >= TimeSpan.Zero);
            Assert.Equal(BufferCompleteness.Complete, slot.Completeness);
            Assert.All(destination, v => Assert.True(float.IsFinite(v)));
        }
    }

    [Fact]
    public void Correctness_path_remains_pending_without_frozen_calibration()
    {
        var policy = TolerancePolicy.Pending;
        Assert.False(policy.IsFrozen);

        var actual = new float[] { 1f, 2f, 3f };
        var reference = new float[] { 1f, 2f, 3f };
        var report = OutputComparer.Compare(
            repetition: 0,
            scenarioId: ExperimentScenarios.S1,
            actual: actual,
            completeness: BufferCompleteness.Complete,
            reference: reference,
            sampleCount: 1,
            outputWidth: 3,
            policy: policy,
            referenceBinarySha256: null);

        Assert.Equal(ValidationStatus.PendingCalibration, report.Status);
        Assert.False(report.IsSummaryEligible);
    }

    [Fact]
    public void N480_partition_and_batch_math_match_frozen_dataset_size()
    {
        const int n = 480;
        ScenarioCatalog.EnsureSampleCountCompatible(n);

        foreach (var workers in new[] { 2, 4, 8 })
        {
            var ranges = WorkloadPartition.CreateContiguousPartitions(n, workers);
            Assert.Equal(workers, ranges.Length);
            Assert.Equal(n, ranges.Sum(r => r.Length));
        }

        Assert.Equal(480, ScenarioCatalog.ExpectedBatchCount(n, 1));
        Assert.Equal(60, ScenarioCatalog.ExpectedBatchCount(n, 8));
        Assert.Equal(30, ScenarioCatalog.ExpectedBatchCount(n, 16));
        Assert.Equal(15, ScenarioCatalog.ExpectedBatchCount(n, 32));
    }
}
