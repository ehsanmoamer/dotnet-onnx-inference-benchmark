using ParallelInferenceResearch.Dataset;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Normative frozen N=480 dataset identity and fail-closed gate for the official M7 path.
/// Does not regenerate datasets.
/// </summary>
public static class FrozenDatasetIdentity
{
    public const int SampleCount = 480;
    public const long ExpectedByteLength = 289013760;
    public const string NormativeSha256 = "a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35";
    public const string DefaultRelativeBinaryPath = "results/datasets/dataset-n480-seed20261127-pcg32.bin";
    public const ulong DataSeed = 20261127;
    public const ulong InitSequence = 54;
    public const string PrngAlgorithm = "PCG-XSH-RR-32";

    public sealed record GateResult(
        FlatFloat32Dataset Dataset,
        DatasetMetadata Metadata,
        string BinaryPath);

    /// <summary>
    /// Load and verify the frozen on-disk N=480 dataset. Any mismatch aborts before preparation/timing.
    /// </summary>
    public static GateResult LoadAndRequire(string binaryPath, int elementsPerSample)
    {
        if (string.IsNullOrWhiteSpace(binaryPath))
        {
            throw new ArgumentException("Dataset binary path is required.", nameof(binaryPath));
        }

        var full = Path.GetFullPath(binaryPath);
        var metadata = DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(full);

        if (metadata.SampleCount != SampleCount)
        {
            throw new InvalidOperationException(
                $"Frozen dataset SampleCount={metadata.SampleCount}; required {SampleCount}.");
        }

        if (metadata.ExpectedByteLength != ExpectedByteLength)
        {
            throw new InvalidOperationException(
                $"Frozen dataset ExpectedByteLength={metadata.ExpectedByteLength}; required {ExpectedByteLength}.");
        }

        if (!string.Equals(metadata.DatasetSha256, NormativeSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Frozen dataset sidecar SHA-256 '{metadata.DatasetSha256}' != normative '{NormativeSha256}'.");
        }

        if (metadata.DataSeed != DataSeed ||
            metadata.InitSequence != InitSequence ||
            !string.Equals(metadata.PrngAlgorithm, PrngAlgorithm, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Frozen dataset generator specification (seed/sequence/PRNG) does not match the approved identity.");
        }

        if (metadata.ElementsPerSample != elementsPerSample)
        {
            throw new InvalidOperationException(
                $"Frozen dataset ElementsPerSample={metadata.ElementsPerSample}; contract expects {elementsPerSample}.");
        }

        var dataset = FlatFloat32Dataset.Load(full, elementsPerSample);
        ExecutorPreconditions.RequireOnDiskDatasetIdentity(dataset);

        if (dataset.SampleCount != SampleCount)
        {
            throw new InvalidOperationException(
                $"Loaded dataset SampleCount={dataset.SampleCount}; required {SampleCount}.");
        }

        if (!string.Equals(dataset.Sha256, NormativeSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Recomputed file SHA-256 '{dataset.Sha256}' != normative '{NormativeSha256}'.");
        }

        if (!string.Equals(dataset.Sha256, metadata.DatasetSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Recomputed SHA-256 does not match sidecar DatasetSha256.");
        }

        var fileInfo = new FileInfo(full);
        if (fileInfo.Length != ExpectedByteLength)
        {
            throw new InvalidOperationException(
                $"On-disk byte length {fileInfo.Length} != required {ExpectedByteLength}.");
        }

        return new GateResult(dataset, metadata, full);
    }
}
