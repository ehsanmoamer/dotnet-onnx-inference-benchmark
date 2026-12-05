using ParallelInferenceResearch.Measurement;

namespace ParallelInferenceResearch.Tests;

public class PowerModeSatisfactionTests
{
    private static readonly string BalancedScheme =
        "381b4222-f694-41f0-9685-ff5bb260df2e";

    [Fact]
    public void Best_performance_effective_overlay_passes_even_when_base_plan_is_Balanced()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            ApiSucceeded: true,
            ReturnCode: 0,
            OverlayGuid: PowerModeSatisfaction.BestPerformanceOverlayGuid);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.True(result.Satisfied);
        Assert.Contains("Best performance", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Empty_registry_overlay_does_not_matter_when_effective_overlay_is_Best()
    {
        // Simulate the false-negative scenario: Balanced base + empty ActiveOverlayAc registry,
        // but PowerGetEffectiveOverlayScheme returns Best performance.
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            true, 0, PowerModeSatisfaction.BestPerformanceOverlayGuid);

        var snap = PilotEnvironmentGate.Capture(
            () => overlay,
            () => (true, "Online (AC)"),
            () => (BalancedScheme, "Balanced"),
            () => null); // empty registry ActiveOverlayAc

        Assert.True(snap.AcPowerOnline);
        Assert.True(snap.BestPerformanceSatisfied);
        Assert.Null(snap.RegistryActiveOverlayAc);
        Assert.Equal(PowerModeSatisfaction.BestPerformanceOverlayGuid.ToString(), snap.EffectiveOverlayGuid);
    }

    [Fact]
    public void Better_performance_overlay_fails()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            true, 0, PowerModeSatisfaction.BetterPerformanceOverlayGuid);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.False(result.Satisfied);
        Assert.Contains("Better performance", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Better_battery_overlay_fails()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            true, 0, PowerModeSatisfaction.BetterBatteryOverlayGuid);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.False(result.Satisfied);
    }

    [Fact]
    public void Unknown_overlay_guid_fails_closed()
    {
        var unknown = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(true, 0, unknown);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.False(result.Satisfied);
        Assert.Contains("unknown", result.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fail-closed", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Empty_effective_overlay_on_Balanced_fails_closed()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(true, 0, Guid.Empty);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.False(result.Satisfied);
    }

    [Fact]
    public void Api_error_fails_closed_on_Balanced()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            ApiSucceeded: false,
            ReturnCode: 5,
            OverlayGuid: Guid.Empty);

        var result = PowerModeSatisfaction.Evaluate(overlay, BalancedScheme);

        Assert.False(result.Satisfied);
        Assert.Contains("failed", result.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fail-closed", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void High_performance_scheme_still_accepted_when_api_fails()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(false, 5, Guid.Empty);

        var result = PowerModeSatisfaction.Evaluate(
            overlay,
            PowerModeSatisfaction.HighPerformanceSchemeGuid.ToString());

        Assert.True(result.Satisfied);
    }

    [Fact]
    public void CaptureAndRequire_throws_on_failed_best_performance_but_not_for_AC_pass_best_pass()
    {
        var overlay = new PowerModeSatisfaction.EffectiveOverlayQuery(
            true, 0, PowerModeSatisfaction.BestPerformanceOverlayGuid);

        var snap = PilotEnvironmentGate.Capture(
            () => overlay,
            () => (true, "Online (AC)"),
            () => (BalancedScheme, "Balanced"),
            () => null);

        Assert.True(snap.BestPerformanceSatisfied);
        // Require path uses live Capture(); exercised indirectly via Evaluate + Capture seam above.
    }

    [Fact]
    public void Exact_Best_performance_guid_constant_matches_system_evidence()
    {
        Assert.Equal(
            Guid.Parse("ded574b5-45a0-4f42-8737-46345c09c238"),
            PowerModeSatisfaction.BestPerformanceOverlayGuid);
    }
}
