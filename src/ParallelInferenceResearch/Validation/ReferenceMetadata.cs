using System.Text.Json.Serialization;

namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Manifest for the active B1 reference. Values are filled from the actual run environment.
/// </summary>
public sealed class ReferenceMetadata
{
    public string SchemaVersion { get; set; } = "1.0";
    public string GeneratedUtc { get; set; } = "";
    public string ReferenceScenario { get; set; } = "B1";
    public string ModelFile { get; set; } = "";
    public string ModelSha256 { get; set; } = "";
    public string DatasetSha256 { get; set; } = "";
    public int SampleCount { get; set; }

    /// <summary>Recorded only when an approved dataset seed exists; otherwise null.</summary>
    public string? DatasetSeed { get; set; }

    /// <summary>Recorded only when an approved PRNG algorithm exists; otherwise null.</summary>
    public string? DatasetPrngAlgorithm { get; set; }

    public string OnnxRuntimeVersion { get; set; } = "";
    public string DotnetRuntimeVersion { get; set; } = "";
    public string ExecutionProvider { get; set; } = "";
    public string SessionConfiguration { get; set; } = "";
    public string OutputTensorName { get; set; } = "";
    public int[] TensorDimensions { get; set; } = [];
    public string DataType { get; set; } = "float32";
    public string BinaryFile { get; set; } = "";
    public string BinaryFormat { get; set; } = "raw-row-major-ieee754-float32";
    public string ByteOrder { get; set; } = "little-endian";
    public long ExpectedByteLength { get; set; }
    public string BinarySha256 { get; set; } = "";

    [JsonIgnore]
    public int OutputWidth =>
        TensorDimensions.Length == 2 ? TensorDimensions[1] : 0;
}
