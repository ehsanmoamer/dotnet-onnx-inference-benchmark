using ParallelInferenceResearch.Calibration;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public sealed class CalibrationAndG6Tests
{
    [Fact]
    public void SamplePartition_CoversExactly480()
    {
        Assert.Equal(480, SamplePartitionSpec.FullSampleCount);
        Assert.Equal(96, SamplePartitionSpec.CalibrationCount);
        Assert.Equal(384, SamplePartitionSpec.ConfirmationCount);
        Assert.Equal(0, SamplePartitionSpec.CalibrationStartInclusive);
        Assert.Equal(96, SamplePartitionSpec.ConfirmationStartInclusive);
    }

    [Fact]
    public void CandidateEvaluator_ReportsWithoutFreezing()
    {
        const int samples = 4;
        const int width = 3;
        var reference = new float[samples * width];
        var candidate = new float[samples * width];
        for (var i = 0; i < reference.Length; i++)
        {
            reference[i] = i + 1;
            candidate[i] = reference[i];
        }

        candidate[0] += 0.5f;

        var report = CalibrationCandidateEvaluator.EvaluatePartition(
            "S1",
            candidate,
            reference,
            samples,
            width,
            startSampleInclusive: 0,
            partitionId: SamplePartitionSpec.CalibrationPartitionId,
            datasetSha256: "abc",
            referenceBinarySha256: "def",
            sessionConfiguration: "cfg",
            onnxRuntimeVersion: "ort",
            dotnetRuntimeVersion: "net",
            candidates:
            [
                ("tight", 0.0, 0.0),
                ("loose", 1.0, 0.0)
            ]);

        Assert.Equal(0.5, report.MaxAbsDiff, precision: 5);
        Assert.Equal(2, report.CandidateEvaluations.Count);
        Assert.False(report.CandidateEvaluations[0].WouldPass);
        Assert.True(report.CandidateEvaluations[1].WouldPass);
    }

    [Fact]
    public void Rd3_RelativeUndefinedWhenReferenceZero_DoesNotChangeFormula()
    {
        var reference = new float[] { 0f, 2f };
        var candidate = new float[] { 0f, 2f };
        var report = CalibrationCandidateEvaluator.EvaluatePartition(
            "B1",
            candidate,
            reference,
            partitionSampleCount: 1,
            outputWidth: 2,
            startSampleInclusive: 0,
            partitionId: "t",
            datasetSha256: "a",
            referenceBinarySha256: "b",
            sessionConfiguration: "c",
            onnxRuntimeVersion: "d",
            dotnetRuntimeVersion: "e",
            candidates: [("zero-ok", 0.0, 0.0)]);

        Assert.True(report.RelDiffUndefinedCount >= 1);
        Assert.True(report.CandidateEvaluations[0].WouldPass);
    }

    [Fact]
    public void FrozenPolicyDocument_RequiresApprovalEvidence()
    {
        Assert.Throws<ArgumentException>(() =>
            FrozenTolerancePolicyDocument.CreateApproved(
                "policy-x",
                1e-5,
                1e-5,
                FrozenDatasetIdentity.NormativeSha256,
                "b1sha",
                SamplePartitionSpec.ProcedureId,
                approvalEvidence: " "));
    }

    [Fact]
    public void FrozenPolicyDocument_RoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "m7-policy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var doc = FrozenTolerancePolicyDocument.CreateApproved(
                "policy-test",
                1e-4,
                1e-4,
                FrozenDatasetIdentity.NormativeSha256,
                "b1sha",
                SamplePartitionSpec.ProcedureId,
                approvalEvidence: "unit-test-only-not-researcher-approval");
            var path = Path.Combine(dir, "policy.json");
            doc.WriteAtomic(path);
            var loaded = FrozenTolerancePolicyDocument.LoadVerified(path);
            var policy = loaded.ToPolicy();
            Assert.True(policy.IsFrozen);
            Assert.Equal("policy-test", policy.PolicyId);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void G6_FailsWhenScenarioMissing_NoSilentExclusion()
    {
        const int n = 480;
        const int width = 2;
        var reference = new float[n * width];
        var logits = new Dictionary<string, float[]>(StringComparer.Ordinal);
        foreach (var id in ExperimentScenarios.All.Take(7))
        {
            logits[id] = (float[])reference.Clone();
        }

        var policy = TolerancePolicy.CreateFrozen("g6-test", 0, 0);
        var result = G6ConfirmationGate.Evaluate(logits, reference, n, width, policy, "ref");
        Assert.False(result.Passed);
        Assert.Contains("G6 failed", result.Summary, StringComparison.Ordinal);
        Assert.Equal(8, result.Reports.Count);
    }

    [Fact]
    public void G6_PassesWhenAllEightConfirm()
    {
        const int n = 480;
        const int width = 2;
        var reference = new float[n * width];
        for (var i = 0; i < reference.Length; i++)
        {
            reference[i] = i * 0.001f;
        }

        var logits = ExperimentScenarios.All.ToDictionary(
            id => id,
            _ => (float[])reference.Clone(),
            StringComparer.Ordinal);
        var policy = TolerancePolicy.CreateFrozen("g6-pass", 0, 0);
        var result = G6ConfirmationGate.Evaluate(logits, reference, n, width, policy, "ref");
        Assert.True(result.Passed);
    }

    [Fact]
    public void PendingPolicy_BlocksG6()
    {
        const int n = 480;
        const int width = 1;
        var reference = new float[n];
        var logits = ExperimentScenarios.All.ToDictionary(id => id, _ => (float[])reference.Clone());
        var result = G6ConfirmationGate.Evaluate(logits, reference, n, width, TolerancePolicy.Pending, null);
        Assert.False(result.Passed);
        Assert.Contains("pending", result.Summary, StringComparison.OrdinalIgnoreCase);
    }
}
