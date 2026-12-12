using Microsoft.ML.OnnxRuntime;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Immutable application-level snapshot of approved session settings captured at factory time.
/// Does not claim that native ORT Session settings can be introspected after construction.
/// </summary>
public sealed class ApprovedSessionConfigurationSnapshot
{
    public required ExecutionMode ExecutionMode { get; init; }
    public required int IntraOpNumThreads { get; init; }
    public required int InterOpNumThreads { get; init; }
    public required GraphOptimizationLevel GraphOptimizationLevel { get; init; }
    public required string ExecutionProviderIdentity { get; init; }
    public required string ApprovedConfigurationText { get; init; }
    public required string ModelPath { get; init; }
    public required string ModelSha256 { get; init; }
    public required string OnnxRuntimeVersion { get; init; }
    public required string DotnetRuntimeVersion { get; init; }

    public string ToProvenanceString() =>
        $"{ApprovedConfigurationText};EP={ExecutionProviderIdentity};ModelSha256={ModelSha256};" +
        $"ORT={OnnxRuntimeVersion};DotNet={DotnetRuntimeVersion}";
}
