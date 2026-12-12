using System.Text.Json;
using System.Text.Json.Serialization;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Persistence;

/// <summary>
/// Separate append-only deferred validation artifact linked by runId + repetition + scenarioId.
/// </summary>
public sealed class DeferredValidationRecord
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public required string RunId { get; init; }
    public required int Repetition { get; init; }
    public required string ScenarioId { get; init; }
    public required string ValidationStatus { get; init; }
    public required bool IsSummaryEligible { get; init; }
    public required string PolicyId { get; init; }
    public required string? ReferenceBinarySha256 { get; init; }
    public required double MaxAbsDiff { get; init; }
    public required double MaxRelDiff { get; init; }
    public required string? Detail { get; init; }
    public string RecordKind { get; init; } = "deferred-validation";

    public static DeferredValidationRecord FromReport(string runId, ValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new DeferredValidationRecord
        {
            RunId = runId,
            Repetition = report.Repetition,
            ScenarioId = report.ScenarioId,
            ValidationStatus = report.Status.ToString(),
            IsSummaryEligible = report.IsSummaryEligible,
            PolicyId = report.TolerancePolicyId,
            ReferenceBinarySha256 = report.ReferenceBinarySha256,
            MaxAbsDiff = report.MaxAbsDiff,
            MaxRelDiff = report.MaxRelDiff,
            Detail = report.Message
        };
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public string PersistAtomic(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(
            directory,
            $"validation-{RunId}-r{Repetition}-{ScenarioId}-{Guid.NewGuid():N}.json");
        AtomicArtifactWriter.WriteTextAtomic(path, ToJson());
        return path;
    }
}
