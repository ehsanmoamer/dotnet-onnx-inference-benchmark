namespace ParallelInferenceResearch.Validation;

public sealed class ValidationReport
{
    public required int Repetition { get; init; }
    public required string ScenarioId { get; init; }
    public required ValidationStatus Status { get; init; }
    public required BufferCompleteness BufferCompleteness { get; init; }
    public required bool ShapeOk { get; init; }
    public required bool AllFinite { get; init; }
    public required bool BitwiseEqual { get; init; }
    public required bool NumericalPolicyApplied { get; init; }
    public required double MaxAbsDiff { get; init; }
    public required double MaxRelDiff { get; init; }
    public required int WorstAbsSampleIndex { get; init; }
    public required int WorstAbsClassIndex { get; init; }
    public required long FailingElementCount { get; init; }
    public required int FailingSampleCount { get; init; }
    public required IReadOnlyList<int> FirstFailingSampleIndices { get; init; }
    public required int ArgmaxMismatchCount { get; init; }
    public required string TolerancePolicyId { get; init; }
    public required string? ReferenceBinarySha256 { get; init; }
    public string? Message { get; init; }

    public bool IsSummaryEligible =>
        Status is ValidationStatus.Valid or ValidationStatus.ValidWithDiagnosticNote;
}
