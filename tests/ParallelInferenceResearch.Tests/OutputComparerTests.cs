using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class OutputComparerTests
{
    [Fact]
    public void Rejects_partial_or_failed_buffers_even_when_values_are_finite()
    {
        var reference = Enumerable.Repeat(1f, 20).ToArray();
        var actual = Enumerable.Repeat(1f, 20).ToArray();
        var policy = TolerancePolicy.CreateFrozen("test", 0, 0);

        var report = OutputComparer.Compare(
            0, "S1", actual, BufferCompleteness.PartialOrFailed, reference, sampleCount: 2, outputWidth: 10,
            policy, "abc");

        Assert.Equal(ValidationStatus.InvalidStructural, report.Status);
        Assert.False(report.IsSummaryEligible);
    }

    [Fact]
    public void Detects_nan_and_infinity()
    {
        var reference = Enumerable.Repeat(1f, 8).ToArray();
        var nan = (float[])reference.Clone();
        nan[0] = float.NaN;
        var inf = (float[])reference.Clone();
        inf[1] = float.PositiveInfinity;
        var policy = TolerancePolicy.CreateFrozen("test", 1e-5, 1e-5);

        Assert.Equal(
            ValidationStatus.InvalidStructural,
            OutputComparer.Compare(0, "S1", nan, BufferCompleteness.Complete, reference, 2, 4, policy, null).Status);
        Assert.Equal(
            ValidationStatus.InvalidStructural,
            OutputComparer.Compare(0, "S1", inf, BufferCompleteness.Complete, reference, 2, 4, policy, null).Status);
    }

    [Fact]
    public void Applies_common_tolerance_formula_at_boundary()
    {
        var reference = new float[] { 10f, -2f };
        var within = new float[] { 10.05f, -2f }; // |0.05| <= 0.1 + 0*|10|
        var outside = new float[] { 10.2f, -2f };
        var policy = TolerancePolicy.CreateFrozen("test", atol: 0.1, rtol: 0);

        Assert.True(
            OutputComparer.Compare(0, "B1", within, BufferCompleteness.Complete, reference, 1, 2, policy, null)
                .IsSummaryEligible);
        Assert.Equal(
            ValidationStatus.InvalidNumerical,
            OutputComparer.Compare(0, "B1", outside, BufferCompleteness.Complete, reference, 1, 2, policy, null).Status);
    }

    [Fact]
    public void Pending_policy_does_not_accept_numerically()
    {
        var reference = new float[] { 1f, 2f };
        var actual = new float[] { 1f, 2f };
        var report = OutputComparer.Compare(
            0, "B1", actual, BufferCompleteness.Complete, reference, 1, 2, TolerancePolicy.Pending, null);

        Assert.Equal(ValidationStatus.PendingCalibration, report.Status);
        Assert.NotEqual(ValidationStatus.InvalidStructural, report.Status);
        Assert.True(report.ShapeOk);
        Assert.True(report.AllFinite);
        Assert.False(report.NumericalPolicyApplied);
        Assert.False(report.IsSummaryEligible);
        Assert.Contains("pending", report.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Pending_policy_still_reports_structural_failures_as_structural()
    {
        var reference = new float[] { 1f, 2f };
        var actual = new float[] { float.NaN, 2f };
        var report = OutputComparer.Compare(
            0, "B1", actual, BufferCompleteness.Complete, reference, 1, 2, TolerancePolicy.Pending, null);

        Assert.Equal(ValidationStatus.InvalidStructural, report.Status);
        Assert.False(report.IsSummaryEligible);
    }

    [Fact]
    public void Relative_tolerance_gates_nonzero_reference()
    {
        // |x - 100| <= 0 + 0.01 * 100 = 1
        var reference = new float[] { 100f };
        var policy = TolerancePolicy.CreateFrozen("rtol-only", atol: 0, rtol: 0.01);
        var within = new float[] { 100.99f };
        var outside = new float[] { 101.01f };

        Assert.True(
            OutputComparer.Compare(0, "B1", within, BufferCompleteness.Complete, reference, 1, 1, policy, null)
                .IsSummaryEligible);
        Assert.Equal(
            ValidationStatus.InvalidNumerical,
            OutputComparer.Compare(0, "B1", outside, BufferCompleteness.Complete, reference, 1, 1, policy, null).Status);
    }

    [Fact]
    public void Combined_atol_rtol_boundary_accepts_equality_rejects_above()
    {
        // limit = 1 + 0.01 * |100| = 2; abs > limit fails, abs == limit passes
        var reference = new float[] { 100f };
        var policy = TolerancePolicy.CreateFrozen("combined", atol: 1.0, rtol: 0.01);
        var atBoundary = new float[] { 102f };
        var aboveBoundary = new float[] { 103f };

        var pass = OutputComparer.Compare(
            0, "B1", atBoundary, BufferCompleteness.Complete, reference, 1, 1, policy, null);
        var fail = OutputComparer.Compare(
            0, "B1", aboveBoundary, BufferCompleteness.Complete, reference, 1, 1, policy, null);

        Assert.True(pass.IsSummaryEligible);
        Assert.Equal(2.0, pass.MaxAbsDiff);
        Assert.Equal(ValidationStatus.InvalidNumerical, fail.Status);
        Assert.False(fail.IsSummaryEligible);
    }

    [Fact]
    public void Near_zero_reference_uses_atol_only_for_limit()
    {
        // |r| = 0 → limit = atol + rtol * 0 = atol; large rtol must not widen the band.
        // Use (double)float atol so the boundary matches IEEE float representation.
        var reference = new float[] { 0f };
        var atol = (double)0.001f;
        var policy = TolerancePolicy.CreateFrozen("near-zero", atol: atol, rtol: 1.0);
        var within = new float[] { 0.001f };
        var outside = new float[] { 0.002f };

        Assert.True(
            OutputComparer.Compare(0, "B1", within, BufferCompleteness.Complete, reference, 1, 1, policy, null)
                .IsSummaryEligible);
        Assert.Equal(
            ValidationStatus.InvalidNumerical,
            OutputComparer.Compare(0, "B1", outside, BufferCompleteness.Complete, reference, 1, 1, policy, null).Status);
    }

    [Fact]
    public void Combined_atol_and_rtol_both_contribute_to_limit()
    {
        // limit = 1 + 0.01 * |100| = 2
        var reference = new float[] { 100f };
        var policy = TolerancePolicy.CreateFrozen("both-terms", atol: 1.0, rtol: 0.01);
        var within = new float[] { 101.5f };
        var outside = new float[] { 103f };
        var atolOnlyWouldFail = TolerancePolicy.CreateFrozen("atol-only", atol: 1.0, rtol: 0);

        Assert.True(
            OutputComparer.Compare(0, "B1", within, BufferCompleteness.Complete, reference, 1, 1, policy, null)
                .IsSummaryEligible);
        Assert.Equal(
            ValidationStatus.InvalidNumerical,
            OutputComparer.Compare(0, "B1", outside, BufferCompleteness.Complete, reference, 1, 1, policy, null).Status);
        // Same delta 1.5 fails under atol-only, proving rtol contributed under the combined policy.
        Assert.Equal(
            ValidationStatus.InvalidNumerical,
            OutputComparer.Compare(0, "B1", within, BufferCompleteness.Complete, reference, 1, 1, atolOnlyWouldFail, null)
                .Status);
    }

    [Fact]
    public void Bitwise_and_argmax_are_diagnostic_only()
    {
        var reference = new float[] { 0.9f, 0.1f, 0.2f, 0.8f };
        var actual = new float[] { 0.91f, 0.1f, 0.2f, 0.79f }; // same argmax per sample under loose tol
        var policy = TolerancePolicy.CreateFrozen("test", atol: 0.05, rtol: 0);

        var report = OutputComparer.Compare(
            0, "C2", actual, BufferCompleteness.Complete, reference, sampleCount: 2, outputWidth: 2, policy, null);

        Assert.True(report.IsSummaryEligible);
        Assert.False(report.BitwiseEqual);
        Assert.Equal(ValidationStatus.ValidWithDiagnosticNote, report.Status);
    }

    [Fact]
    public void Controlled_perturbations_match_expectations()
    {
        var reference = Enumerable.Range(0, 16).Select(i => (float)i).ToArray();
        var policy = TolerancePolicy.CreateFrozen("test", atol: 1e-6, rtol: 0);
        foreach (var c in Calibration.ToleranceCalibrationSupport.BuildControlledPerturbations(reference))
        {
            var report = OutputComparer.Compare(
                0, "B1", c.Perturbed, BufferCompleteness.Complete, reference, 2, 8, policy, null);
            if (c.ExpectStructuralFail)
            {
                Assert.Equal(ValidationStatus.InvalidStructural, report.Status);
            }
            else if (c.ExpectNumericalPass)
            {
                Assert.True(report.IsSummaryEligible);
            }
            else
            {
                Assert.Equal(ValidationStatus.InvalidNumerical, report.Status);
            }
        }
    }
}
