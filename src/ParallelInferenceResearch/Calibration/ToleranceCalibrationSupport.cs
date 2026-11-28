using System.Globalization;
using System.Text;
using System.Text.Json;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// Infrastructure for pre-benchmark tolerance calibration.
/// Does not select final atol/rtol and must not be used to fit official benchmark results.
/// </summary>
public static class ToleranceCalibrationSupport
{
    public sealed class RepeatabilityObservation
    {
        public required double MaxAbsDiff { get; init; }
        public required double MaxRelDiff { get; init; }
        public required bool BitwiseEqual { get; init; }
        public required int ArgmaxMismatchCount { get; init; }
    }

    public sealed class PerturbationCase
    {
        public required string Name { get; init; }
        public required float[] Perturbed { get; init; }
        public required bool ExpectNumericalPass { get; init; }
        public required bool ExpectStructuralFail { get; init; }
    }

    public static RepeatabilityObservation ObserveAgainstReference(
        float[] candidate,
        ReadOnlySpan<float> reference,
        int sampleCount,
        int outputWidth)
    {
        // Use a permissive frozen policy only for measuring differences in calibration tooling tests;
        // official policy remains pending until approved.
        var probePolicy = TolerancePolicy.CreateFrozen("calibration-probe-only", atol: 0, rtol: 0);
        var report = OutputComparer.Compare(
            repetition: -1,
            scenarioId: "B1-REPEAT",
            actual: candidate,
            completeness: BufferCompleteness.Complete,
            reference: reference,
            sampleCount: sampleCount,
            outputWidth: outputWidth,
            policy: probePolicy,
            referenceBinarySha256: null);

        return new RepeatabilityObservation
        {
            MaxAbsDiff = report.MaxAbsDiff,
            MaxRelDiff = report.MaxRelDiff,
            BitwiseEqual = report.BitwiseEqual,
            ArgmaxMismatchCount = report.ArgmaxMismatchCount
        };
    }

    public static IReadOnlyList<PerturbationCase> BuildControlledPerturbations(float[] reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (reference.Length == 0)
        {
            throw new ArgumentException("Reference must be non-empty.", nameof(reference));
        }

        var identical = (float[])reference.Clone();
        var absPerturb = (float[])reference.Clone();
        absPerturb[0] = reference[0] + 1e-3f;

        var nanPerturb = (float[])reference.Clone();
        nanPerturb[^1] = float.NaN;

        var infPerturb = (float[])reference.Clone();
        infPerturb[^1] = float.PositiveInfinity;

        return
        [
            new PerturbationCase
            {
                Name = "identical",
                Perturbed = identical,
                ExpectNumericalPass = true,
                ExpectStructuralFail = false
            },
            new PerturbationCase
            {
                Name = "absolute-perturbation",
                Perturbed = absPerturb,
                ExpectNumericalPass = false,
                ExpectStructuralFail = false
            },
            new PerturbationCase
            {
                Name = "nan-injected",
                Perturbed = nanPerturb,
                ExpectNumericalPass = false,
                ExpectStructuralFail = true
            },
            new PerturbationCase
            {
                Name = "infinity-injected",
                Perturbed = infPerturb,
                ExpectNumericalPass = false,
                ExpectStructuralFail = true
            }
        ];
    }

    public static string FormatPendingFreezeRecord(
        RepeatabilityObservation? observation,
        string evidenceNotes)
    {
        var payload = new Dictionary<string, object?>
        {
            ["status"] = "pending-calibration",
            ["policyId"] = TolerancePolicy.PendingPolicyId,
            ["atol"] = null,
            ["rtol"] = null,
            ["frozen"] = false,
            ["hardwareNote"] = "Calibration must use the same hardware, .NET, and ONNX Runtime as official runs.",
            ["evidenceNotes"] = evidenceNotes,
            ["repeatability"] = observation is null
                ? null
                : new Dictionary<string, object?>
                {
                    ["maxAbsDiff"] = observation.MaxAbsDiff,
                    ["maxRelDiff"] = observation.MaxRelDiff,
                    ["bitwiseEqual"] = observation.BitwiseEqual,
                    ["argmaxMismatchCount"] = observation.ArgmaxMismatchCount
                }
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    public static string FormatFrozenRecord(string policyId, double atol, double rtol, string evidenceNotes)
    {
        var policy = TolerancePolicy.CreateFrozen(policyId, atol, rtol);
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"status\": \"frozen\",");
        sb.AppendLine($"  \"policyId\": \"{policy.PolicyId}\",");
        sb.AppendLine($"  \"atol\": {atol.ToString("G17", CultureInfo.InvariantCulture)},");
        sb.AppendLine($"  \"rtol\": {rtol.ToString("G17", CultureInfo.InvariantCulture)},");
        sb.AppendLine("  \"frozen\": true,");
        sb.AppendLine($"  \"evidenceNotes\": {JsonSerializer.Serialize(evidenceNotes)}");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
