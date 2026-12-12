using System.Text.Json;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Readiness snapshot for G8. Does not authorize the official campaign.
/// </summary>
public sealed class G8ReadinessReport
{
    public required string GeneratedUtc { get; init; }
    public required string RunId { get; init; }
    public required IReadOnlyDictionary<string, GateStatus> Gates { get; init; }
    public required bool OfficialCampaignAuthorized { get; init; }
    public required bool ReadyForOfficialCampaign { get; init; }
    public required IReadOnlyList<string> Blockers { get; init; }
    public required string Disclaimer { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
}

public sealed class GateStatus
{
    public required string GateId { get; init; }
    public required bool Passed { get; init; }
    public required string Detail { get; init; }
}
