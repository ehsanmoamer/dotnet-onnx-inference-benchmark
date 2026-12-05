namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Pure evaluation of Windows Best Performance satisfaction for WP3.
/// Uses the effective AC overlay GUID from PowerGetEffectiveOverlayScheme when available.
/// </summary>
public static class PowerModeSatisfaction
{
    /// <summary>Windows Settings "Best performance" effective overlay GUID.</summary>
    public static readonly Guid BestPerformanceOverlayGuid =
        Guid.Parse("ded574b5-45a0-4f42-8737-46345c09c238");

    /// <summary>Windows Settings "Better performance" overlay (not Best).</summary>
    public static readonly Guid BetterPerformanceOverlayGuid =
        Guid.Parse("3af9b8d9-7c97-431d-ad78-34a8bfea439f");

    /// <summary>Windows Settings "Better battery" / battery-saver-oriented overlay (not Best).</summary>
    public static readonly Guid BetterBatteryOverlayGuid =
        Guid.Parse("961cc777-2547-4f9d-8174-7d86181b8a7a");

    public static readonly Guid HighPerformanceSchemeGuid =
        Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    public static readonly Guid UltimatePerformanceSchemeGuid =
        Guid.Parse("e9a42b02-d5df-448d-aa00-03f14749eb61");

    public readonly record struct EffectiveOverlayQuery(
        bool ApiSucceeded,
        uint ReturnCode,
        Guid OverlayGuid);

    public readonly record struct Evaluation(
        bool Satisfied,
        string Reason);

    /// <summary>
    /// Decide Best Performance satisfaction.
    /// Balanced base plan / empty registry ActiveOverlayAc alone must not cause failure
    /// when the effective overlay GUID is Best performance.
    /// API failure or unknown GUID → fail-closed.
    /// </summary>
    public static Evaluation Evaluate(
        EffectiveOverlayQuery effectiveOverlay,
        string? activeSchemeGuidText)
    {
        // Primary path: effective overlay from PowerGetEffectiveOverlayScheme.
        if (effectiveOverlay.ApiSucceeded)
        {
            if (effectiveOverlay.OverlayGuid == BestPerformanceOverlayGuid)
            {
                return new Evaluation(
                    true,
                    "PowerGetEffectiveOverlayScheme returned Best performance overlay GUID.");
            }

            if (effectiveOverlay.OverlayGuid == BetterPerformanceOverlayGuid)
            {
                return new Evaluation(
                    false,
                    "Effective overlay is Better performance (not Best performance); fail-closed.");
            }

            if (effectiveOverlay.OverlayGuid == BetterBatteryOverlayGuid)
            {
                return new Evaluation(
                    false,
                    "Effective overlay is Better battery (not Best performance); fail-closed.");
            }

            if (effectiveOverlay.OverlayGuid == Guid.Empty)
            {
                // No overlay / unspecified — not Best performance unless High/Ultimate base scheme.
                if (IsHighOrUltimateScheme(activeSchemeGuidText))
                {
                    return new Evaluation(
                        true,
                        "Effective overlay GUID is empty; active power scheme is High/Ultimate Performance.");
                }

                return new Evaluation(
                    false,
                    "Effective overlay GUID is empty (not Best performance); fail-closed.");
            }

            // Unknown non-empty GUID → fail-closed (do not guess).
            return new Evaluation(
                false,
                $"Effective overlay GUID '{effectiveOverlay.OverlayGuid}' is unknown; fail-closed.");
        }

        // API error → fail-closed (still allow High/Ultimate base scheme as previously accepted equivalent).
        if (IsHighOrUltimateScheme(activeSchemeGuidText))
        {
            return new Evaluation(
                true,
                $"PowerGetEffectiveOverlayScheme failed (code={effectiveOverlay.ReturnCode}); " +
                "active power scheme is High/Ultimate Performance.");
        }

        return new Evaluation(
            false,
            $"PowerGetEffectiveOverlayScheme failed (code={effectiveOverlay.ReturnCode}); fail-closed.");
    }

    public static bool IsHighOrUltimateScheme(string? activeSchemeGuidText)
    {
        if (!Guid.TryParse(activeSchemeGuidText, out var scheme))
        {
            return false;
        }

        return scheme == HighPerformanceSchemeGuid || scheme == UltimatePerformanceSchemeGuid;
    }

    public static bool IsKnownNonBestOverlay(Guid overlayGuid) =>
        overlayGuid == BetterPerformanceOverlayGuid ||
        overlayGuid == BetterBatteryOverlayGuid;
}
