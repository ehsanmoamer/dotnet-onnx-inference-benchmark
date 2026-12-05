using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

internal static class TestModelFixture
{
    public static string? TryFindModel()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "models", "resnet18-v1-7.onnx");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// F-M3: model-dependent tests must fail the prerequisite explicitly (not silent skip/pass).
    /// </summary>
    public static string RequireModel()
    {
        var path = TryFindModel();
        Assert.True(
            path is not null,
            "Prerequisite failed: models/resnet18-v1-7.onnx was not found. " +
            "Model-dependent Milestone 3 executor tests cannot pass without the approved ONNX file.");
        return path!;
    }

    public static FlatFloat32Dataset CreateSyntheticDataset(ModelContract contract, int sampleCount)
    {
        ScenarioCatalog.EnsureSampleCountCompatible(sampleCount);
        var values = new float[checked(sampleCount * contract.InputElementsPerSample)];
        for (var i = 0; i < sampleCount; i++)
        {
            var offset = i * contract.InputElementsPerSample;
            values[offset] = i + 1;
        }

        return FlatFloat32Dataset.CreateInMemory(values, contract.InputElementsPerSample);
    }

    public static float[] CreateNaNDestination(int sampleCount, int outputWidth)
    {
        var buffer = new float[checked(sampleCount * outputWidth)];
        Array.Fill(buffer, float.NaN);
        return buffer;
    }
}
