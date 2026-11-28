namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Correctness outcome for one (repetition, scenario) observation.
/// </summary>
public enum ValidationStatus
{
    /// <summary>Structural and numerical acceptance checks passed.</summary>
    Valid = 0,

    /// <summary>
    /// Structural and numerical checks passed; bitwise and/or Top-1 diagnostics differ.
    /// Remains eligible for Performance / Throughput / Speedup summaries.
    /// </summary>
    ValidWithDiagnosticNote = 1,

    /// <summary>Incomplete buffer, shape/length failure, or non-finite values.</summary>
    InvalidStructural = 2,

    /// <summary>Failed the common |x-r| &lt;= atol + rtol*|r| policy.</summary>
    InvalidNumerical = 3,

    /// <summary>Study aborted; observation must not enter valid summaries.</summary>
    Aborted = 4,

    /// <summary>
    /// Buffer is structurally sound, but numerical acceptance was not evaluated because
    /// <see cref="TolerancePolicy"/> is still pending calibration. Not summary-eligible.
    /// </summary>
    PendingCalibration = 5
}

/// <summary>
/// Completeness of an official output buffer independent of float contents.
/// </summary>
public enum BufferCompleteness
{
    /// <summary>Allocated and NaN-pre-touched; Execute has not completed successfully.</summary>
    Unused = 0,

    /// <summary>Execute finished and copied the full N×outputWidth logits.</summary>
    Complete = 1,

    /// <summary>Execute failed after zero or more partial writes; never acceptable.</summary>
    PartialOrFailed = 2
}
