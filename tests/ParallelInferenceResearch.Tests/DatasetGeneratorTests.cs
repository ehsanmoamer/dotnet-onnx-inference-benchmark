using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ParallelInferenceResearch.Dataset;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

public class DatasetGeneratorTests
{
    /// <summary>
    /// Independent known-answer vectors for standard pcg32 with seed=42, seq=54
    /// (classic PCG C demo stream). Verified against the specified algorithm before use.
    /// </summary>
    [Fact]
    public void Pcg_known_answer_vectors_match_standard_demo_seed42_seq54()
    {
        var rng = Pcg32XshRr.Create(initState: 42UL, initSequence: 54UL);
        uint[] expected =
        [
            0xA15C02B7u,
            0x7B47F409u,
            0xBA1D3330u,
            0x83D2F293u,
            0xBFA4784Bu,
            0xCBED606Eu
        ];

        foreach (var e in expected)
        {
            Assert.Equal(e, rng.NextUInt32());
        }
    }

    [Fact]
    public void Pcg_approved_seed_produces_verified_first_outputs()
    {
        // Independently computed from the approved init procedure (not System.Random).
        var rng = Pcg32XshRr.CreateApproved();
        Assert.Equal(109UL, rng.Increment);
        uint[] expected =
        [
            0xAD871FDFu,
            0x89E099F4u,
            0x30F130FAu,
            0x696C25E3u,
            0x37AB4227u
        ];

        foreach (var e in expected)
        {
            Assert.Equal(e, rng.NextUInt32());
        }
    }

    [Fact]
    public void Pcg_is_deterministic_for_fixed_seed()
    {
        var a = Pcg32XshRr.CreateApproved();
        var b = Pcg32XshRr.CreateApproved();
        for (var i = 0; i < 10_000; i++)
        {
            Assert.Equal(a.NextUInt32(), b.NextUInt32());
        }
    }

    [Fact]
    public void Float_mapping_preserves_operation_order_and_range()
    {
        // Spot-check exact binary32 results for a few uint inputs.
        Assert.Equal(-2.0f, ApprovedFloatMapping.Map(0u));
        // mantissa = 0xFFFFFF for r with top 24 bits set after >> 8
        var almostOne = ApprovedFloatMapping.Map(0xFFFFFFFFu);
        Assert.True(almostOne < 2.0f);
        Assert.True(almostOne >= -2.0f);

        var rng = Pcg32XshRr.CreateApproved();
        for (var i = 0; i < 100_000; i++)
        {
            var x = ApprovedFloatMapping.Map(rng.NextUInt32());
            Assert.True(x >= -2.0f && x < 2.0f, $"value {x} out of [-2, 2) at i={i}");
            Assert.Equal(sizeof(float), Marshal.SizeOf(x));
        }
    }

    [Fact]
    public void GenerateInMemory_is_bitwise_identical_across_repeated_runs()
    {
        var first = DeterministicNchwDatasetGenerator.GenerateInMemory(sampleCount: 2);
        var second = DeterministicNchwDatasetGenerator.GenerateInMemory(sampleCount: 2);
        Assert.Equal(first.Length, second.Length);
        Assert.True(first.AsSpan().SequenceEqual(second));
    }

    [Fact]
    public void GenerateInMemory_uses_float32_and_expected_length()
    {
        const int n = 2;
        var values = DeterministicNchwDatasetGenerator.GenerateInMemory(n);
        Assert.Equal(n * DeterministicNchwDatasetGenerator.ElementsPerSample, values.Length);
        Assert.Equal(150528, DeterministicNchwDatasetGenerator.ElementsPerSample);
        Assert.Equal(
            3 * 224 * 224,
            DeterministicNchwDatasetGenerator.Channels
            * DeterministicNchwDatasetGenerator.Height
            * DeterministicNchwDatasetGenerator.Width);
        Assert.Equal(sizeof(float), Buffer.ByteLength(values) / values.Length);
    }

    [Fact]
    public void Each_sample_consumes_exactly_ElementsPerSample_PRNG_outputs()
    {
        const int n = 2;
        var dataset = DeterministicNchwDatasetGenerator.GenerateInMemory(n);
        var rng = Pcg32XshRr.CreateApproved();

        for (var sample = 0; sample < n; sample++)
        {
            var offset = sample * DeterministicNchwDatasetGenerator.ElementsPerSample;
            for (var i = 0; i < DeterministicNchwDatasetGenerator.ElementsPerSample; i++)
            {
                var expected = ApprovedFloatMapping.Map(rng.NextUInt32());
                Assert.Equal(expected, dataset[offset + i]);
            }
        }
    }

    [Fact]
    public void Sample_major_NCHW_ordering_is_linear_C_then_H_then_W()
    {
        // Values are filled in contiguous index order for sample-major NCHW:
        // index = (((c * H) + h) * W) + w within each sample.
        var sample = DeterministicNchwDatasetGenerator.GenerateInMemory(1);
        var rng = Pcg32XshRr.CreateApproved();
        const int c = 1, h = 10, w = 20;
        var index =
            ((c * DeterministicNchwDatasetGenerator.Height) + h) * DeterministicNchwDatasetGenerator.Width + w;

        for (var i = 0; i <= index; i++)
        {
            var mapped = ApprovedFloatMapping.Map(rng.NextUInt32());
            if (i == index)
            {
                Assert.Equal(mapped, sample[index]);
            }
        }
    }

    [Fact]
    public void All_generated_values_lie_in_half_open_range()
    {
        var values = DeterministicNchwDatasetGenerator.GenerateInMemory(1);
        Assert.All(values, v =>
        {
            Assert.True(float.IsFinite(v));
            Assert.True(v >= -2.0f && v < 2.0f);
        });
    }

    [Fact]
    public void Prefix_of_larger_dataset_matches_independently_generated_smaller_dataset()
    {
        // General generate-from-zero property (fast).
        var small = DeterministicNchwDatasetGenerator.GenerateInMemory(2);
        var large = DeterministicNchwDatasetGenerator.GenerateInMemory(5);
        Assert.True(large.AsSpan(0, small.Length).SequenceEqual(small));
    }

    [Fact]
    public void First_256_samples_of_larger_dataset_match_independent_Pilot256()
    {
        // Required Pilot-256 prefix identity. Generates ~147 MiB twice; deterministic, not timed.
        var pilot256 = DeterministicNchwDatasetGenerator.GenerateInMemory(256);
        var larger = DeterministicNchwDatasetGenerator.GenerateInMemory(257);
        Assert.Equal(256 * 150528, pilot256.Length);
        Assert.True(larger.AsSpan(0, pilot256.Length).SequenceEqual(pilot256));
    }

    [Fact]
    public void Atomic_write_file_length_and_sha256_match_complete_bytes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pir-ds-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            const int n = 2;
            var result = DeterministicNchwDatasetGenerator.WriteAtomic(dir, n);
            var bytes = File.ReadAllBytes(result.BinaryPath);
            Assert.Equal(DeterministicNchwDatasetGenerator.ComputeExpectedByteLength(n), bytes.Length);
            Assert.Equal(n * 150528 * sizeof(float), bytes.Length);

            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            Assert.Equal(sha, result.Metadata.DatasetSha256);

            var verified = DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(result.BinaryPath);
            Assert.Equal(n, verified.SampleCount);
            Assert.Equal(sha, verified.DatasetSha256);
            Assert.True(File.Exists(result.SidecarPath));

            // Loader compatibility with existing FlatFloat32Dataset.
            var loaded = FlatFloat32Dataset.Load(
                result.BinaryPath,
                DeterministicNchwDatasetGenerator.ElementsPerSample);
            Assert.Equal(n, loaded.SampleCount);
            Assert.Equal(sha, loaded.Sha256);
            Assert.True(loaded.Values.AsSpan().SequenceEqual(result.Values));

            // Little-endian float32 on disk.
            var firstFloatBits = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4));
            Assert.Equal(BitConverter.SingleToInt32Bits(result.Values[0]), firstFloatBits);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // ignore cleanup failures on temp
            }
        }
    }

    [Fact]
    public void Rejects_non_positive_sample_count()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DeterministicNchwDatasetGenerator.GenerateInMemory(0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DeterministicNchwDatasetGenerator.WriteAtomic(Path.GetTempPath(), -1));
    }

    [Fact]
    public void LoadAndVerify_fails_closed_on_hash_mismatch()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pir-ds-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var result = DeterministicNchwDatasetGenerator.WriteAtomic(dir, sampleCount: 1);
            var bytes = File.ReadAllBytes(result.BinaryPath);
            bytes[0] ^= 0xFF;
            File.WriteAllBytes(result.BinaryPath, bytes);

            var ex = Assert.Throws<InvalidOperationException>(() =>
                DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(result.BinaryPath));
            Assert.Contains("SHA-256", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
            }
        }
    }
}
