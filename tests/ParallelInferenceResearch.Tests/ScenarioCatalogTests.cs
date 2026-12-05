using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Tests;

public class ScenarioCatalogTests
{
    [Fact]
    public void Catalog_matches_eight_approved_scenarios_exactly()
    {
        Assert.Equal(ExperimentScenarios.All.Count, ScenarioCatalog.All.Count);
        Assert.Equal(
            ExperimentScenarios.All,
            ScenarioCatalog.All.Select(s => s.Id).ToArray());

        Assert.Equal((ScenarioStrategyKind.Sequential, 1, 1), Meta(ScenarioCatalog.S1));
        Assert.Equal((ScenarioStrategyKind.Concurrent, 2, 1), Meta(ScenarioCatalog.C2));
        Assert.Equal((ScenarioStrategyKind.Concurrent, 4, 1), Meta(ScenarioCatalog.C4));
        Assert.Equal((ScenarioStrategyKind.Concurrent, 8, 1), Meta(ScenarioCatalog.C8));
        Assert.Equal((ScenarioStrategyKind.Batch, 1, 1), Meta(ScenarioCatalog.B1));
        Assert.Equal((ScenarioStrategyKind.Batch, 1, 8), Meta(ScenarioCatalog.B8));
        Assert.Equal((ScenarioStrategyKind.Batch, 1, 16), Meta(ScenarioCatalog.B16));
        Assert.Equal((ScenarioStrategyKind.Batch, 1, 32), Meta(ScenarioCatalog.B32));
    }

    [Fact]
    public void Frozen_N_480_is_compatible_with_all_approved_configurations()
    {
        ScenarioCatalog.EnsureSampleCountCompatible(480);
        Assert.Equal(480, ScenarioCatalog.ExpectedBatchCount(480, 1));
        Assert.Equal(60, ScenarioCatalog.ExpectedBatchCount(480, 8));
        Assert.Equal(30, ScenarioCatalog.ExpectedBatchCount(480, 16));
        Assert.Equal(15, ScenarioCatalog.ExpectedBatchCount(480, 32));
    }

    [Fact]
    public void Incompatible_sample_counts_fail_closed()
    {
        Assert.Throws<InvalidOperationException>(() => ScenarioCatalog.EnsureSampleCountCompatible(481));
        Assert.Throws<InvalidOperationException>(() => ScenarioCatalog.ExpectedBatchCount(480, 7));
        Assert.Throws<ArgumentException>(() => ScenarioCatalog.Get("C16"));
    }

    private static (ScenarioStrategyKind Strategy, int Workers, int Batch) Meta(ScenarioDefinition d) =>
        (d.Strategy, d.WorkerCount, d.BatchSize);
}
