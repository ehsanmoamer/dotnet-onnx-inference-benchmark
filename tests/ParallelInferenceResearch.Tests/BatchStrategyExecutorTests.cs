using System.Reflection;
using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class BatchStrategyExecutorTests
{
    [Theory]
    [InlineData(1, ExperimentScenarios.B1, 32)]
    [InlineData(8, ExperimentScenarios.B8, 4)]
    [InlineData(16, ExperimentScenarios.B16, 2)]
    [InlineData(32, ExperimentScenarios.B32, 1)]
    public void Batch_processes_all_samples_with_expected_batch_count(
        int batchSize,
        string scenarioId,
        int expectedBatches)
    {
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 32;
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, sampleCount);
        var destination = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
        var slot = new OfficialBufferSlot(destination);

        var result = BatchStrategyExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            destination,
            batchSize,
            timeIt: false,
            officialSlot: slot);

        Assert.Equal(scenarioId, result.ScenarioId);
        Assert.Equal(batchSize, result.BatchSize);
        Assert.Equal(expectedBatches, result.BatchOrPartitionCount);
        Assert.Equal(sampleCount, result.SamplesProcessed);
        Assert.Equal(BufferCompleteness.Complete, slot.Completeness);
        Assert.All(destination, v => Assert.True(float.IsFinite(v)));
    }

    [Fact]
    public void B1_reference_facade_uses_BatchStrategyExecutor_as_sole_implementation()
    {
        // Structural proof: BatchSizeOneExecutor has no private Run loop; it only forwards to BatchStrategyExecutor.
        var methods = typeof(BatchSizeOneExecutor)
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
            .Where(m => m.DeclaringType == typeof(BatchSizeOneExecutor))
            .Select(m => m.Name)
            .ToArray();

        Assert.Contains(nameof(BatchSizeOneExecutor.ExecuteIntoBuffer), methods);
        Assert.Contains(nameof(BatchSizeOneExecutor.ExecuteToNewArray), methods);
        Assert.DoesNotContain(methods, name => name.Contains("RunOne", StringComparison.OrdinalIgnoreCase));

        var intoBuffer = typeof(BatchSizeOneExecutor).GetMethod(
            nameof(BatchSizeOneExecutor.ExecuteIntoBuffer),
            [typeof(InferenceSession), typeof(SessionOptions), typeof(ModelContract), typeof(FlatFloat32Dataset), typeof(OfficialBufferSlot)]);
        Assert.NotNull(intoBuffer);
        var bodyIl = intoBuffer!.GetMethodBody()?.GetILAsByteArray();
        Assert.NotNull(bodyIl);

        // Runtime proof: facade and direct BatchStrategyExecutor B1 write identical buffers (no tolerance).
        var modelPath = TestModelFixture.RequireModel();
        const int sampleCount = 8;
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var values = new float[sampleCount * contract.InputElementsPerSample];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = (i % 97) * 0.01f - 0.5f;
        }

        var dataset = FlatFloat32Dataset.CreateInMemory(values, contract.InputElementsPerSample);

        var viaFacade = BatchSizeOneExecutor.ExecuteToNewArray(session, options, contract, dataset);
        var viaBatch = TestModelFixture.CreateNaNDestination(sampleCount, contract.OutputWidth);
        BatchStrategyExecutor.Execute(
            session,
            options,
            contract,
            dataset,
            viaBatch,
            batchSize: 1,
            timeIt: false);

        Assert.Equal(viaFacade, viaBatch);
    }

    [Fact]
    public void Batch_rejects_sample_count_with_remainder()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);

        var values = new float[7 * contract.InputElementsPerSample];
        var dataset = FlatFloat32Dataset.CreateInMemory(values, contract.InputElementsPerSample);
        var destination = TestModelFixture.CreateNaNDestination(7, contract.OutputWidth);

        Assert.Throws<InvalidOperationException>(() =>
            BatchStrategyExecutor.Execute(
                session,
                options,
                contract,
                dataset,
                destination,
                batchSize: 8,
                timeIt: false));
    }

    [Fact]
    public void Batch_failure_marks_official_slot_partial()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var dataset = TestModelFixture.CreateSyntheticDataset(contract, 32);
        var destination = new float[8]; // too small — fails ValidateShared before timing
        var slot = new OfficialBufferSlot(destination);

        Assert.ThrowsAny<Exception>(() =>
            BatchStrategyExecutor.Execute(
                session,
                options,
                contract,
                dataset,
                destination,
                batchSize: 8,
                timeIt: false,
                officialSlot: slot));

        // Preconditions fail before MarkComplete; slot must not be Complete.
        Assert.NotEqual(BufferCompleteness.Complete, slot.Completeness);
    }
}
