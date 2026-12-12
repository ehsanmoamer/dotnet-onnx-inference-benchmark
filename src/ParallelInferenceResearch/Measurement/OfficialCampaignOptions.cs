namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Options for the official M7 runner. Official timed Execute remains disabled unless explicitly authorized.
/// </summary>
public sealed class OfficialCampaignOptions
{
    public required string ModelPath { get; init; }
    public required string DatasetPath { get; init; }
    public required string ReferenceDirectory { get; init; }
    public required string RawOutputDirectory { get; init; }
    public required string ValidationOutputDirectory { get; init; }
    public required string ManifestOutputDirectory { get; init; }
    public string? FrozenTolerancePolicyPath { get; init; }
    public string? GitHead { get; init; }
    public string? RunId { get; init; }

    /// <summary>Structural dry-run: no official timed Execute and no official performance rows.</summary>
    public bool DryRun { get; init; } = true;

    /// <summary>
    /// Must remain false unless a separate explicit G8 authorization is present.
    /// This task keeps official timing disabled.
    /// </summary>
    public bool AuthorizeOfficialTimedCampaign { get; init; }

    /// <summary>Optional operator notes recorded with environment diagnostics (RD-7).</summary>
    public string? OperatorNotes { get; init; }

    /// <summary>Test hook: fail Raw persistence after a usable elapsed would have been observed.</summary>
    public bool InjectRawPersistenceFailure { get; init; }

    /// <summary>Test hook: fail repetition manifest persistence before timing.</summary>
    public bool InjectManifestPersistenceFailure { get; init; }

    /// <summary>
    /// Optional test seam replacing <see cref="PilotEnvironmentGate.CaptureAndRequire"/>.
    /// Production/dry-run CLI leaves this null.
    /// </summary>
    public Func<PilotEnvironmentGate.EnvironmentSnapshot>? EnvironmentRequireOverride { get; init; }

    public long MaxValidationBufferPoolBytes { get; init; } = 256L * 1024 * 1024;
}
