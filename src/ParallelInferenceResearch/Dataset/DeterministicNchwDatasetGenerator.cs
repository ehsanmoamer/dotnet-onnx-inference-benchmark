using System.Security.Cryptography;
using System.Text.Json;

namespace ParallelInferenceResearch.Dataset;

/// <summary>
/// Generates approved synthetic float32 NCHW datasets from sample zero using PCG-XSH-RR 32.
/// Does not execute Pilot-256 research generation by itself; callers choose sampleCount.
/// </summary>
public static class DeterministicNchwDatasetGenerator
{
    public const int Channels = 3;
    public const int Height = 224;
    public const int Width = 224;
    public const int ElementsPerSample = Channels * Height * Width; // 150528
    public const string BinaryFormatId = "raw-sample-major-nchw-ieee754-float32";
    public const string SidecarExtension = ".meta.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Generates <paramref name="sampleCount"/> samples in memory from sample index 0.
    /// Layout: sample-major contiguous NCHW; each sample consumes exactly
    /// <see cref="ElementsPerSample"/> PRNG outputs.
    /// </summary>
    public static float[] GenerateInMemory(int sampleCount)
    {
        if (sampleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount), "sampleCount must be positive.");
        }

        var total = checked(sampleCount * ElementsPerSample);
        var values = new float[total];
        var rng = Pcg32XshRr.CreateApproved();

        for (var i = 0; i < total; i++)
        {
            values[i] = ApprovedFloatMapping.Map(rng.NextUInt32());
        }

        return values;
    }

    /// <summary>
    /// Writes a dataset binary and sidecar under <paramref name="directory"/> using a temp file
    /// then replace, so a partial write is not presented as a completed artifact.
    /// </summary>
    public static DatasetWriteResult WriteAtomic(
        string directory,
        int sampleCount,
        string? binaryFileName = null,
        string? generatorCommit = null)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Directory is required.", nameof(directory));
        }

        if (sampleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount), "sampleCount must be positive.");
        }

        Directory.CreateDirectory(directory);

        var fileName = string.IsNullOrWhiteSpace(binaryFileName)
            ? BuildDefaultBinaryFileName(sampleCount)
            : Path.GetFileName(binaryFileName);

        if (fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("binaryFileName must be a plain same-directory filename.", nameof(binaryFileName));
        }

        if (!fileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("binaryFileName must end with .bin.", nameof(binaryFileName));
        }

        var binaryPath = Path.GetFullPath(Path.Combine(directory, fileName));
        // Sidecar sits next to the binary as <name>.meta.json (not <name>.bin.meta.json).
        var sidecarPath = Path.Combine(
            Path.GetDirectoryName(binaryPath)!,
            Path.GetFileNameWithoutExtension(binaryPath) + SidecarExtension);

        var tempPath = binaryPath + ".tmp";
        var expectedBytes = checked((long)sampleCount * ElementsPerSample * sizeof(float));

        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            var values = GenerateInMemory(sampleCount);
            var byteLength = checked(values.Length * sizeof(float));
            if (byteLength != expectedBytes)
            {
                throw new InvalidOperationException(
                    $"Internal length mismatch: generated {byteLength} bytes, expected {expectedBytes}.");
            }

            var bytes = new byte[byteLength];
            Buffer.BlockCopy(values, 0, bytes, 0, byteLength);

            using (var fs = new FileStream(
                       tempPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       bufferSize: 1024 * 1024,
                       FileOptions.SequentialScan))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            File.Move(tempPath, binaryPath, overwrite: true);

            var metadata = new DatasetMetadata
            {
                SchemaVersion = "1.0",
                GeneratedUtc = DateTime.UtcNow.ToString("O"),
                SampleCount = sampleCount,
                Channels = Channels,
                Height = Height,
                Width = Width,
                ElementsPerSample = ElementsPerSample,
                DataSeed = Pcg32XshRr.ApprovedInitState,
                InitSequence = Pcg32XshRr.ApprovedInitSequence,
                PrngAlgorithm = Pcg32XshRr.AlgorithmId,
                PrngMultiplier = Pcg32XshRr.Multiplier.ToString(),
                IncrementFormula = "(InitSequence << 1) | 1",
                FloatMapping = ApprovedFloatMapping.MappingId,
                ByteOrder = "little-endian",
                BinaryFormat = BinaryFormatId,
                BinaryFile = fileName,
                ExpectedByteLength = expectedBytes,
                DatasetSha256 = sha,
                GeneratorCommit = generatorCommit
            };

            var sidecarTemp = sidecarPath + ".tmp";
            var json = JsonSerializer.Serialize(metadata, JsonOptions);
            File.WriteAllText(sidecarTemp, json);
            File.Move(sidecarTemp, sidecarPath, overwrite: true);

            return new DatasetWriteResult(binaryPath, sidecarPath, metadata, values);
        }
        catch
        {
            TryDelete(tempPath);
            TryDelete(sidecarPath + ".tmp");
            throw;
        }
    }

    public static string BuildDefaultBinaryFileName(int sampleCount) =>
        $"dataset-n{sampleCount}-seed{Pcg32XshRr.ApprovedInitState}-pcg32.bin";

    public static long ComputeExpectedByteLength(int sampleCount)
    {
        if (sampleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        return checked((long)sampleCount * ElementsPerSample * sizeof(float));
    }

    /// <summary>
    /// Verifies on-disk binary length and SHA-256 against sidecar metadata. Fail closed.
    /// </summary>
    public static DatasetMetadata LoadAndVerifyMetadata(string binaryPath)
    {
        var full = Path.GetFullPath(binaryPath);
        if (!File.Exists(full))
        {
            throw new FileNotFoundException("Dataset binary not found.", full);
        }

        var sidecar = Path.Combine(
            Path.GetDirectoryName(full)!,
            Path.GetFileNameWithoutExtension(full) + SidecarExtension);
        if (!File.Exists(sidecar))
        {
            throw new InvalidOperationException($"Required dataset sidecar is missing: {sidecar}");
        }

        var metadata = JsonSerializer.Deserialize<DatasetMetadata>(File.ReadAllText(sidecar), JsonOptions)
                       ?? throw new InvalidOperationException("Dataset sidecar deserialized to null.");

        var bytes = File.ReadAllBytes(full);
        if (bytes.Length != metadata.ExpectedByteLength)
        {
            throw new InvalidOperationException(
                $"Dataset byte length {bytes.Length} != ExpectedByteLength {metadata.ExpectedByteLength}.");
        }

        if (bytes.Length != ComputeExpectedByteLength(metadata.SampleCount))
        {
            throw new InvalidOperationException("Dataset byte length does not match sampleCount contract.");
        }

        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, metadata.DatasetSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Dataset SHA-256 mismatch: file='{actualSha}', sidecar='{metadata.DatasetSha256}'.");
        }

        return metadata;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup of incomplete artifacts.
        }
    }
}

/// <summary>Result of an atomic dataset write.</summary>
public sealed class DatasetWriteResult
{
    public DatasetWriteResult(
        string binaryPath,
        string sidecarPath,
        DatasetMetadata metadata,
        float[] values)
    {
        BinaryPath = binaryPath;
        SidecarPath = sidecarPath;
        Metadata = metadata;
        Values = values;
    }

    public string BinaryPath { get; }
    public string SidecarPath { get; }
    public DatasetMetadata Metadata { get; }
    public float[] Values { get; }
}
