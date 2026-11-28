using System.Reflection;
using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;

namespace ParallelInferenceResearch.Model;

public sealed class ModelContract
{
    public required string ModelPath { get; init; }
    public required string ModelFileName { get; init; }
    public required string ModelSha256 { get; init; }
    public required string InputName { get; init; }
    public required string OutputName { get; init; }
    public required int Channels { get; init; }
    public required int Height { get; init; }
    public required int Width { get; init; }
    public required int OutputWidth { get; init; }
    public required string OnnxRuntimeVersion { get; init; }
    public required string SessionConfiguration { get; init; }
    public required string ExecutionProvider { get; init; }

    public int InputElementsPerSample => checked(Channels * Height * Width);

    public static ModelContract FromSession(string modelPath, InferenceSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.InputMetadata.Count != 1 || session.OutputMetadata.Count != 1)
        {
            throw new InvalidOperationException("Expected exactly one input and one output.");
        }

        var input = session.InputMetadata.Single();
        var output = session.OutputMetadata.Single();
        if (!input.Value.IsTensor || input.Value.ElementType != typeof(float))
        {
            throw new InvalidOperationException("Input must be a float32 tensor.");
        }

        if (!output.Value.IsTensor || output.Value.ElementType != typeof(float))
        {
            throw new InvalidOperationException("Output must be a float32 tensor.");
        }

        var inDims = input.Value.Dimensions;
        var outDims = output.Value.Dimensions;
        if (inDims.Length != 4 || outDims.Length != 2)
        {
            throw new InvalidOperationException("Unexpected input/output ranks.");
        }

        if (inDims[1] <= 0 || inDims[2] <= 0 || inDims[3] <= 0 || outDims[1] <= 0)
        {
            throw new InvalidOperationException("Fixed spatial/class dimensions must be positive constants.");
        }

        return new ModelContract
        {
            ModelPath = Path.GetFullPath(modelPath),
            ModelFileName = Path.GetFileName(modelPath),
            ModelSha256 = ComputeSha256(modelPath),
            InputName = input.Key,
            OutputName = output.Key,
            Channels = inDims[1],
            Height = inDims[2],
            Width = inDims[3],
            OutputWidth = outDims[1],
            OnnxRuntimeVersion = DescribeOnnxRuntime(),
            SessionConfiguration =
                "ExecutionMode=ORT_SEQUENTIAL;IntraOpNumThreads=1;InterOpNumThreads=1;" +
                "GraphOptimizationLevel=ORT_ENABLE_ALL;CpuArena=1",
            ExecutionProvider = "CPU"
        };
    }

    public static SessionOptions CreateApprovedSessionOptions()
    {
        var options = new SessionOptions
        {
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            IntraOpNumThreads = 1,
            InterOpNumThreads = 1,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        options.AppendExecutionProvider_CPU(1);
        return options;
    }

    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string DescribeOnnxRuntime()
    {
        var assembly = typeof(InferenceSession).Assembly;
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        var version = assembly.GetName().Version?.ToString() ?? "unknown";
        return string.IsNullOrWhiteSpace(informational) ? version : $"{version} ({informational})";
    }
}
