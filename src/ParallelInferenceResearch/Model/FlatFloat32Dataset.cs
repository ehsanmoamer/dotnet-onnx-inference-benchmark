using System.Security.Cryptography;

namespace ParallelInferenceResearch.Model;

/// <summary>
/// Loads an existing fixed float32 NCHW dataset file. Does not generate datasets.
/// Identity control for this implementation is the file SHA-256.
/// </summary>
public sealed class FlatFloat32Dataset
{
    private FlatFloat32Dataset(
        string path,
        string sha256,
        int sampleCount,
        int elementsPerSample,
        float[] values,
        bool isInMemoryTestFixture)
    {
        Path = path;
        Sha256 = sha256;
        SampleCount = sampleCount;
        ElementsPerSample = elementsPerSample;
        Values = values;
        IsInMemoryTestFixture = isInMemoryTestFixture;
    }

    public string Path { get; }
    public string Sha256 { get; }
    public int SampleCount { get; }
    public int ElementsPerSample { get; }
    public float[] Values { get; }

    /// <summary>
    /// True only for <see cref="CreateInMemory"/> fixtures. Official M7 workloads must use on-disk Load + SHA-256.
    /// </summary>
    public bool IsInMemoryTestFixture { get; }

    public ReadOnlySpan<float> GetSample(int index)
    {
        if (index < 0 || index >= SampleCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return Values.AsSpan(index * ElementsPerSample, ElementsPerSample);
    }

    public static FlatFloat32Dataset Load(string path, int elementsPerSample)
    {
        if (elementsPerSample <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elementsPerSample));
        }

        var full = System.IO.Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw new FileNotFoundException("Dataset file not found.", full);
        }

        var bytes = File.ReadAllBytes(full);
        if (bytes.Length % sizeof(float) != 0)
        {
            throw new InvalidOperationException("Dataset byte length is not a multiple of float32.");
        }

        var floatCount = bytes.Length / sizeof(float);
        if (floatCount % elementsPerSample != 0)
        {
            throw new InvalidOperationException(
                $"Dataset float count {floatCount} is not divisible by elementsPerSample {elementsPerSample}.");
        }

        var values = new float[floatCount];
        Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return new FlatFloat32Dataset(
            full,
            sha,
            floatCount / elementsPerSample,
            elementsPerSample,
            values,
            isInMemoryTestFixture: false);
    }

    /// <summary>
    /// In-memory dataset for tests and harnesses only.
    /// Official M7 workloads must use <see cref="Load"/> on a verified on-disk file bound by metadata/SHA-256
    /// (<see cref="Inference.ExecutorPreconditions.RequireOnDiskDatasetIdentity"/>).
    /// </summary>
    public static FlatFloat32Dataset CreateInMemory(
        float[] values,
        int elementsPerSample,
        string identityLabel = "in-memory")
    {
        ArgumentNullException.ThrowIfNull(values);
        if (elementsPerSample <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elementsPerSample));
        }

        if (values.Length == 0 || values.Length % elementsPerSample != 0)
        {
            throw new ArgumentException(
                $"Value length {values.Length} must be a positive multiple of elementsPerSample {elementsPerSample}.",
                nameof(values));
        }

        var copy = new float[values.Length];
        Buffer.BlockCopy(values, 0, copy, 0, values.Length * sizeof(float));
        var bytes = new byte[copy.Length * sizeof(float)];
        Buffer.BlockCopy(copy, 0, bytes, 0, bytes.Length);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return new FlatFloat32Dataset(
            identityLabel,
            sha,
            copy.Length / elementsPerSample,
            elementsPerSample,
            copy,
            isInMemoryTestFixture: true);
    }
}
