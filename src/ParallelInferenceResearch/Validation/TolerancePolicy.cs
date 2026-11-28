namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Common numerical acceptance policy for all eight scenarios:
/// |x - r| &lt;= Atol + Rtol * |r|.
/// Values remain unset until calibration is performed and approved.
/// </summary>
public sealed class TolerancePolicy
{
    public const string PendingPolicyId = "pending-calibration";

    private TolerancePolicy(string policyId, double? atol, double? rtol, bool isFrozen)
    {
        PolicyId = policyId;
        Atol = atol;
        Rtol = rtol;
        IsFrozen = isFrozen;
    }

    public string PolicyId { get; }
    public double? Atol { get; }
    public double? Rtol { get; }
    public bool IsFrozen { get; }

    /// <summary>Default: no approved atol/rtol. Numerical acceptance must not run.</summary>
    public static TolerancePolicy Pending { get; } = new(PendingPolicyId, null, null, isFrozen: false);

    public static TolerancePolicy CreateFrozen(string policyId, double atol, double rtol)
    {
        if (string.IsNullOrWhiteSpace(policyId))
        {
            throw new ArgumentException("Policy id is required.", nameof(policyId));
        }

        if (atol < 0 || rtol < 0 || double.IsNaN(atol) || double.IsNaN(rtol) ||
            double.IsInfinity(atol) || double.IsInfinity(rtol))
        {
            throw new ArgumentOutOfRangeException(nameof(atol), "Atol and rtol must be finite and non-negative.");
        }

        return new TolerancePolicy(policyId, atol, rtol, isFrozen: true);
    }

    public bool TryGetThresholds(out double atol, out double rtol)
    {
        if (IsFrozen && Atol is { } a && Rtol is { } r)
        {
            atol = a;
            rtol = r;
            return true;
        }

        atol = 0;
        rtol = 0;
        return false;
    }
}
