using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Persistence;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public sealed class OfficialPersistenceAndRunnerTests
{
    [Fact]
    public void RepetitionManifest_UsesApprovedSeedFormula_AndPersistsBeforeUse()
    {
        var dir = Path.Combine(Path.GetTempPath(), "m7-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var manifest = RepetitionManifest.Create("run-a", repetition: 2, ExperimentScenarios.All);
            Assert.Equal(20261127 + 2, manifest.ScenarioOrderSeed);
            Assert.Equal(8, manifest.OrderedScenarioIds.Count);
            Assert.Equal(ExperimentScenarios.All.OrderBy(x => x), manifest.OrderedScenarioIds.OrderBy(x => x));
            var path = manifest.PersistAtomic(dir);
            var loaded = RepetitionManifest.Load(path);
            Assert.Equal(manifest.ContentSha256, loaded.ContentSha256);
            Assert.Equal(manifest.OrderedScenarioIds, loaded.OrderedScenarioIds);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void RawTimingRecord_RequiresUsableElapsed_AndReferencesManifest()
    {
        var manifest = RepetitionManifest.Create("run-b", 0, ExperimentScenarios.All);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OfficialRawTimingRecord.Create(
                "run-b",
                null,
                0,
                "S1",
                manifest,
                elapsedMs: double.NaN,
                "Success",
                "Complete",
                "d",
                "m",
                "ort",
                "net",
                "cfg"));

        var record = OfficialRawTimingRecord.Create(
            "run-b",
            "deadbeef",
            0,
            "S1",
            manifest,
            elapsedMs: 12.5,
            "Success",
            "Complete",
            "d",
            "m",
            "ort",
            "net",
            "cfg");
        Assert.Equal(manifest.ManifestId, record.ManifestId);
        Assert.Equal(12.5, record.ElapsedMs);
    }

    [Fact]
    public void RawPersistence_IsImmutable_NoOverwrite()
    {
        var dir = Path.Combine(Path.GetTempPath(), "m7-raw-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var manifest = RepetitionManifest.Create("run-c", 0, ExperimentScenarios.All);
            var record = OfficialRawTimingRecord.Create(
                "run-c", null, 0, "S1", manifest, 1.0, "Success", "Complete", "d", "m", "o", "n", "c");
            var path = record.PersistAtomic(dir);
            Assert.True(File.Exists(path));
            Assert.Throws<InvalidOperationException>(() =>
                AtomicArtifactWriter.WriteTextAtomic(path, "{}"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void DryRun_DoesNotInvokeOfficialTimedExecute_AndBlocksWithoutGates()
    {
        var modelPath = TestModelFixture.RequireModel();
        var root = Path.Combine(Path.GetTempPath(), "m7-dry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            // Intentional missing dataset/policy/reference → G2/G4/G5 blocked; still must not time.
            var result = OfficialBenchmarkRunner.Run(new OfficialCampaignOptions
            {
                ModelPath = modelPath,
                DatasetPath = Path.Combine(root, "missing-dataset.bin"),
                ReferenceDirectory = Path.Combine(root, "ref"),
                RawOutputDirectory = Path.Combine(root, "raw"),
                ValidationOutputDirectory = Path.Combine(root, "val"),
                ManifestOutputDirectory = Path.Combine(root, "man"),
                DryRun = true,
                AuthorizeOfficialTimedCampaign = false,
                EnvironmentRequireOverride = () => FakeEnv(ac: true, best: true)
            });

            Assert.False(result.OfficialTimedExecuteInvoked);
            Assert.True(result.Aborted);
            Assert.False(result.Readiness.ReadyForOfficialCampaign);
            Assert.False(result.Readiness.OfficialCampaignAuthorized);
            Assert.Empty(result.RawPaths);
            Assert.Contains(result.Readiness.Gates.Values, g => g.GateId == "G2" && !g.Passed);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DryRun_WithInjectedEnvAndSyntheticDatasetGateFailure_StillNoTiming()
    {
        var modelPath = TestModelFixture.RequireModel();
        var root = Path.Combine(Path.GetTempPath(), "m7-dry2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var result = OfficialBenchmarkRunner.Run(new OfficialCampaignOptions
            {
                ModelPath = modelPath,
                DatasetPath = Path.Combine(root, "nope.bin"),
                ReferenceDirectory = Path.Combine(root, "ref"),
                RawOutputDirectory = Path.Combine(root, "raw"),
                ValidationOutputDirectory = Path.Combine(root, "val"),
                ManifestOutputDirectory = Path.Combine(root, "man"),
                DryRun = true,
                AuthorizeOfficialTimedCampaign = true, // still blocked by gates / missing sign-off
                EnvironmentRequireOverride = () => FakeEnv(ac: true, best: true)
            });

            Assert.False(result.OfficialTimedExecuteInvoked);
            Assert.False(result.Readiness.OfficialCampaignAuthorized);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ManifestInjection_FailsClosedBeforeTiming()
    {
        var modelPath = TestModelFixture.RequireModel();
        var normative = FindNormativeDataset();
        if (normative is null)
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "m7-manfail-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var result = OfficialBenchmarkRunner.Run(new OfficialCampaignOptions
            {
                ModelPath = modelPath,
                DatasetPath = normative,
                ReferenceDirectory = Path.Combine(root, "ref-absent"),
                RawOutputDirectory = Path.Combine(root, "raw"),
                ValidationOutputDirectory = Path.Combine(root, "val"),
                ManifestOutputDirectory = Path.Combine(root, "man"),
                DryRun = true,
                AuthorizeOfficialTimedCampaign = false,
                InjectManifestPersistenceFailure = true,
                EnvironmentRequireOverride = () => FakeEnv(ac: true, best: true)
            });

            Assert.True(result.Aborted);
            Assert.False(result.OfficialTimedExecuteInvoked);
            Assert.Empty(result.ManifestPaths);
            Assert.Contains(result.DiagnosticNotes, n => n.Contains("manifest persistence", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScenarioExecutor_WrapperWarmUp_Works()
    {
        var modelPath = TestModelFixture.RequireModel();
        using var approved = ApprovedInferenceSession.Create(modelPath);
        var dataset = TestModelFixture.CreateSyntheticDataset(approved.Contract, 32);
        var throwaway = TestModelFixture.CreateNaNDestination(32, approved.Contract.OutputWidth);
        var warm = ScenarioExecutor.WarmUp(ScenarioCatalog.Get("B1"), approved, dataset, throwaway);
        Assert.Equal("B1", warm.ScenarioId);
        Assert.False(warm.Timed);
    }

    private static PilotEnvironmentGate.EnvironmentSnapshot FakeEnv(bool ac, bool best) =>
        new(
            AcPowerOnline: ac,
            AcStatusText: ac ? "Online (AC)" : "Offline",
            ActiveSchemeGuid: Guid.Empty.ToString(),
            ActiveSchemeName: "test",
            RegistryActiveOverlayAc: null,
            EffectiveOverlayGuid: null,
            EffectiveOverlayReturnCode: 0,
            EffectiveOverlayApiSucceeded: false,
            BestPerformanceSatisfied: best,
            BestPerformanceReason: best ? "test-satisfied" : "test-fail",
            MachineName: "test",
            OsDescription: "test-os",
            ProcessorCount: "1",
            DotnetRuntime: Environment.Version.ToString());

    private static string? FindNormativeDataset()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, FrozenDatasetIdentity.DefaultRelativeBinaryPath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
