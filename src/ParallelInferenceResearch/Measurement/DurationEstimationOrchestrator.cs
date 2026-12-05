using System.Diagnostics;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Dataset;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// WP3 orchestrator: environment gate, 60s prep, one full warm-up, timed Sequential pass,
/// and approved N-selection. Not an official benchmark.
/// </summary>
public static class DurationEstimationOrchestrator
{
    public const string ApprovedModelSha256 =
        "4e8f8653e7a2222b3904cc3fe8e304cd8b339ce1d05fd24688162f86fb6df52c";

    public static readonly TimeSpan PreparationDuration = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public sealed class MeasurementRecord
    {
        public required string Label { get; init; }
        public required int SampleCount { get; init; }
        public required string DatasetPath { get; init; }
        public required string DatasetSha256 { get; init; }
        public required long DatasetByteLength { get; init; }
        public required double PreparationSeconds { get; init; }
        public required int PreparationSamplesProcessed { get; init; }
        public required int WarmupSampleCount { get; init; }
        public required double WarmupSeconds { get; init; }
        public required double TimedSeconds { get; init; }
        public required string Notes { get; init; }
    }

    public sealed class EvidencePackage
    {
        public required string GeneratedUtc { get; init; }
        public required string GitHead { get; init; }
        public required string ModelPath { get; init; }
        public required string ModelSha256 { get; init; }
        public required string OnnxRuntimeVersion { get; init; }
        public required string SessionConfiguration { get; init; }
        public required PilotEnvironmentGate.EnvironmentSnapshot Environment { get; init; }
        public required List<MeasurementRecord> Measurements { get; init; }
        public required string NSelectionLog { get; init; }
        public int? FrozenN { get; init; }
        public string? FrozenDatasetPath { get; init; }
        public string? FrozenDatasetSha256 { get; init; }
        public required string Outcome { get; init; }
        public required string Disclaimer { get; init; }
    }

    public static EvidencePackage Run(
        string modelPath,
        string pilot256BinaryPath,
        string datasetsDirectory,
        string evidenceOutputPath,
        string? gitHead)
    {
        var env = PilotEnvironmentGate.CaptureAndRequire();
        Console.WriteLine("Environment gate: AC + Best Performance PRECONDITIONS PASSED.");
        Console.WriteLine($"  AC: {env.AcStatusText}");
        Console.WriteLine($"  Scheme: {env.ActiveSchemeName} ({env.ActiveSchemeGuid})");
        Console.WriteLine($"  EffectiveOverlay: {env.EffectiveOverlayGuid ?? "(none)"} (api={env.EffectiveOverlayApiSucceeded})");
        Console.WriteLine($"  RegistryOverlayAc: {env.RegistryActiveOverlayAc ?? "(none)"}");
        Console.WriteLine($"  BestPerformance: {env.BestPerformanceSatisfied} — {env.BestPerformanceReason}");

        using var sessionOptions = ModelContract.CreateApprovedSessionOptions();
        using var session = new InferenceSession(modelPath, sessionOptions);
        var contract = ModelContract.FromSession(modelPath, session);
        if (!string.Equals(contract.ModelSha256, ApprovedModelSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Model SHA-256 mismatch: actual={contract.ModelSha256}, expected={ApprovedModelSha256}.");
        }

        ValidateInterface(session);

        var measurements = new List<MeasurementRecord>();
        var log = new System.Text.StringBuilder();

        // --- T256 ---
        var pilotMeta = DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(pilot256BinaryPath);
        if (pilotMeta.SampleCount != 256)
        {
            throw new InvalidOperationException($"Pilot dataset sampleCount={pilotMeta.SampleCount}; expected 256.");
        }

        var pilot = FlatFloat32Dataset.Load(pilot256BinaryPath, contract.InputElementsPerSample);
        if (!string.Equals(pilot.Sha256, pilotMeta.DatasetSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Pilot loader SHA-256 does not match sidecar.");
        }

        Console.WriteLine();
        Console.WriteLine("=== Duration estimation T256 (NOT an official S1 result) ===");
        var t256 = MeasureOnce(session, contract, pilot, "T256");
        measurements.Add(t256);
        log.AppendLine($"T256={t256.TimedSeconds:R} s on N=256 sha={t256.DatasetSha256}");

        var n1Outcome = NSelectionCalculator.SelectN1(t256.TimedSeconds);
        log.AppendLine(n1Outcome.Reason);
        foreach (var c in n1Outcome.WindowCandidates)
        {
            log.AppendLine($"  candidate N={c.N} predicted={c.PredictedSeconds:R} dist={c.DistanceToTarget:R}");
        }

        if (!n1Outcome.Success || n1Outcome.SelectedN is null)
        {
            return Finalize(
                contract, env, measurements, log.ToString(), null, null, null,
                n1Outcome.Reason, evidenceOutputPath, gitHead, modelPath);
        }

        var n1 = n1Outcome.SelectedN.Value;
        Console.WriteLine($"N1 selected: {n1}");

        // --- Generate N1 dataset from sample zero ---
        var n1Name = $"dataset-n{n1}-seed{Pcg32XshRr.ApprovedInitState}-pcg32.bin";
        Console.WriteLine($"Generating N1 dataset N={n1} from sample zero...");
        var n1Write = DeterministicNchwDatasetGenerator.WriteAtomic(datasetsDirectory, n1, n1Name);
        DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(n1Write.BinaryPath);
        var n1Dataset = FlatFloat32Dataset.Load(n1Write.BinaryPath, contract.InputElementsPerSample);

        Console.WriteLine();
        Console.WriteLine($"=== Duration estimation T1 for N1={n1} (NOT an official S1 result) ===");
        var t1 = MeasureOnce(session, contract, n1Dataset, "T1");
        measurements.Add(t1);
        log.AppendLine($"T1={t1.TimedSeconds:R} s on N={n1} sha={t1.DatasetSha256}");

        if (NSelectionCalculator.InWindow(t1.TimedSeconds))
        {
            log.AppendLine($"Freeze N1={n1}: T1 within [10, 20] s.");
            return Finalize(
                contract, env, measurements, log.ToString(), n1, n1Write.BinaryPath, n1Write.Metadata.DatasetSha256,
                $"Frozen N={n1} (N1). T1={t1.TimedSeconds:R} s within [10, 20]. No N2 required.",
                evidenceOutputPath, gitHead, modelPath);
        }

        // --- N2 path ---
        var n2 = NSelectionCalculator.ComputeN2(n1, t1.TimedSeconds);
        log.AppendLine($"T1 outside window; computed N2={n2}.");
        var n2Gate = NSelectionCalculator.EvaluateN2Continuation(n1, t1.TimedSeconds, n2);
        log.AppendLine(n2Gate.Reason);
        if (!n2Gate.Success)
        {
            return Finalize(
                contract, env, measurements, log.ToString(), null, null, null,
                n2Gate.Reason, evidenceOutputPath, gitHead, modelPath);
        }

        var n2Name = $"dataset-n{n2}-seed{Pcg32XshRr.ApprovedInitState}-pcg32.bin";
        Console.WriteLine($"Generating N2 dataset N={n2} from sample zero...");
        var n2Write = DeterministicNchwDatasetGenerator.WriteAtomic(datasetsDirectory, n2, n2Name);
        DeterministicNchwDatasetGenerator.LoadAndVerifyMetadata(n2Write.BinaryPath);
        var n2Dataset = FlatFloat32Dataset.Load(n2Write.BinaryPath, contract.InputElementsPerSample);

        Console.WriteLine();
        Console.WriteLine($"=== Duration estimation T2 for N2={n2} (NOT an official S1 result) ===");
        var t2 = MeasureOnce(session, contract, n2Dataset, "T2");
        measurements.Add(t2);
        log.AppendLine($"T2={t2.TimedSeconds:R} s on N={n2} sha={t2.DatasetSha256}");

        if (NSelectionCalculator.InWindow(t2.TimedSeconds))
        {
            log.AppendLine($"Freeze N2={n2}: T2 within [10, 20] s.");
            return Finalize(
                contract, env, measurements, log.ToString(), n2, n2Write.BinaryPath, n2Write.Metadata.DatasetSha256,
                $"Frozen N={n2} (N2). T2={t2.TimedSeconds:R} s within [10, 20]. No N3 permitted.",
                evidenceOutputPath, gitHead, modelPath);
        }

        return Finalize(
            contract, env, measurements, log.ToString(), null, null, null,
            $"Stop and reassess: T2={t2.TimedSeconds:R} s outside [10, 20]. No N3.",
            evidenceOutputPath, gitHead, modelPath);
    }

    private static MeasurementRecord MeasureOnce(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        string label)
    {
        // Destination buffer allocated outside timing.
        var destination = new float[checked(dataset.SampleCount * contract.OutputWidth)];
        Array.Fill(destination, float.NaN);

        Console.WriteLine($"Preparation: {PreparationDuration.TotalSeconds:0} s untimed Sequential on N={dataset.SampleCount}...");
        var prep = SequentialDurationExecutor.RunPreparation(
            session, contract, dataset, destination, PreparationDuration);
        Console.WriteLine($"  preparation done: wall={prep.Elapsed.TotalSeconds:R} s samples={prep.SamplesProcessed}");

        Console.WriteLine($"Warm-up: one full Sequential pass over N={dataset.SampleCount} (untimed)...");
        var warmSw = Stopwatch.StartNew();
        var warm = SequentialDurationExecutor.RunPass(session, contract, dataset, destination, timeIt: false);
        warmSw.Stop();
        Console.WriteLine($"  warm-up done: wall={warmSw.Elapsed.TotalSeconds:R} s samples={warm.SamplesProcessed}");

        Console.WriteLine($"Timed Execute: one Sequential pass (duration estimation only)...");
        var timed = SequentialDurationExecutor.RunPass(session, contract, dataset, destination, timeIt: true);
        Console.WriteLine($"  timed duration={timed.Elapsed.TotalSeconds:R} s");

        // Discard outputs (duration-only).
        Array.Clear(destination);

        return new MeasurementRecord
        {
            Label = label,
            SampleCount = dataset.SampleCount,
            DatasetPath = dataset.Path,
            DatasetSha256 = dataset.Sha256,
            DatasetByteLength = new FileInfo(dataset.Path).Length,
            PreparationSeconds = prep.Elapsed.TotalSeconds,
            PreparationSamplesProcessed = prep.SamplesProcessed,
            WarmupSampleCount = warm.SamplesProcessed,
            WarmupSeconds = warmSw.Elapsed.TotalSeconds,
            TimedSeconds = timed.Elapsed.TotalSeconds,
            Notes = "Duration-estimation only. Not an official S1 repetition. Outputs discarded."
        };
    }

    private static EvidencePackage Finalize(
        ModelContract contract,
        PilotEnvironmentGate.EnvironmentSnapshot env,
        List<MeasurementRecord> measurements,
        string nSelectionLog,
        int? frozenN,
        string? frozenPath,
        string? frozenSha,
        string outcome,
        string evidenceOutputPath,
        string? gitHead,
        string modelPath)
    {
        var package = new EvidencePackage
        {
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            GitHead = gitHead ?? "(unknown)",
            ModelPath = modelPath,
            ModelSha256 = contract.ModelSha256,
            OnnxRuntimeVersion = contract.OnnxRuntimeVersion,
            SessionConfiguration = contract.SessionConfiguration,
            Environment = env,
            Measurements = measurements,
            NSelectionLog = nSelectionLog,
            FrozenN = frozenN,
            FrozenDatasetPath = frozenPath,
            FrozenDatasetSha256 = frozenSha,
            Outcome = outcome,
            Disclaimer =
                "T256/T1/T2 are duration-estimation measurements for dataset-size selection only. " +
                "They are not official S1 repetitions, not performance findings, and must not enter paired Speedup aggregation. " +
                "No Concurrent/Batch strategies, B1 reference, tolerance calibration, or official campaign was executed."
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(evidenceOutputPath))!);
        File.WriteAllText(evidenceOutputPath, JsonSerializer.Serialize(package, JsonOptions));
        Console.WriteLine();
        Console.WriteLine($"Evidence written: {evidenceOutputPath}");
        Console.WriteLine($"Outcome: {outcome}");
        return package;
    }

    private static void ValidateInterface(InferenceSession session)
    {
        if (session.InputMetadata.Count != 1 || session.OutputMetadata.Count != 1)
        {
            throw new InvalidOperationException("Expected exactly one input and one output.");
        }
    }
}
