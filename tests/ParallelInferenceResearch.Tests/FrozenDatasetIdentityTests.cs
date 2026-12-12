using System.Security.Cryptography;
using System.Text.Json;
using ParallelInferenceResearch.Dataset;
using ParallelInferenceResearch.Measurement;

namespace ParallelInferenceResearch.Tests;

public sealed class FrozenDatasetIdentityTests
{
    [Fact]
    public void LoadAndRequire_RejectsLengthMismatch()
    {
        var dir = CreateTempDir();
        try
        {
            var binary = Path.Combine(dir, "dataset-n480-seed20261127-pcg32.bin");
            var bytes = new byte[64];
            File.WriteAllBytes(binary, bytes);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            WriteSidecar(dir, sha, byteLength: 64);

            Assert.ThrowsAny<Exception>(() =>
                FrozenDatasetIdentity.LoadAndRequire(binary, DeterministicNchwDatasetGenerator.ElementsPerSample));
        }
        finally
        {
            TryDeleteDir(dir);
        }
    }

    [Fact]
    public void LoadAndRequire_RejectsInMemoryFixtureViaOnDiskRequirement()
    {
        // Normative path requires on-disk Load; CreateInMemory is rejected by RequireOnDiskDatasetIdentity.
        var values = new float[32 * DeterministicNchwDatasetGenerator.ElementsPerSample];
        var dataset = Model.FlatFloat32Dataset.CreateInMemory(values, DeterministicNchwDatasetGenerator.ElementsPerSample);
        Assert.True(dataset.IsInMemoryTestFixture);
        Assert.Throws<InvalidOperationException>(() =>
            Inference.ExecutorPreconditions.RequireOnDiskDatasetIdentity(dataset));
    }

    [Fact]
    public void LoadAndRequire_AcceptsNormativeFile_WhenPresent()
    {
        var path = FindNormativeDataset();
        if (path is null)
        {
            // Dataset binary is gitignored; absence is not a test failure for infrastructure.
            return;
        }

        var result = FrozenDatasetIdentity.LoadAndRequire(
            path,
            DeterministicNchwDatasetGenerator.ElementsPerSample);
        Assert.Equal(FrozenDatasetIdentity.SampleCount, result.Dataset.SampleCount);
        Assert.Equal(FrozenDatasetIdentity.NormativeSha256, result.Dataset.Sha256);
        Assert.False(result.Dataset.IsInMemoryTestFixture);
    }

    private static string? FindNormativeDataset()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, FrozenDatasetIdentity.DefaultRelativeBinaryPath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "m7-frozen-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteSidecar(string dir, string sha, long byteLength)
    {
        var meta = new DatasetMetadata
        {
            SampleCount = FrozenDatasetIdentity.SampleCount,
            ElementsPerSample = DeterministicNchwDatasetGenerator.ElementsPerSample,
            DataSeed = FrozenDatasetIdentity.DataSeed,
            InitSequence = FrozenDatasetIdentity.InitSequence,
            PrngAlgorithm = FrozenDatasetIdentity.PrngAlgorithm,
            BinaryFile = "dataset-n480-seed20261127-pcg32.bin",
            ExpectedByteLength = byteLength,
            DatasetSha256 = sha
        };
        File.WriteAllText(
            Path.Combine(dir, "dataset-n480-seed20261127-pcg32.meta.json"),
            JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // best effort
        }
    }
}
