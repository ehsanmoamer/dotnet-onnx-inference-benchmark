using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class ReferenceStoreTests
{
    private static ReferenceIdentityExpectations Expectations(int n = 2, int width = 4) => new()
    {
        ModelFile = "resnet18-v1-7.onnx",
        ModelSha256 = "modelhash",
        DatasetSha256 = "datasethash",
        SampleCount = n,
        OutputWidth = width,
        DatasetSeed = null,
        DatasetPrngAlgorithm = null,
        OnnxRuntimeVersion = "1.32.0-test",
        DotnetRuntimeVersion = Environment.Version.ToString(),
        ExecutionProvider = "CPU",
        SessionConfiguration = "test-config",
        OutputTensorName = "resnetv15_dense0_fwd"
    };

    [Fact]
    public void Create_load_and_integrity_roundtrip()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        var expectations = Expectations();

        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, expectations, allowReplaceExisting: false))
        {
        }

        using var loaded = OutputReferenceStore.LoadVerified(dir, expectations);
        Assert.Equal(2, loaded.SampleCount);
        Assert.Equal(4, loaded.OutputWidth);
        Assert.Equal(logits, loaded.Logits.ToArray());
        Assert.True(File.Exists(Path.Combine(dir, OutputReferenceStore.LockFileName)));
        Assert.True(File.Exists(Path.Combine(dir, OutputReferenceStore.ManifestFileName)));
        Assert.True(File.Exists(Path.Combine(dir, loaded.Metadata.BinaryFile)));
    }

    [Fact]
    public void Missing_store_fails_closed()
    {
        var dir = NewTempDir();
        EnsureLockOnly(dir);
        var ex = Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, Expectations()));
        Assert.Contains("absent", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Incomplete_pair_fails_closed()
    {
        var dir = NewTempDir();
        EnsureLockOnly(dir);
        File.WriteAllBytes(Path.Combine(dir, "reference-b1-deadbeef.bin"), new byte[16]);
        var ex = Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, Expectations()));
        Assert.Contains("Incomplete", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Corrupt_binary_hash_fails_closed()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        var expectations = Expectations();
        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, expectations, allowReplaceExisting: false))
        {
        }

        var metaPath = Path.Combine(dir, OutputReferenceStore.ManifestFileName);
        var json = File.ReadAllText(metaPath);
        // Point at the real file but break the recorded hash.
        json = json.Replace("\"binarySha256\":", "\"binarySha256\":");
        var broken = System.Text.RegularExpressions.Regex.Replace(
            json,
            "\"binarySha256\":\\s*\"[0-9a-fA-F]+\"",
            "\"binarySha256\": \"0000000000000000000000000000000000000000000000000000000000000000\"");
        File.WriteAllText(metaPath, broken);

        Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, expectations));
    }

    [Fact]
    public void Identity_mismatch_fails_closed()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, Expectations(), allowReplaceExisting: false))
        {
        }

        var wrong = Expectations();
        wrong = new ReferenceIdentityExpectations
        {
            ModelFile = wrong.ModelFile,
            ModelSha256 = "other-model",
            DatasetSha256 = wrong.DatasetSha256,
            SampleCount = wrong.SampleCount,
            OutputWidth = wrong.OutputWidth,
            OnnxRuntimeVersion = wrong.OnnxRuntimeVersion,
            DotnetRuntimeVersion = wrong.DotnetRuntimeVersion,
            ExecutionProvider = wrong.ExecutionProvider,
            SessionConfiguration = wrong.SessionConfiguration,
            OutputTensorName = wrong.OutputTensorName
        };

        Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, wrong));
    }

    [Fact]
    public void ModelFile_mismatch_fails_closed()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, Expectations(), allowReplaceExisting: false))
        {
        }

        var baseExpectations = Expectations();
        var wrong = new ReferenceIdentityExpectations
        {
            ModelFile = "other-model.onnx",
            ModelSha256 = baseExpectations.ModelSha256,
            DatasetSha256 = baseExpectations.DatasetSha256,
            SampleCount = baseExpectations.SampleCount,
            OutputWidth = baseExpectations.OutputWidth,
            OnnxRuntimeVersion = baseExpectations.OnnxRuntimeVersion,
            DotnetRuntimeVersion = baseExpectations.DotnetRuntimeVersion,
            ExecutionProvider = baseExpectations.ExecutionProvider,
            SessionConfiguration = baseExpectations.SessionConfiguration,
            OutputTensorName = baseExpectations.OutputTensorName
        };

        var ex = Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, wrong));
        Assert.Contains("ModelFile", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DotnetRuntimeVersion_mismatch_fails_closed()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, Expectations(), allowReplaceExisting: false))
        {
        }

        var baseExpectations = Expectations();
        var wrong = new ReferenceIdentityExpectations
        {
            ModelFile = baseExpectations.ModelFile,
            ModelSha256 = baseExpectations.ModelSha256,
            DatasetSha256 = baseExpectations.DatasetSha256,
            SampleCount = baseExpectations.SampleCount,
            OutputWidth = baseExpectations.OutputWidth,
            OnnxRuntimeVersion = baseExpectations.OnnxRuntimeVersion,
            DotnetRuntimeVersion = "0.0.0-not-this-runtime",
            ExecutionProvider = baseExpectations.ExecutionProvider,
            SessionConfiguration = baseExpectations.SessionConfiguration,
            OutputTensorName = baseExpectations.OutputTensorName
        };

        var ex = Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, wrong));
        Assert.Contains("DotnetRuntimeVersion", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_does_not_overwrite_without_regenerate_flag()
    {
        var dir = NewTempDir();
        var logits = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        using (OutputReferenceStore.CreateOrRegenerate(dir, logits, Expectations(), allowReplaceExisting: false))
        {
        }

        Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.CreateOrRegenerate(dir, logits, Expectations(), allowReplaceExisting: false));
    }

    [Fact]
    public void Regenerate_replaces_manifest_and_keeps_content_addressed_binaries()
    {
        var dir = NewTempDir();
        var first = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();
        var second = Enumerable.Range(0, 8).Select(i => (float)(i + 10)).ToArray();
        string firstBin;
        using (var store = OutputReferenceStore.CreateOrRegenerate(dir, first, Expectations(), allowReplaceExisting: false))
        {
            firstBin = store.Metadata.BinaryFile;
        }

        using var regenerated = OutputReferenceStore.CreateOrRegenerate(dir, second, Expectations(), allowReplaceExisting: true);
        Assert.NotEqual(firstBin, regenerated.Metadata.BinaryFile);
        Assert.True(File.Exists(Path.Combine(dir, firstBin)));
        Assert.Equal(second, regenerated.Logits.ToArray());
    }

    [Fact]
    public void Exclusive_writer_blocks_shared_reader()
    {
        var dir = NewTempDir();
        var lockPath = Path.Combine(dir, OutputReferenceStore.LockFileName);
        File.WriteAllBytes(lockPath, Array.Empty<byte>());
        using var exclusive = new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Throws<InvalidOperationException>(() =>
            OutputReferenceStore.LoadVerified(dir, Expectations()));
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pir-ref-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void EnsureLockOnly(string dir)
    {
        File.WriteAllBytes(Path.Combine(dir, OutputReferenceStore.LockFileName), Array.Empty<byte>());
    }
}
