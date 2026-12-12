using ParallelInferenceResearch.Calibration;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// RD-5: hard pre-campaign gate. All eight scenarios must pass the independent confirmation partition
/// under the frozen common policy. No silent exclusions.
/// </summary>
public static class G6ConfirmationGate
{
    public sealed class Result
    {
        public required bool Passed { get; init; }
        public required IReadOnlyList<ValidationReport> Reports { get; init; }
        public required string Summary { get; init; }
    }

    public static Result Evaluate(
        IReadOnlyDictionary<string, float[]> scenarioFullLogits,
        ReadOnlySpan<float> fullReferenceLogits,
        int fullSampleCount,
        int outputWidth,
        TolerancePolicy frozenPolicy,
        string? referenceBinarySha256)
    {
        ArgumentNullException.ThrowIfNull(scenarioFullLogits);
        ArgumentNullException.ThrowIfNull(frozenPolicy);
        SamplePartitionSpec.ValidateCoversFull(fullSampleCount);

        if (!frozenPolicy.IsFrozen)
        {
            return new Result
            {
                Passed = false,
                Reports = Array.Empty<ValidationReport>(),
                Summary = "G6 blocked: tolerance policy is pending/not frozen."
            };
        }

        var reports = new List<ValidationReport>();
        foreach (var scenarioId in ExperimentScenarios.All)
        {
            if (!scenarioFullLogits.TryGetValue(scenarioId, out var logits))
            {
                reports.Add(MissingReport(scenarioId, frozenPolicy.PolicyId, referenceBinarySha256));
                continue;
            }

            reports.Add(CalibrationWorkflow.ConfirmScenarioPartition(
                scenarioId,
                logits,
                fullReferenceLogits,
                fullSampleCount,
                outputWidth,
                frozenPolicy,
                referenceBinarySha256));
        }

        var failures = reports
            .Where(r => !r.IsSummaryEligible)
            .Select(r => $"{r.ScenarioId}:{r.Status}")
            .ToList();

        var allEightPresent = ExperimentScenarios.All.All(id => reports.Any(r =>
            string.Equals(r.ScenarioId, id, StringComparison.Ordinal)));
        var passed = allEightPresent &&
                     reports.Count == ExperimentScenarios.All.Count &&
                     reports.All(r => r.IsSummaryEligible);

        return new Result
        {
            Passed = passed,
            Reports = reports,
            Summary = passed
                ? "G6 passed: all eight scenarios summary-eligible on confirmation partition."
                : $"G6 failed: {string.Join(", ", failures)}. Official timing (G8) is blocked."
        };
    }

    private static ValidationReport MissingReport(
        string scenarioId,
        string policyId,
        string? referenceBinarySha256) =>
        new()
        {
            Repetition = -1,
            ScenarioId = scenarioId,
            Status = ValidationStatus.Aborted,
            BufferCompleteness = BufferCompleteness.PartialOrFailed,
            ShapeOk = false,
            AllFinite = false,
            BitwiseEqual = false,
            NumericalPolicyApplied = false,
            MaxAbsDiff = 0,
            MaxRelDiff = 0,
            WorstAbsSampleIndex = -1,
            WorstAbsClassIndex = -1,
            FailingElementCount = 0,
            FailingSampleCount = 0,
            FirstFailingSampleIndices = Array.Empty<int>(),
            ArgmaxMismatchCount = 0,
            TolerancePolicyId = policyId,
            ReferenceBinarySha256 = referenceBinarySha256,
            Message = "Missing scenario logits for G6 confirmation; no silent exclusion."
        };
}
