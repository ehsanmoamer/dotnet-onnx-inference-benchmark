using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

public class ExecutorPreconditionsTests
{
    [Fact]
    public void Rejects_non_approved_session_options()
    {
        using var options = ModelContract.CreateApprovedSessionOptions();
        options.IntraOpNumThreads = 8;
        Assert.Throws<InvalidOperationException>(() =>
            ExecutorPreconditions.ValidateApprovedSessionOptions(options));
    }

    [Fact]
    public void Accepts_approved_session_options()
    {
        using var options = ModelContract.CreateApprovedSessionOptions();
        ExecutorPreconditions.ValidateApprovedSessionOptions(options);
    }

    [Fact]
    public void InMemory_fixture_is_rejected_for_official_dataset_identity()
    {
        var values = new float[150528];
        var dataset = FlatFloat32Dataset.CreateInMemory(values, 150528);
        Assert.True(dataset.IsInMemoryTestFixture);
        Assert.Throws<InvalidOperationException>(() =>
            ExecutorPreconditions.RequireOnDiskDatasetIdentity(dataset));
    }
}
