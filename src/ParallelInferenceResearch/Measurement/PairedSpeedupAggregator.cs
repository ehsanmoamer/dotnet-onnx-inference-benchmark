using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

public enum SpeedupExclusionReason
{
    None = 0,
    MissingTimingRow = 1,
    InvalidOrMissingS1 = 2,
    InvalidScenario = 3
}

public sealed class RawTimingRecord
{
    public required int Repetition { get; init; }
    public required string ScenarioId { get; init; }
    public required double ElapsedMilliseconds { get; init; }
}

public sealed class PairedSpeedupResult
{
    public required int Repetition { get; init; }
    public required string ScenarioId { get; init; }
    public required bool Included { get; init; }
    public double? Speedup { get; init; }
    public SpeedupExclusionReason ExclusionReason { get; init; }
}

/// <summary>
/// Paired Speedup vs S1 with explicit paired validity. Does not mutate raw timing records.
/// </summary>
public static class PairedSpeedupAggregator
{
    public const string BaselineScenarioId = "S1";

    public static IReadOnlyList<PairedSpeedupResult> Compute(
        IReadOnlyList<RawTimingRecord> timings,
        IReadOnlyList<ValidationReport> correctness,
        IReadOnlyList<string> scenarioIds)
    {
        ArgumentNullException.ThrowIfNull(timings);
        ArgumentNullException.ThrowIfNull(correctness);
        ArgumentNullException.ThrowIfNull(scenarioIds);

        var timingLookup = timings.ToDictionary(
            t => (t.Repetition, t.ScenarioId),
            t => t,
            comparer: default);
        var correctnessLookup = correctness.ToDictionary(
            c => (c.Repetition, c.ScenarioId),
            c => c);

        var results = new List<PairedSpeedupResult>();
        var repetitions = timings.Select(t => t.Repetition).Distinct().OrderBy(x => x);
        foreach (var rep in repetitions)
        {
            timingLookup.TryGetValue((rep, BaselineScenarioId), out var s1Timing);
            correctnessLookup.TryGetValue((rep, BaselineScenarioId), out var s1Correctness);
            var s1Valid = s1Timing is not null &&
                          s1Correctness is not null &&
                          s1Correctness.IsSummaryEligible;

            foreach (var scenario in scenarioIds)
            {
                if (string.Equals(scenario, BaselineScenarioId, StringComparison.Ordinal))
                {
                    continue;
                }

                timingLookup.TryGetValue((rep, scenario), out var xTiming);
                correctnessLookup.TryGetValue((rep, scenario), out var xCorrectness);

                // If S1 is not summary-eligible for this repetition, exclude every pair for that reason.
                if (!s1Valid)
                {
                    results.Add(new PairedSpeedupResult
                    {
                        Repetition = rep,
                        ScenarioId = scenario,
                        Included = false,
                        Speedup = null,
                        ExclusionReason = SpeedupExclusionReason.InvalidOrMissingS1
                    });
                    continue;
                }

                if (xTiming is null || xTiming.ElapsedMilliseconds <= 0)
                {
                    results.Add(new PairedSpeedupResult
                    {
                        Repetition = rep,
                        ScenarioId = scenario,
                        Included = false,
                        Speedup = null,
                        ExclusionReason = SpeedupExclusionReason.MissingTimingRow
                    });
                    continue;
                }

                if (xCorrectness is null || !xCorrectness.IsSummaryEligible)
                {
                    results.Add(new PairedSpeedupResult
                    {
                        Repetition = rep,
                        ScenarioId = scenario,
                        Included = false,
                        Speedup = null,
                        ExclusionReason = SpeedupExclusionReason.InvalidScenario
                    });
                    continue;
                }

                results.Add(new PairedSpeedupResult
                {
                    Repetition = rep,
                    ScenarioId = scenario,
                    Included = true,
                    Speedup = s1Timing!.ElapsedMilliseconds / xTiming.ElapsedMilliseconds,
                    ExclusionReason = SpeedupExclusionReason.None
                });
            }
        }

        return results;
    }

    public static string FormatExclusionSummary(IReadOnlyList<PairedSpeedupResult> results)
    {
        var included = results.Count(r => r.Included);
        var missing = results.Count(r => r.ExclusionReason == SpeedupExclusionReason.MissingTimingRow);
        var badS1 = results.Count(r => r.ExclusionReason == SpeedupExclusionReason.InvalidOrMissingS1);
        var badX = results.Count(r => r.ExclusionReason == SpeedupExclusionReason.InvalidScenario);
        return $"valid_pairs={included}; excluded_missing_timing={missing}; " +
               $"excluded_invalid_or_missing_s1={badS1}; excluded_invalid_scenario={badX}";
    }
}
