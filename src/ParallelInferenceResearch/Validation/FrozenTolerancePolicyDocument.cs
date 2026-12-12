using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParallelInferenceResearch.Persistence;

namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Durable frozen tolerance policy artifact (RD-2 / RD-9).
/// G4 passes only when an approved numeric policy file is loaded and verified — not merely because tooling exists.
/// </summary>
public sealed class FrozenTolerancePolicyDocument
{
    public const string SchemaVersion = "1.0";
    public const string Formula = "|x - r| <= atol + rtol * |r|";
    public const string FormulaVersion = "protocol-raw-score-v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public required string Status { get; init; }
    public required string PolicyId { get; init; }
    public required double Atol { get; init; }
    public required double Rtol { get; init; }
    public required bool Frozen { get; init; }
    public required string FormulaText { get; init; }
    public required string FormulaVersionId { get; init; }
    public required string DatasetSha256 { get; init; }
    public required string B1ReferenceSha256 { get; init; }
    public required string CalibrationProcedureId { get; init; }
    public required string ApprovalEvidence { get; init; }
    public string? ApprovedBy { get; init; }
    public string? ApprovedUtc { get; init; }
    public string Schema { get; init; } = SchemaVersion;

    public TolerancePolicy ToPolicy()
    {
        if (!Frozen ||
            !string.Equals(Status, "frozen", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(PolicyId) ||
            string.Equals(PolicyId, TolerancePolicy.PendingPolicyId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Tolerance policy document is not an approved frozen policy. G4 remains blocked.");
        }

        if (string.IsNullOrWhiteSpace(ApprovalEvidence))
        {
            throw new InvalidOperationException(
                "Frozen policy requires explicit approval evidence. Do not claim researcher approval without it.");
        }

        if (!string.Equals(FormulaText, Formula, StringComparison.Ordinal) ||
            !string.Equals(FormulaVersionId, FormulaVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Frozen policy formula/version does not match the approved protocol formula.");
        }

        return TolerancePolicy.CreateFrozen(PolicyId, Atol, Rtol);
    }

    public static FrozenTolerancePolicyDocument CreateApproved(
        string policyId,
        double atol,
        double rtol,
        string datasetSha256,
        string b1ReferenceSha256,
        string calibrationProcedureId,
        string approvalEvidence,
        string? approvedBy = null,
        string? approvedUtc = null)
    {
        _ = TolerancePolicy.CreateFrozen(policyId, atol, rtol);
        if (string.IsNullOrWhiteSpace(approvalEvidence))
        {
            throw new ArgumentException("Approval evidence is required.", nameof(approvalEvidence));
        }

        return new FrozenTolerancePolicyDocument
        {
            Status = "frozen",
            PolicyId = policyId,
            Atol = atol,
            Rtol = rtol,
            Frozen = true,
            FormulaText = Formula,
            FormulaVersionId = FormulaVersion,
            DatasetSha256 = datasetSha256,
            B1ReferenceSha256 = b1ReferenceSha256,
            CalibrationProcedureId = calibrationProcedureId,
            ApprovalEvidence = approvalEvidence,
            ApprovedBy = approvedBy,
            ApprovedUtc = approvedUtc ?? DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            Schema = SchemaVersion
        };
    }

    public static FrozenTolerancePolicyDocument LoadVerified(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Frozen tolerance policy file not found.", path);
        }

        var json = File.ReadAllText(path);
        var doc = JsonSerializer.Deserialize<FrozenTolerancePolicyDocument>(json, JsonOptions)
                  ?? throw new InvalidOperationException("Failed to deserialize frozen tolerance policy.");
        _ = doc.ToPolicy();
        return doc;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public void WriteAtomic(string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        AtomicArtifactWriter.WriteTextAtomic(path, ToJson());
    }
}
