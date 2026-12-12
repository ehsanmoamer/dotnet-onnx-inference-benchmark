namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// Transparent calibration observation summary. Does not freeze or invent atol/rtol.
/// </summary>
public sealed class CalibrationObservationReport
{
    public required string ProcedureId { get; init; }
    public required string PartitionId { get; init; }
    public required int StartSampleInclusive { get; init; }
    public required int SampleCount { get; init; }
    public required string DatasetSha256 { get; init; }
    public required string ReferenceBinarySha256 { get; init; }
    public required string ScenarioId { get; init; }
    public required string SessionConfiguration { get; init; }
    public required string OnnxRuntimeVersion { get; init; }
    public required string DotnetRuntimeVersion { get; init; }
    public required double MaxAbsDiff { get; init; }
    public required double? MaxRelDiffDefined { get; init; }
    public required long RelDiffUndefinedCount { get; init; }
    public required double AbsP50 { get; init; }
    public required double AbsP90 { get; init; }
    public required double AbsP99 { get; init; }
    public required double AbsP100 { get; init; }
    public required IReadOnlyList<CandidatePolicyEvaluation> CandidateEvaluations { get; init; }
}

public sealed class CandidatePolicyEvaluation
{
    public required string CandidateId { get; init; }
    public required double Atol { get; init; }
    public required double Rtol { get; init; }
    public required long FailingElementCount { get; init; }
    public required int FailingSampleCount { get; init; }
    public required IReadOnlyList<int> FirstFailingSampleIndices { get; init; }
    public required bool WouldPass { get; init; }
}
