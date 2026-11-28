using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Content-addressed immutable B1 reference binary + atomically replaced manifest.
/// Persistent lock file is never deleted during normal operation.
/// </summary>
public sealed class OutputReferenceStore : IDisposable
{
    public const string ManifestFileName = "reference-b1.meta.json";
    public const string LockFileName = "reference-b1.lock";
    public const string BinaryFilePrefix = "reference-b1-";
    public const string BinaryFileSuffix = ".bin";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly float[] _logits;
    private FileStream? _heldLock;

    private OutputReferenceStore(
        string directory,
        ReferenceMetadata metadata,
        float[] logits,
        FileStream? heldLockDuringLoad)
    {
        DirectoryPath = directory;
        Metadata = metadata;
        _logits = logits;
        _heldLock = heldLockDuringLoad;
    }

    public string DirectoryPath { get; }
    public ReferenceMetadata Metadata { get; }
    public string BinarySha256 => Metadata.BinarySha256;
    public int SampleCount => Metadata.SampleCount;
    public int OutputWidth => Metadata.OutputWidth;
    public ReadOnlySpan<float> Logits => _logits;

    /// <summary>
    /// Fail-closed load: verify under a shared lock, copy logits into memory, then release the lock
    /// before timed execution. Never silently regenerates.
    /// </summary>
    public static OutputReferenceStore LoadVerified(string directory, ReferenceIdentityExpectations expectations)
    {
        ArgumentNullException.ThrowIfNull(expectations);
        Directory.CreateDirectory(directory);

        var lockPath = Path.Combine(directory, LockFileName);
        EnsureLockFileExists(lockPath);

        FileStream sharedLock;
        try
        {
            sharedLock = new FileStream(
                lockPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException(
                $"Could not acquire shared lock on '{lockPath}'. Another writer may hold the reference store. {ex.Message}",
                ex);
        }

        try
        {
            var manifestPath = Path.Combine(directory, ManifestFileName);
            var hasManifest = File.Exists(manifestPath);
            var binFiles = Directory.GetFiles(directory, $"{BinaryFilePrefix}*{BinaryFileSuffix}");
            var tmpFiles = Directory.GetFiles(directory, "*.tmp");

            if (!hasManifest && binFiles.Length == 0)
            {
                throw new InvalidOperationException(
                    "B1 reference store is absent. Run an explicit create-reference operation; " +
                    "normal execution never creates a reference automatically.");
            }

            if (!hasManifest && (binFiles.Length > 0 || tmpFiles.Length > 0))
            {
                throw new InvalidOperationException(
                    "Incomplete B1 reference store: binary and/or temp files exist without a manifest. Aborting.");
            }

            var json = File.ReadAllText(manifestPath);
            var metadata = JsonSerializer.Deserialize<ReferenceMetadata>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to parse reference-b1.meta.json.");

            ValidateMetadataIdentity(metadata, expectations, directory);

            var binaryPath = Path.Combine(directory, metadata.BinaryFile);
            if (!File.Exists(binaryPath))
            {
                throw new InvalidOperationException(
                    $"Referenced binary '{metadata.BinaryFile}' is missing. Aborting.");
            }

            if (!BitConverter.IsLittleEndian)
            {
                throw new InvalidOperationException("Reference binary requires little-endian host.");
            }

            var bytes = File.ReadAllBytes(binaryPath);
            if (bytes.LongLength != metadata.ExpectedByteLength)
            {
                throw new InvalidOperationException(
                    $"Binary length {bytes.LongLength} != expected {metadata.ExpectedByteLength}.");
            }

            var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(actualSha, metadata.BinarySha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Binary SHA-256 does not match the manifest.");
            }

            var expectedName = BuildBinaryFileName(metadata.BinarySha256);
            if (!string.Equals(metadata.BinaryFile, expectedName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Manifest binaryFile '{metadata.BinaryFile}' does not match content hash name '{expectedName}'.");
            }

            if (bytes.Length % sizeof(float) != 0)
            {
                throw new InvalidOperationException("Binary length is not a multiple of float32.");
            }

            var logits = new float[bytes.Length / sizeof(float)];
            Buffer.BlockCopy(bytes, 0, logits, 0, bytes.Length);

            if (tmpFiles.Length > 0 || binFiles.Any(f =>
                    !string.Equals(Path.GetFileName(f), metadata.BinaryFile, StringComparison.OrdinalIgnoreCase)))
            {
                Console.Error.WriteLine(
                    "WARNING: Orphan temporary or unreferenced reference-b1 binaries exist beside a verified active store. " +
                    "The verified active reference will be used.");
            }

            // Release shared lock before returning; logits are already in memory.
            sharedLock.Dispose();
            return new OutputReferenceStore(directory, metadata, logits, heldLockDuringLoad: null);
        }
        catch
        {
            sharedLock.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Explicit create or regenerate under an exclusive lock. Never called as a side effect of normal load.
    /// </summary>
    public static OutputReferenceStore CreateOrRegenerate(
        string directory,
        float[] logits,
        ReferenceIdentityExpectations expectations,
        bool allowReplaceExisting)
    {
        ArgumentNullException.ThrowIfNull(logits);
        ArgumentNullException.ThrowIfNull(expectations);
        Directory.CreateDirectory(directory);

        if (!BitConverter.IsLittleEndian)
        {
            throw new InvalidOperationException("Reference binary requires little-endian host.");
        }

        var expectedElements = checked(expectations.SampleCount * expectations.OutputWidth);
        if (logits.Length != expectedElements)
        {
            throw new ArgumentException(
                $"Logits length {logits.Length} != SampleCount*OutputWidth ({expectedElements}).",
                nameof(logits));
        }

        var lockPath = Path.Combine(directory, LockFileName);
        EnsureLockFileExists(lockPath);

        FileStream exclusiveLock;
        try
        {
            exclusiveLock = new FileStream(
                lockPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException(
                $"Could not acquire exclusive lock on '{lockPath}'. {ex.Message}",
                ex);
        }

        try
        {
            var manifestPath = Path.Combine(directory, ManifestFileName);
            var manifestExists = File.Exists(manifestPath);
            if (manifestExists && !allowReplaceExisting)
            {
                throw new InvalidOperationException(
                    "reference-b1.meta.json already exists. Use regenerate mode to replace it explicitly.");
            }

            if (!manifestExists && !allowReplaceExisting)
            {
                var strayBins = Directory.GetFiles(directory, $"{BinaryFilePrefix}*{BinaryFileSuffix}");
                if (strayBins.Length > 0)
                {
                    throw new InvalidOperationException(
                        "Stray reference-b1-*.bin files exist without a manifest. Aborting create.");
                }
            }

            var byteLength = checked(logits.Length * sizeof(float));
            var bytes = new byte[byteLength];
            Buffer.BlockCopy(logits, 0, bytes, 0, byteLength);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var binaryFileName = BuildBinaryFileName(sha);
            var binaryPath = Path.Combine(directory, binaryFileName);

            if (!File.Exists(binaryPath))
            {
                var tmpBin = Path.Combine(directory, $"{binaryFileName}.{Guid.NewGuid():N}.tmp");
                try
                {
                    using (var fs = new FileStream(tmpBin, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes);
                        fs.Flush(flushToDisk: true);
                    }

                    File.Move(tmpBin, binaryPath, overwrite: false);
                }
                finally
                {
                    if (File.Exists(tmpBin))
                    {
                        TryDelete(tmpBin);
                    }
                }
            }
            else
            {
                var existing = File.ReadAllBytes(binaryPath);
                var existingSha = Convert.ToHexString(SHA256.HashData(existing)).ToLowerInvariant();
                if (existing.LongLength != byteLength ||
                    !string.Equals(existingSha, sha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Existing content-addressed binary '{binaryFileName}' is corrupt or mismatched.");
                }
            }

            var metadata = new ReferenceMetadata
            {
                SchemaVersion = "1.0",
                GeneratedUtc = DateTime.UtcNow.ToString("O"),
                ReferenceScenario = "B1",
                ModelFile = expectations.ModelFile,
                ModelSha256 = expectations.ModelSha256,
                DatasetSha256 = expectations.DatasetSha256,
                SampleCount = expectations.SampleCount,
                DatasetSeed = expectations.DatasetSeed,
                DatasetPrngAlgorithm = expectations.DatasetPrngAlgorithm,
                OnnxRuntimeVersion = expectations.OnnxRuntimeVersion,
                DotnetRuntimeVersion = expectations.DotnetRuntimeVersion,
                ExecutionProvider = expectations.ExecutionProvider,
                SessionConfiguration = expectations.SessionConfiguration,
                OutputTensorName = expectations.OutputTensorName,
                TensorDimensions = [expectations.SampleCount, expectations.OutputWidth],
                DataType = "float32",
                BinaryFile = binaryFileName,
                BinaryFormat = "raw-row-major-ieee754-float32",
                ByteOrder = "little-endian",
                ExpectedByteLength = byteLength,
                BinarySha256 = sha
            };

            var tmpMeta = Path.Combine(directory, $"{ManifestFileName}.{Guid.NewGuid():N}.tmp");
            try
            {
                var json = JsonSerializer.Serialize(metadata, JsonOptions);
                using (var fs = new FileStream(tmpMeta, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
                {
                    writer.Write(json);
                    writer.Flush();
                    fs.Flush(flushToDisk: true);
                }

                // First-time create: overwrite false. Replace existing manifest: overwrite true.
                // Same-directory/same-volume File.Move is the single-file commit point.
                File.Move(tmpMeta, manifestPath, overwrite: manifestExists);
            }
            finally
            {
                if (File.Exists(tmpMeta))
                {
                    TryDelete(tmpMeta);
                }
            }

            // Post-commit verification while still holding exclusive lock.
            var verifiedJson = File.ReadAllText(manifestPath);
            var verifiedMeta = JsonSerializer.Deserialize<ReferenceMetadata>(verifiedJson, JsonOptions)
                ?? throw new InvalidOperationException("Post-commit manifest parse failed.");
            ValidateMetadataIdentity(verifiedMeta, expectations, directory);
            var verifiedBytes = File.ReadAllBytes(Path.Combine(directory, verifiedMeta.BinaryFile));
            var verifiedSha = Convert.ToHexString(SHA256.HashData(verifiedBytes)).ToLowerInvariant();
            if (!string.Equals(verifiedSha, verifiedMeta.BinarySha256, StringComparison.OrdinalIgnoreCase) ||
                verifiedBytes.LongLength != verifiedMeta.ExpectedByteLength)
            {
                throw new InvalidOperationException("Post-commit binary verification failed.");
            }

            CleanupTemps(directory);

            var copy = new float[logits.Length];
            Array.Copy(logits, copy, logits.Length);
            exclusiveLock.Dispose();
            return new OutputReferenceStore(directory, verifiedMeta, copy, heldLockDuringLoad: null);
        }
        catch
        {
            exclusiveLock.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _heldLock?.Dispose();
        _heldLock = null;
    }

    public static string BuildBinaryFileName(string sha256Hex) =>
        $"{BinaryFilePrefix}{sha256Hex.ToLowerInvariant()}{BinaryFileSuffix}";

    private static void EnsureLockFileExists(string lockPath)
    {
        if (File.Exists(lockPath))
        {
            return;
        }

        using var fs = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
        // Persistent empty lock file; never deleted during normal operations.
    }

    private static void ValidateMetadataIdentity(
        ReferenceMetadata metadata,
        ReferenceIdentityExpectations expectations,
        string directory)
    {
        if (!string.Equals(metadata.ReferenceScenario, "B1", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"referenceScenario is '{metadata.ReferenceScenario}'; expected B1.");
        }

        if (string.IsNullOrWhiteSpace(metadata.BinaryFile) ||
            metadata.BinaryFile.Contains('/') ||
            metadata.BinaryFile.Contains('\\') ||
            metadata.BinaryFile.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Manifest binaryFile must be a plain same-directory filename.");
        }

        if (!Path.GetFullPath(Path.Combine(directory, metadata.BinaryFile))
                .StartsWith(Path.GetFullPath(directory), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Manifest binaryFile escapes the reference directory.");
        }

        RequireMatch(nameof(metadata.ModelFile), metadata.ModelFile, expectations.ModelFile);
        RequireMatch(nameof(metadata.ModelSha256), metadata.ModelSha256, expectations.ModelSha256);
        RequireMatch(nameof(metadata.DatasetSha256), metadata.DatasetSha256, expectations.DatasetSha256);
        RequireMatch(nameof(metadata.OnnxRuntimeVersion), metadata.OnnxRuntimeVersion, expectations.OnnxRuntimeVersion);
        RequireMatch(nameof(metadata.DotnetRuntimeVersion), metadata.DotnetRuntimeVersion, expectations.DotnetRuntimeVersion);
        RequireMatch(nameof(metadata.ExecutionProvider), metadata.ExecutionProvider, expectations.ExecutionProvider);
        RequireMatch(nameof(metadata.SessionConfiguration), metadata.SessionConfiguration, expectations.SessionConfiguration);
        RequireMatch(nameof(metadata.OutputTensorName), metadata.OutputTensorName, expectations.OutputTensorName);
        RequireMatch(nameof(metadata.DataType), metadata.DataType, "float32");

        if (metadata.SampleCount != expectations.SampleCount)
        {
            throw new InvalidOperationException(
                $"SampleCount {metadata.SampleCount} != expected {expectations.SampleCount}.");
        }

        if (metadata.TensorDimensions is not { Length: 2 } ||
            metadata.TensorDimensions[0] != expectations.SampleCount ||
            metadata.TensorDimensions[1] != expectations.OutputWidth)
        {
            throw new InvalidOperationException("TensorDimensions do not match expected [N, outputWidth].");
        }

        if (!string.Equals(metadata.ByteOrder, "little-endian", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unsupported byteOrder '{metadata.ByteOrder}'.");
        }
    }

    private static void RequireMatch(string name, string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{name} mismatch: manifest='{actual}', expected='{expected}'.");
        }
    }

    private static void CleanupTemps(string directory)
    {
        foreach (var tmp in Directory.GetFiles(directory, "*.tmp"))
        {
            TryDelete(tmp);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Best-effort cleanup only.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>
/// Identity fields that a loaded or created reference must match for the current run.
/// </summary>
public sealed class ReferenceIdentityExpectations
{
    public required string ModelFile { get; init; }
    public required string ModelSha256 { get; init; }
    public required string DatasetSha256 { get; init; }
    public required int SampleCount { get; init; }
    public required int OutputWidth { get; init; }
    public string? DatasetSeed { get; init; }
    public string? DatasetPrngAlgorithm { get; init; }
    public required string OnnxRuntimeVersion { get; init; }
    public required string DotnetRuntimeVersion { get; init; }
    public required string ExecutionProvider { get; init; }
    public required string SessionConfiguration { get; init; }
    public required string OutputTensorName { get; init; }
}
