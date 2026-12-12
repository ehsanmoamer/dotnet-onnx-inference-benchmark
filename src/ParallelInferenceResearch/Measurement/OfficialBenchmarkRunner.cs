using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Persistence;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Official 5×8 campaign runner infrastructure.
/// Official timed Execute is disabled by default and blocked without explicit G8 authorization.
/// Dry-run exercises gates, manifests, and persistence paths without official performance rows.
/// RD-6: no resume/retry; aborted campaigns remain incomplete under a new runId on restart.
/// </summary>
public static class OfficialBenchmarkRunner
{
    public const int RepetitionCount = 5;
    public static readonly TimeSpan PreparationDuration = TimeSpan.FromSeconds(60);

    public sealed class RunResult
    {
        public required string RunId { get; init; }
        public required bool DryRun { get; init; }
        public required bool OfficialTimedExecuteInvoked { get; init; }
        public required bool Aborted { get; init; }
        public required string Outcome { get; init; }
        public required G8ReadinessReport Readiness { get; init; }
        public required IReadOnlyList<string> ManifestPaths { get; init; }
        public required IReadOnlyList<string> RawPaths { get; init; }
        public required IReadOnlyList<string> DiagnosticNotes { get; init; }
    }

    public static RunResult Run(OfficialCampaignOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var runId = string.IsNullOrWhiteSpace(options.RunId)
            ? $"m7-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..32]
            : options.RunId!;
        var diagnostics = new List<string>();
        var manifestPaths = new List<string>();
        var rawPaths = new List<string>();
        var gates = new Dictionary<string, GateStatus>(StringComparer.Ordinal);

        void SetGate(string id, bool passed, string detail) =>
            gates[id] = new GateStatus { GateId = id, Passed = passed, Detail = detail };

        // G1 session
        ApprovedInferenceSession? session = null;
        try
        {
            session = ApprovedInferenceSession.Create(options.ModelPath);
            SetGate("G1", true, "ApprovedInferenceSession factory created wrapper.");
        }
        catch (Exception ex)
        {
            SetGate("G1", false, ex.Message);
            return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                "Aborted: G1 session integrity failed.", officialTimed: false);
        }

        using (session)
        {
            // G2 dataset
            FlatFloat32Dataset dataset;
            try
            {
                var gate = FrozenDatasetIdentity.LoadAndRequire(
                    options.DatasetPath,
                    session.Contract.InputElementsPerSample);
                dataset = gate.Dataset;
                SetGate("G2", true, $"Frozen dataset identity verified SHA={dataset.Sha256}.");
            }
            catch (Exception ex)
            {
                SetGate("G2", false, ex.Message);
                return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                    "Aborted: G2 dataset identity failed.", officialTimed: false);
            }

            // G3 environment (RD-7: AC + Best Performance hard; no invented thermal thresholds)
            try
            {
                var env = options.EnvironmentRequireOverride is null
                    ? PilotEnvironmentGate.CaptureAndRequire()
                    : options.EnvironmentRequireOverride();
                if (!env.AcPowerOnline || !env.BestPerformanceSatisfied)
                {
                    throw new InvalidOperationException(
                        "Environment override reported AC/Best Performance failure.");
                }

                diagnostics.Add(
                    $"Environment: AC={env.AcPowerOnline}, BestPerformanceSatisfied={env.BestPerformanceSatisfied}, " +
                    $"notes={options.OperatorNotes ?? "(none)"}. " +
                    "No quantitative thermal-throttling protection is claimed.");
                SetGate("G3", true, "AC power and Best Performance hard preconditions satisfied.");
            }
            catch (Exception ex)
            {
                SetGate("G3", false, ex.Message);
                return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                    "Aborted: G3 environment gate failed.", officialTimed: false);
            }

            // G4 frozen policy (load/verify only; do not invent values)
            TolerancePolicy policy = TolerancePolicy.Pending;
            FrozenTolerancePolicyDocument? policyDoc = null;
            try
            {
                if (string.IsNullOrWhiteSpace(options.FrozenTolerancePolicyPath) ||
                    !File.Exists(options.FrozenTolerancePolicyPath))
                {
                    throw new InvalidOperationException(
                        "Frozen tolerance policy file is absent. G4 is not complete.");
                }

                policyDoc = FrozenTolerancePolicyDocument.LoadVerified(options.FrozenTolerancePolicyPath);
                policy = policyDoc.ToPolicy();
                if (!string.Equals(policyDoc.DatasetSha256, dataset.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Frozen policy datasetSha256 does not match loaded dataset.");
                }

                SetGate("G4", true, $"Frozen policy loaded: {policy.PolicyId}.");
            }
            catch (Exception ex)
            {
                SetGate("G4", false, ex.Message);
            }

            // G5 B1 reference (load/verify only — never create during preflight)
            OutputReferenceStore? reference = null;
            try
            {
                var manifestPath = Path.Combine(
                    options.ReferenceDirectory,
                    OutputReferenceStore.ManifestFileName);
                if (!File.Exists(manifestPath))
                {
                    throw new InvalidOperationException(
                        "B1 reference store is absent. Run an explicit create-reference operation; " +
                        "normal execution never creates a reference automatically.");
                }

                reference = B1ReferenceWorkflow.LoadVerified(session, dataset, options.ReferenceDirectory);
                if (policyDoc is not null &&
                    !string.Equals(policyDoc.B1ReferenceSha256, reference.BinarySha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Frozen policy B1 SHA does not match loaded reference.");
                }

                SetGate("G5", true, $"B1 reference loaded SHA={reference.BinarySha256}.");
            }
            catch (Exception ex)
            {
                SetGate("G5", false, ex.Message);
            }

            // G6 requires prior confirmation evidence artifact in production; dry-run reports structural readiness only.
            // Without confirmation evidence files, G6 remains blocked (RD-5 empirical gate).
            SetGate(
                "G6",
                false,
                "G6 confirmation evidence not present in this dry-run/preflight. " +
                "All eight scenarios must pass confirmation under frozen policy before G8.");

            SetGate(
                "G7",
                options.DryRun,
                options.DryRun
                    ? "Dry-run mode active (structural path)."
                    : "Non-dry-run path requires full gate pass + authorization.");

            var authorize = options.AuthorizeOfficialTimedCampaign;
            SetGate(
                "G8",
                false,
                authorize
                    ? "AuthorizeOfficialTimedCampaign was set, but G8 still requires researcher sign-off evidence and all prior gates."
                    : "Official campaign is not authorized.");

            var blockers = gates.Values.Where(g => !g.Passed).Select(g => $"{g.GateId}: {g.Detail}").ToList();
            if (!options.DryRun || authorize)
            {
                // Hard block official timing for this implementation task / whenever gates fail.
                if (blockers.Count > 0 || !authorize)
                {
                    diagnostics.Add("Official timed Execute blocked by readiness gates / missing authorization.");
                    return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                        "Official timed campaign blocked.", officialTimed: false);
                }
            }

            // Dry-run structural exercises: manifests + persistence paths (no timed Execute).
            ScenarioCatalog.EnsureSampleCountCompatible(dataset.SampleCount);
            Directory.CreateDirectory(options.ManifestOutputDirectory);
            Directory.CreateDirectory(options.RawOutputDirectory);
            Directory.CreateDirectory(options.ValidationOutputDirectory);

            for (var repetition = 0; repetition < RepetitionCount; repetition++)
            {
                if (options.InjectManifestPersistenceFailure && repetition == 0)
                {
                    diagnostics.Add("Injected manifest persistence failure before first timed scenario.");
                    return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                        "Aborted: repetition manifest persistence failure (fail closed before timing).",
                        officialTimed: false);
                }

                try
                {
                    var manifest = RepetitionManifest.Create(runId, repetition, ExperimentScenarios.All);
                    var path = manifest.PersistAtomic(options.ManifestOutputDirectory);
                    manifestPaths.Add(path);
                    diagnostics.Add(
                        $"Repetition {repetition}: manifest {manifest.ManifestId} seed={manifest.ScenarioOrderSeed} " +
                        $"order=[{string.Join(",", manifest.OrderedScenarioIds)}]");
                }
                catch (Exception ex)
                {
                    diagnostics.Add($"Manifest persistence failed for repetition {repetition}: {ex.Message}");
                    return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                        "Aborted: repetition manifest persistence failure.", officialTimed: false);
                }
            }

            // WP3 isolation check
            var wp3Rerun = Path.Combine(
                FindRepoRootHint(options.RawOutputDirectory),
                "results", "processed", "wp3-n-selection-evidence-rerun.json");
            diagnostics.Add(
                File.Exists(wp3Rerun)
                    ? "WP3 rerun JSON present on disk but is not read as official timing input."
                    : "WP3 rerun JSON not used.");

            if (options.InjectRawPersistenceFailure)
            {
                // Simulate fail-closed Raw persistence without inventing an official timed Execute.
                diagnostics.Add(
                    "Injected Raw persistence failure path exercised without official timed Execute.");
                return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: true,
                    "Aborted: Raw persistence failure (fail closed; no resume).", officialTimed: false);
            }

            // Dry-run must not invoke official timed Execute or produce official performance rows.
            diagnostics.Add("Dry-run complete: no official timed Execute invoked; no official performance Raw rows written.");
            SetGate("G7", true, "Dry-run structural verification completed without official timing.");

            return Finish(runId, options, gates, diagnostics, manifestPaths, rawPaths, aborted: false,
                "Dry-run readiness report produced. Official campaign not authorized.", officialTimed: false);
        }
    }

    /// <summary>
    /// Persist a Raw timing record after a usable elapsed is observed. Fail closed on write errors.
    /// </summary>
    public static string PersistRawTimingOrAbort(
        OfficialRawTimingRecord record,
        string directory,
        ICollection<string> preservedRawPaths)
    {
        try
        {
            var path = record.PersistAtomic(directory);
            preservedRawPaths.Add(path);
            return path;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Raw timing persistence failed. Campaign must abort; preserve earlier Raw records; no resume (RD-6).",
                ex);
        }
    }

    private static RunResult Finish(
        string runId,
        OfficialCampaignOptions options,
        Dictionary<string, GateStatus> gates,
        List<string> diagnostics,
        List<string> manifestPaths,
        List<string> rawPaths,
        bool aborted,
        string outcome,
        bool officialTimed)
    {
        var blockers = gates.Values.Where(g => !g.Passed).Select(g => $"{g.GateId}: {g.Detail}").ToList();
        var readiness = new G8ReadinessReport
        {
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            RunId = runId,
            Gates = gates,
            OfficialCampaignAuthorized = false,
            ReadyForOfficialCampaign = false,
            Blockers = blockers,
            Disclaimer =
                "This readiness report does not authorize the official 5×8 campaign. " +
                "G4/G5/G6/G8 remain incomplete until empirical artifacts and researcher approval exist. " +
                "No official performance claims are made."
        };

        return new RunResult
        {
            RunId = runId,
            DryRun = options.DryRun,
            OfficialTimedExecuteInvoked = officialTimed,
            Aborted = aborted,
            Outcome = outcome,
            Readiness = readiness,
            ManifestPaths = manifestPaths,
            RawPaths = rawPaths,
            DiagnosticNotes = diagnostics
        };
    }

    private static string FindRepoRootHint(string anyPath)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(anyPath));
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ParallelInferenceResearch.slnx")) ||
                File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
