using System.Text.Json.Serialization;

namespace ParallelInferenceResearch.Dataset;

/// <summary>
/// Sidecar metadata for a generated float32 NCHW dataset binary.
/// </summary>
public sealed class DatasetMetadata
{
    public string SchemaVersion { get; set; } = "1.0";
    public string GeneratedUtc { get; set; } = "";
    public int SampleCount { get; set; }
    public int Channels { get; set; } = DeterministicNchwDatasetGenerator.Channels;
    public int Height { get; set; } = DeterministicNchwDatasetGenerator.Height;
    public int Width { get; set; } = DeterministicNchwDatasetGenerator.Width;
    public int ElementsPerSample { get; set; } = DeterministicNchwDatasetGenerator.ElementsPerSample;
    public ulong DataSeed { get; set; } = Pcg32XshRr.ApprovedInitState;
    public ulong InitSequence { get; set; } = Pcg32XshRr.ApprovedInitSequence;
    public string PrngAlgorithm { get; set; } = Pcg32XshRr.AlgorithmId;
    public string PrngMultiplier { get; set; } = Pcg32XshRr.Multiplier.ToString();
    public string IncrementFormula { get; set; } = "(InitSequence << 1) | 1";
    public string FloatMapping { get; set; } = ApprovedFloatMapping.MappingId;
    public string ByteOrder { get; set; } = "little-endian";
    public string BinaryFormat { get; set; } = DeterministicNchwDatasetGenerator.BinaryFormatId;
    public string BinaryFile { get; set; } = "";
    public long ExpectedByteLength { get; set; }
    public string DatasetSha256 { get; set; } = "";
    public string? GeneratorCommit { get; set; }

    [JsonIgnore]
    public long ExpectedElementCount => (long)SampleCount * ElementsPerSample;
}
