using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParallelInferenceResearch.Persistence;

/// <summary>
/// Immutable official Raw timing archive. Requires a usable elapsedMs; never invents timing values.
/// Does not include deferred validation status.
/// </summary>
public sealed class OfficialRawTimingRecord
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public required string RunId { get; init; }
    public required string? GitHead { get; init; }
    public required int Repetition { get; init; }
    public required string ScenarioId { get; init; }
    public required int ScenarioOrderSeed { get; init; }
    public required string ManifestId { get; init; }
    public required string ManifestContentSha256 { get; init; }
    public required double ElapsedMs { get; init; }
    public required string ExecutionOutcome { get; init; }
    public required string BufferCompleteness { get; init; }
    public required string DatasetSha256 { get; init; }
    public required string ModelSha256 { get; init; }
    public required string OrtVersion { get; init; }
    public required string DotnetVersion { get; init; }
    public required string SessionConfiguration { get; init; }
    public required bool IsOfficial { get; init; }
    public string RecordKind { get; init; } = "raw-timing";

    public static OfficialRawTimingRecord Create(
        string runId,
        string? gitHead,
        int repetition,
        string scenarioId,
        RepetitionManifest manifest,
        double elapsedMs,
        string executionOutcome,
        string bufferCompleteness,
        string datasetSha256,
        string modelSha256,
        string ortVersion,
        string dotnetVersion,
        string sessionConfiguration)
    {
        if (double.IsNaN(elapsedMs) || double.IsInfinity(elapsedMs) || elapsedMs < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedMs),
                "Raw timing records require a usable non-negative finite elapsedMs.");
        }

        if (!string.Equals(manifest.RunId, runId, StringComparison.Ordinal) ||
            manifest.Repetition != repetition)
        {
            throw new InvalidOperationException("Raw record manifest reference does not match run/repetition.");
        }

        return new OfficialRawTimingRecord
        {
            RunId = runId,
            GitHead = gitHead,
            Repetition = repetition,
            ScenarioId = scenarioId,
            ScenarioOrderSeed = manifest.ScenarioOrderSeed,
            ManifestId = manifest.ManifestId,
            ManifestContentSha256 = manifest.ContentSha256,
            ElapsedMs = elapsedMs,
            ExecutionOutcome = executionOutcome,
            BufferCompleteness = bufferCompleteness,
            DatasetSha256 = datasetSha256,
            ModelSha256 = modelSha256,
            OrtVersion = ortVersion,
            DotnetVersion = dotnetVersion,
            SessionConfiguration = sessionConfiguration,
            IsOfficial = true
        };
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public string PersistAtomic(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(
            directory,
            $"raw-{RunId}-r{Repetition}-{ScenarioId}-{Guid.NewGuid():N}.json");
        AtomicArtifactWriter.WriteTextAtomic(path, ToJson());
        return path;
    }
}
