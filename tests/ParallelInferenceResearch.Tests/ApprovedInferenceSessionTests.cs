using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

public sealed class ApprovedInferenceSessionTests
{
    [Fact]
    public void Create_UsesApprovedOptions_AndExposesSnapshot()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var approved = ApprovedInferenceSession.Create(modelPath);

        Assert.Equal(ExecutionMode.ORT_SEQUENTIAL, approved.Snapshot.ExecutionMode);
        Assert.Equal(1, approved.Snapshot.IntraOpNumThreads);
        Assert.Equal(1, approved.Snapshot.InterOpNumThreads);
        Assert.Equal(GraphOptimizationLevel.ORT_ENABLE_ALL, approved.Snapshot.GraphOptimizationLevel);
        Assert.Equal(ExecutorPreconditions.ApprovedSessionConfiguration, approved.Snapshot.ApprovedConfigurationText);
        Assert.False(string.IsNullOrWhiteSpace(approved.Snapshot.ModelSha256));
        Assert.Equal(Path.GetFullPath(modelPath), approved.Contract.ModelPath);
    }

    [Fact]
    public void Create_MissingModel_Throws()
    {
        Assert.ThrowsAny<Exception>(() =>
            ApprovedInferenceSession.Create(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".onnx")));
    }

    [Fact]
    public void OfficialScenarioExecutor_AcceptsWrapperOnlyPath()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var approved = ApprovedInferenceSession.Create(modelPath);
        var dataset = TestModelFixture.CreateSyntheticDataset(approved.Contract, sampleCount: 32);
        var destination = TestModelFixture.CreateNaNDestination(32, approved.Contract.OutputWidth);
        var slot = new Measurement.OfficialBufferSlot(destination);

        var result = ScenarioExecutor.Execute(
            "S1",
            approved,
            dataset,
            destination,
            timeIt: false,
            officialSlot: slot);

        Assert.Equal("S1", result.ScenarioId);
        Assert.False(result.Timed);
        Assert.Equal(Validation.BufferCompleteness.Complete, slot.Completeness);
    }

    [Fact]
    public void Dispose_CanBeCalledTwice_WithoutThrowing()
    {
        var modelPath = TestModelFixture.RequireModel();
        var approved = ApprovedInferenceSession.Create(modelPath);
        approved.Dispose();
        approved.Dispose();
    }

    [Fact]
    public void GetOrtHandles_AfterDispose_Throws()
    {
        var modelPath = TestModelFixture.RequireModel();
        var approved = ApprovedInferenceSession.Create(modelPath);
        approved.Dispose();
        Assert.Throws<ObjectDisposedException>(() => approved.GetOrtHandles(out _, out _));
    }
}
