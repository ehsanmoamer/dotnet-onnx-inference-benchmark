using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParallelInferenceResearch.Persistence;

/// <summary>
/// Per-repetition scenario-order provenance. Must be durably persisted before the first timed scenario.
/// Seed formula remains <c>20261127 + repetition</c>.
/// </summary>
public sealed class RepetitionManifest
{
    public const string ShuffleAlgorithm = "FisherYates-SystemRandom";
    public const string PrngIdentity = "System.Random(seed)";
    public const int OfficialScenarioOrderBaseSeed = 20261127;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public required string ManifestId { get; init; }
    public required string RunId { get; init; }
    public required int Repetition { get; init; }
    public required int ScenarioOrderSeed { get; init; }
    public required string ShuffleAlgorithmName { get; init; }
    public required string PrngImplementation { get; init; }
    public required IReadOnlyList<string> OrderedScenarioIds { get; init; }
    public required string ContentSha256 { get; init; }
    public required string GeneratedUtc { get; init; }

    public static int SeedForRepetition(int repetition) => OfficialScenarioOrderBaseSeed + repetition;

    public static RepetitionManifest Create(string runId, int repetition, IReadOnlyList<string> scenarioIds)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(scenarioIds);
        if (scenarioIds.Count == 0)
        {
            throw new ArgumentException("Scenario list must be non-empty.", nameof(scenarioIds));
        }

        var seed = SeedForRepetition(repetition);
        var ordered = Shuffle(scenarioIds, seed);
        var generatedUtc = DateTime.UtcNow.ToString("O");
        var manifestId = $"{runId}-rep{repetition}";
        var contentSha = ComputeContentSha(
            manifestId,
            runId,
            repetition,
            seed,
            ShuffleAlgorithm,
            PrngIdentity,
            ordered,
            generatedUtc);

        return new RepetitionManifest
        {
            ManifestId = manifestId,
            RunId = runId,
            Repetition = repetition,
            ScenarioOrderSeed = seed,
            ShuffleAlgorithmName = ShuffleAlgorithm,
            PrngImplementation = PrngIdentity,
            OrderedScenarioIds = ordered,
            ContentSha256 = contentSha,
            GeneratedUtc = generatedUtc
        };
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public string PersistAtomic(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"repetition-manifest-{RunId}-r{Repetition}.json");
        AtomicArtifactWriter.WriteTextAtomic(path, ToJson());
        return path;
    }

    public static RepetitionManifest Load(string path)
    {
        var json = File.ReadAllText(path);
        var manifest = JsonSerializer.Deserialize<RepetitionManifest>(json, JsonOptions)
                       ?? throw new InvalidOperationException("Failed to deserialize repetition manifest.");

        var recomputed = ComputeContentSha(
            manifest.ManifestId,
            manifest.RunId,
            manifest.Repetition,
            manifest.ScenarioOrderSeed,
            manifest.ShuffleAlgorithmName,
            manifest.PrngImplementation,
            manifest.OrderedScenarioIds,
            manifest.GeneratedUtc);

        if (!string.Equals(recomputed, manifest.ContentSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Repetition manifest contentSha256 mismatch.");
        }

        return manifest;
    }

    private static string ComputeContentSha(
        string manifestId,
        string runId,
        int repetition,
        int scenarioOrderSeed,
        string shuffleAlgorithmName,
        string prngImplementation,
        IReadOnlyList<string> orderedScenarioIds,
        string generatedUtc)
    {
        var payload = string.Join(
            "|",
            manifestId,
            runId,
            repetition.ToString(),
            scenarioOrderSeed.ToString(),
            shuffleAlgorithmName,
            prngImplementation,
            string.Join(",", orderedScenarioIds),
            generatedUtc);
        return AtomicArtifactWriter.Sha256OfUtf8Text(payload);
    }

    private static IReadOnlyList<string> Shuffle(IReadOnlyList<string> scenarioIds, int seed)
    {
        var list = scenarioIds.ToList();
        var rng = new Random(seed);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }
}
