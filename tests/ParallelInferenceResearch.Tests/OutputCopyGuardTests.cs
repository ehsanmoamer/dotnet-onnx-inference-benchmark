using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class OutputCopyGuardTests
{
    [Fact]
    public void CopyGuard_accepts_matching_tensor_and_rejects_bounds_overflow()
    {
        var modelPath = FindModel();
        if (modelPath is null)
        {
            return; // Environment without the local ONNX file still runs other tests.
        }

        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);

        var values = new float[contract.InputElementsPerSample];
        var input = new DenseTensor<float>(values, [1, contract.Channels, contract.Height, contract.Width]);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(contract.InputName, input)
        };

        using var results = session.Run(inputs);
        var destination = new float[contract.OutputWidth];
        OutputCopyGuard.CopyVerified(
            results,
            contract.OutputName,
            expectedBatchSize: 1,
            outputWidth: contract.OutputWidth,
            destination: destination,
            destinationSampleOffset: 0);
        Assert.All(destination, v => Assert.True(float.IsFinite(v)));

        var tooSmall = new float[1];
        Assert.Throws<InvalidOperationException>(() =>
            OutputCopyGuard.CopyVerified(
                results,
                contract.OutputName,
                expectedBatchSize: 1,
                outputWidth: contract.OutputWidth,
                destination: tooSmall,
                destinationSampleOffset: 0));
    }

    [Fact]
    public void CopyGuard_rejects_wrong_output_name()
    {
        var modelPath = FindModel();
        if (modelPath is null)
        {
            return;
        }

        using var options = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, options);
        var contract = ModelContract.FromSession(modelPath, session);
        var values = new float[contract.InputElementsPerSample];
        var input = new DenseTensor<float>(values, [1, contract.Channels, contract.Height, contract.Width]);
        using var results = session.Run(
        [
            NamedOnnxValue.CreateFromTensor(contract.InputName, input)
        ]);

        var destination = new float[contract.OutputWidth];
        Assert.Throws<InvalidOperationException>(() =>
            OutputCopyGuard.CopyVerified(
                results,
                "not-the-output",
                1,
                contract.OutputWidth,
                destination,
                0));
    }

    private static string? FindModel()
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
}
