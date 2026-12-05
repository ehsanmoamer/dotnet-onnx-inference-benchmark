using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Untimed preconditions for official scenario executors. Must run outside Stopwatch.
/// </summary>
public static class ExecutorPreconditions
{
    public const string ApprovedSessionConfiguration =
        "ExecutionMode=ORT_SEQUENTIAL;IntraOpNumThreads=1;InterOpNumThreads=1;" +
        "GraphOptimizationLevel=ORT_ENABLE_ALL;CpuArena=1";

    public static void ValidateApprovedSessionOptions(SessionOptions sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(sessionOptions);

        if (sessionOptions.ExecutionMode != ExecutionMode.ORT_SEQUENTIAL)
        {
            throw new InvalidOperationException(
                $"Session ExecutionMode is {sessionOptions.ExecutionMode}; approved is ORT_SEQUENTIAL.");
        }

        if (sessionOptions.IntraOpNumThreads != 1)
        {
            throw new InvalidOperationException(
                $"Session IntraOpNumThreads is {sessionOptions.IntraOpNumThreads}; approved is 1.");
        }

        if (sessionOptions.InterOpNumThreads != 1)
        {
            throw new InvalidOperationException(
                $"Session InterOpNumThreads is {sessionOptions.InterOpNumThreads}; approved is 1.");
        }

        if (sessionOptions.GraphOptimizationLevel != GraphOptimizationLevel.ORT_ENABLE_ALL)
        {
            throw new InvalidOperationException(
                $"Session GraphOptimizationLevel is {sessionOptions.GraphOptimizationLevel}; approved is ORT_ENABLE_ALL.");
        }
    }

    public static void ValidateShared(
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(destinationOutput);

        if (dataset.ElementsPerSample != contract.InputElementsPerSample)
        {
            throw new InvalidOperationException(
                $"Dataset elementsPerSample {dataset.ElementsPerSample} != contract {contract.InputElementsPerSample}.");
        }

        var expectedLen = checked(dataset.SampleCount * contract.OutputWidth);
        if (destinationOutput.Length < expectedLen)
        {
            throw new ArgumentException(
                $"Destination buffer length {destinationOutput.Length} < required {expectedLen}.",
                nameof(destinationOutput));
        }
    }

    /// <summary>
    /// Official M7 workloads must bind identity to an on-disk dataset file SHA-256, not in-memory test fixtures.
    /// </summary>
    public static void RequireOnDiskDatasetIdentity(FlatFloat32Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        if (dataset.IsInMemoryTestFixture)
        {
            throw new InvalidOperationException(
                "In-memory test datasets (CreateInMemory) are not valid official M7 workload identity. " +
                "Load a verified on-disk float32 NCHW file with metadata/SHA-256 binding.");
        }

        if (string.IsNullOrWhiteSpace(dataset.Sha256) ||
            string.IsNullOrWhiteSpace(dataset.Path) ||
            dataset.Path.Equals("in-memory", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(dataset.Path))
        {
            throw new InvalidOperationException(
                "Official dataset identity requires an existing on-disk path and SHA-256.");
        }
    }
}
