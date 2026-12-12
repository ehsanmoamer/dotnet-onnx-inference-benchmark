using System.Text.Json;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Persistence;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// RD-1/RD-2 calibration and confirmation infrastructure.
/// Does not silently freeze tolerances. Observation execution requires separate authorization.
/// </summary>
public static class CalibrationWorkflow
{
    public const string EvidenceSchemaVersion = "1.0";

    public sealed class PartitionObservationRequest
    {
        public required string ScenarioId { get; init; }
        public required float[] FullCandidateLogits { get; init; }
        public required ReadOnlyMemory<float> FullReferenceLogits { get; init; }
        public required int FullSampleCount { get; init; }
        public required int OutputWidth { get; init; }
        public required bool IsCalibrationPartition { get; init; }
        public required string DatasetSha256 { get; init; }
        public required string ReferenceBinarySha256 { get; init; }
        public required ApprovedSessionConfigurationSnapshot SessionSnapshot { get; init; }
        public required IReadOnlyList<(string CandidateId, double Atol, double Rtol)> Candidates { get; init; }
    }

    public static CalibrationObservationReport ObservePartition(PartitionObservationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        SamplePartitionSpec.ValidateCoversFull(request.FullSampleCount);

        var start = request.IsCalibrationPartition
            ? SamplePartitionSpec.CalibrationStartInclusive
            : SamplePartitionSpec.ConfirmationStartInclusive;
        var count = request.IsCalibrationPartition
            ? SamplePartitionSpec.CalibrationCount
            : SamplePartitionSpec.ConfirmationCount;
        var partitionId = request.IsCalibrationPartition
            ? SamplePartitionSpec.CalibrationPartitionId
            : SamplePartitionSpec.ConfirmationPartitionId;

        var candidateSlice = LogitPartition.Extract(
            request.FullCandidateLogits,
            request.FullSampleCount,
            request.OutputWidth,
            start,
            count);
        var referenceSlice = LogitPartition.Extract(
            request.FullReferenceLogits.Span,
            request.FullSampleCount,
            request.OutputWidth,
            start,
            count);

        return CalibrationCandidateEvaluator.EvaluatePartition(
            request.ScenarioId,
            candidateSlice,
            referenceSlice,
            count,
            request.OutputWidth,
            start,
            partitionId,
            request.DatasetSha256,
            request.ReferenceBinarySha256,
            request.SessionSnapshot.ApprovedConfigurationText,
            request.SessionSnapshot.OnnxRuntimeVersion,
            request.SessionSnapshot.DotnetRuntimeVersion,
            request.Candidates);
    }

    /// <summary>
    /// Persist an immutable observation evidence document. Does not write a frozen policy.
    /// </summary>
    public static string PersistObservationEvidence(
        string directory,
        string runLabel,
        IReadOnlyList<CalibrationObservationReport> reports,
        string datasetSha256,
        string referenceBinarySha256,
        string notes)
    {
        Directory.CreateDirectory(directory);
        var payload = new
        {
            schemaVersion = EvidenceSchemaVersion,
            status = "observation-evidence",
            procedureId = SamplePartitionSpec.ProcedureId,
            generatedUtc = DateTime.UtcNow.ToString("O"),
            datasetSha256,
            referenceBinarySha256,
            notes,
            reports
        };
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        var path = Path.Combine(directory, $"calibration-evidence-{runLabel}.json");
        AtomicArtifactWriter.WriteTextAtomic(path, json);
        return path;
    }

    /// <summary>
    /// G6 confirmation helper: compare a scenario partition under a frozen policy (outside timed Execute).
    /// </summary>
    public static ValidationReport ConfirmScenarioPartition(
        string scenarioId,
        float[] fullCandidateLogits,
        ReadOnlySpan<float> fullReferenceLogits,
        int fullSampleCount,
        int outputWidth,
        TolerancePolicy frozenPolicy,
        string? referenceBinarySha256)
    {
        SamplePartitionSpec.ValidateCoversFull(fullSampleCount);
        if (!frozenPolicy.IsFrozen)
        {
            throw new InvalidOperationException("Confirmation requires a frozen tolerance policy.");
        }

        var candidate = LogitPartition.Extract(
            fullCandidateLogits,
            fullSampleCount,
            outputWidth,
            SamplePartitionSpec.ConfirmationStartInclusive,
            SamplePartitionSpec.ConfirmationCount);
        var reference = LogitPartition.Extract(
            fullReferenceLogits,
            fullSampleCount,
            outputWidth,
            SamplePartitionSpec.ConfirmationStartInclusive,
            SamplePartitionSpec.ConfirmationCount);

        return OutputComparer.Compare(
            repetition: -1,
            scenarioId: scenarioId,
            actual: candidate,
            completeness: BufferCompleteness.Complete,
            reference: reference,
            sampleCount: SamplePartitionSpec.ConfirmationCount,
            outputWidth: outputWidth,
            policy: frozenPolicy,
            referenceBinarySha256: referenceBinarySha256);
    }
}
