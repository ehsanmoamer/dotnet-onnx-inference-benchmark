using System.Reflection;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Dataset;
using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

// Milestone 1 verification remains the default mode.
// Explicit reference create/regenerate and load/repeatability are separate CLI modes.
// --generate-dataset writes a synthetic dataset (WP1 infrastructure).
// --estimate-n runs WP3 Sequential duration estimation / N-selection (not an official benchmark).
// --m7-dry-run exercises M7 gates/manifests/persistence without official timed Execute.
// Official benchmarks and tolerance calibration observation execution are not authorized by default.

try
{
    return Run(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"FATAL: {ex.GetType().Name}: {ex.Message}");
    return 1;
}

static int Run(string[] args)
{
    var options = CliOptions.Parse(args);
    return options.Mode switch
    {
        AppMode.Milestone1Verify => RunMilestone1(options),
        AppMode.CreateReference => RunCreateReference(options, allowReplace: false),
        AppMode.RegenerateReference => RunCreateReference(options, allowReplace: true),
        AppMode.LoadReference => RunLoadReference(options),
        AppMode.CheckRepeatability => RunRepeatability(options),
        AppMode.GenerateDataset => RunGenerateDataset(options),
        AppMode.EstimateN => RunEstimateN(options),
        AppMode.M7DryRun => RunM7DryRun(options),
        _ => throw new InvalidOperationException($"Unknown mode {options.Mode}.")
    };
}

static int RunM7DryRun(CliOptions options)
{
    Console.WriteLine("M7 official runner dry-run (non-performance)");
    Console.WriteLine("Does NOT invoke official timed Execute, calibration observations, B1 generation, or G8 campaign.");
    Console.WriteLine();

    var repoRoot = FindRepoRoot();
    var modelPath = ResolveModelPath(options.ModelPath);
    var datasetPath = options.DatasetPath
        ?? Path.Combine(repoRoot, FrozenDatasetIdentity.DefaultRelativeBinaryPath);
    var referenceDir = options.ReferenceDirectory
        ?? Path.Combine(repoRoot, "results", "references", "b1-n480");
    var outRoot = options.OutputDirectory
        ?? Path.Combine(repoRoot, "results", "processed", "m7-dry-run");
    var readinessPath = options.EvidencePath
        ?? Path.Combine(outRoot, "g8-readiness-report.json");

    var result = OfficialBenchmarkRunner.Run(new OfficialCampaignOptions
    {
        ModelPath = modelPath,
        DatasetPath = datasetPath,
        ReferenceDirectory = referenceDir,
        RawOutputDirectory = Path.Combine(outRoot, "raw"),
        ValidationOutputDirectory = Path.Combine(outRoot, "validation"),
        ManifestOutputDirectory = Path.Combine(outRoot, "manifests"),
        FrozenTolerancePolicyPath = options.TolerancePolicyPath,
        GitHead = TryReadGitHead(repoRoot),
        DryRun = true,
        AuthorizeOfficialTimedCampaign = false,
        OperatorNotes = options.OperatorNotes
    });

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(readinessPath))!);
    File.WriteAllText(readinessPath, result.Readiness.ToJson());

    Console.WriteLine($"runId={result.RunId}");
    Console.WriteLine($"outcome={result.Outcome}");
    Console.WriteLine($"aborted={result.Aborted}");
    Console.WriteLine($"officialTimedExecuteInvoked={result.OfficialTimedExecuteInvoked}");
    Console.WriteLine($"manifestCount={result.ManifestPaths.Count}");
    Console.WriteLine($"rawPerformanceRows={result.RawPaths.Count}");
    Console.WriteLine($"readinessReport={readinessPath}");
    foreach (var note in result.DiagnosticNotes)
    {
        Console.WriteLine($"  note: {note}");
    }

    foreach (var gate in result.Readiness.Gates.Values.OrderBy(g => g.GateId))
    {
        Console.WriteLine($"  {gate.GateId}: {(gate.Passed ? "PASS" : "BLOCKED")} — {gate.Detail}");
    }

    Console.WriteLine();
    Console.WriteLine(result.Readiness.Disclaimer);
    if (result.OfficialTimedExecuteInvoked)
    {
        throw new InvalidOperationException("Dry-run incorrectly invoked official timed Execute.");
    }

    var hardGateFailed = result.Readiness.Gates.Values.Any(g =>
        (g.GateId is "G1" or "G2" or "G3") && !g.Passed);
    return hardGateFailed ? 2 : 0;
}

static int RunEstimateN(CliOptions options)
{
    Console.WriteLine("WP3 Sequential duration estimation / N-selection");
    Console.WriteLine("NOT an official S1–B32 benchmark. T256/T1/T2 are duration-estimation only.");
    Console.WriteLine();

    var modelPath = ResolveModelPath(options.ModelPath);
    var datasetsDir = options.OutputDirectory ?? Path.Combine(FindRepoRoot(), "results", "datasets");
    var pilotPath = options.DatasetPath ?? Path.Combine(datasetsDir, "pilot-256.bin");
    var evidencePath = options.EvidencePath
                       ?? Path.Combine(FindRepoRoot(), "results", "processed", "wp3-n-selection-evidence.json");

    if (!File.Exists(pilotPath))
    {
        throw new FileNotFoundException("Pilot-256 binary not found.", pilotPath);
    }

    var gitHead = TryReadGitHead(FindRepoRoot());
    try
    {
        var package = DurationEstimationOrchestrator.Run(
            modelPath,
            pilotPath,
            datasetsDir,
            evidencePath,
            gitHead);

        Console.WriteLine();
        Console.WriteLine(package.Disclaimer);
        return package.FrozenN is null ? 2 : 0;
    }
    catch (InvalidOperationException ex) when (ex.Message.StartsWith("WP3 hard-fail:", StringComparison.Ordinal))
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(evidencePath))!);
        var env = PilotEnvironmentGate.Capture();
        var failure = new
        {
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            GitHead = gitHead,
            Outcome = "Hard-fail before preparation or timing (environment preconditions).",
            Error = ex.Message,
            Environment = env,
            Disclaimer =
                "No T256/T1/T2 duration was measured. No N was frozen. " +
                "This is not an official benchmark result."
        };
        File.WriteAllText(
            evidencePath,
            System.Text.Json.JsonSerializer.Serialize(failure, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.Error.WriteLine(ex.Message);
        Console.Error.WriteLine($"Evidence written: {evidencePath}");
        return 3;
    }
}

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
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

static string? TryReadGitHead(string repoRoot)
{
    try
    {
        var headPath = Path.Combine(repoRoot, ".git", "HEAD");
        if (!File.Exists(headPath))
        {
            return null;
        }

        var head = File.ReadAllText(headPath).Trim();
        if (head.StartsWith("ref:", StringComparison.Ordinal))
        {
            var refPath = Path.Combine(repoRoot, ".git", head["ref:".Length..].Trim().Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(refPath))
            {
                return File.ReadAllText(refPath).Trim();
            }
        }

        return head;
    }
    catch
    {
        return null;
    }
}

static int RunGenerateDataset(CliOptions options)
{
    Require(options.OutputDirectory, "--out-dir");
    if (options.SampleCount is null or <= 0)
    {
        throw new ArgumentException("--sample-count must be a positive integer.");
    }

    var sampleCount = options.SampleCount.Value;
    Console.WriteLine("Deterministic dataset generation (WP1 infrastructure)");
    Console.WriteLine("This does not by itself constitute Pilot-256 research execution or an official dataset freeze.");
    Console.WriteLine($"PRNG: {Pcg32XshRr.AlgorithmId}; InitState={Pcg32XshRr.ApprovedInitState}; InitSequence={Pcg32XshRr.ApprovedInitSequence}");
    Console.WriteLine($"sampleCount={sampleCount}; elementsPerSample={DeterministicNchwDatasetGenerator.ElementsPerSample}");

    var result = DeterministicNchwDatasetGenerator.WriteAtomic(
        options.OutputDirectory!,
        sampleCount,
        binaryFileName: options.DatasetPath is null ? null : Path.GetFileName(options.DatasetPath));

    Console.WriteLine($"binary={result.BinaryPath}");
    Console.WriteLine($"sidecar={result.SidecarPath}");
    Console.WriteLine($"datasetSha256={result.Metadata.DatasetSha256}");
    Console.WriteLine($"expectedByteLength={result.Metadata.ExpectedByteLength}");
    return 0;
}

static int RunMilestone1(CliOptions options)
{
    var modelPath = ResolveModelPath(options.ModelPath);
    var fileInfo = new FileInfo(modelPath);
    var sha256 = ModelContract.ComputeSha256(modelPath);

    Console.WriteLine("ONNX Runtime session verification (Milestone 1)");
    Console.WriteLine("This run is a functional check. Elapsed time is not a performance result.");
    Console.WriteLine();
    Console.WriteLine($"Runtime: {Environment.Version}");
    Console.WriteLine($"ONNX Runtime: {ModelContract.DescribeOnnxRuntime()}");
    Console.WriteLine($"Model path: {fileInfo.FullName}");
    Console.WriteLine($"Model size (bytes): {fileInfo.Length}");
    Console.WriteLine($"SHA-256: {sha256}");
    Console.WriteLine();

    using var sessionOptions = ModelContract.CreateApprovedSessionOptions();
    PrintConfiguration(sessionOptions);

    using var session = new InferenceSession(fileInfo.FullName, sessionOptions);
    Console.WriteLine();
    PrintMetadata("Input", session.InputMetadata);
    PrintMetadata("Output", session.OutputMetadata);

    if (!ValidateInterface(session.InputMetadata, session.OutputMetadata))
    {
        return 1;
    }

    var contract = ModelContract.FromSession(fileInfo.FullName, session);
    Console.WriteLine($"Derived inputElementsPerSample: {contract.InputElementsPerSample}");
    Console.WriteLine($"Derived outputWidth: {contract.OutputWidth}");
    Console.WriteLine();

    var batch1Passed = RunFunctionalTest(session, contract, batchSize: 1, testName: "Test A");
    var batch8Passed = RunFunctionalTest(session, contract, batchSize: 8, testName: "Test B");

    Console.WriteLine();
    Console.WriteLine(batch1Passed && batch8Passed
        ? "Milestone 1 result: PASS"
        : "Milestone 1 result: FAIL");
    Console.WriteLine();
    Console.WriteLine("Correctness infrastructure notes:");
    Console.WriteLine("  Full correctness validation is deferred and outside timed Execute.");
    Console.WriteLine("  OutputCopyGuard is a timed-path safety copy helper, not the acceptance test.");
    Console.WriteLine("  TolerancePolicy is pending calibration (atol/rtol unset).");
    Console.WriteLine("  Explicit reference modes: --create-reference | --regenerate-reference | --load-reference | --check-repeatability");

    return batch1Passed && batch8Passed ? 0 : 1;
}

static int RunCreateReference(CliOptions options, bool allowReplace)
{
    Require(options.DatasetPath, "--dataset");
    Require(options.ReferenceDirectory, "--reference-dir");

    var modelPath = ResolveModelPath(options.ModelPath);
    using var approved = ApprovedInferenceSession.Create(modelPath);
    approved.GetOrtHandles(out var session, out _);
    if (!ValidateInterface(session.InputMetadata, session.OutputMetadata))
    {
        return 1;
    }

    // Prefer frozen identity gate when the caller points at the normative N=480 file.
    FlatFloat32Dataset dataset;
    if (string.Equals(
            Path.GetFileName(options.DatasetPath),
            Path.GetFileName(FrozenDatasetIdentity.DefaultRelativeBinaryPath),
            StringComparison.OrdinalIgnoreCase))
    {
        dataset = FrozenDatasetIdentity.LoadAndRequire(
            options.DatasetPath!,
            approved.Contract.InputElementsPerSample).Dataset;
    }
    else
    {
        dataset = FlatFloat32Dataset.Load(options.DatasetPath!, approved.Contract.InputElementsPerSample);
        ExecutorPreconditions.RequireOnDiskDatasetIdentity(dataset);
    }

    Console.WriteLine($"Creating B1 reference from dataset SHA-256={dataset.Sha256}, N={dataset.SampleCount}");
    Console.WriteLine("This is an explicit untimed operation. It is not an official benchmark.");
    Console.WriteLine(allowReplace
        ? "Regenerate mode: explicit replacement authorized by CLI flag only."
        : "Create mode: will refuse to overwrite an existing valid reference.");

    var requireFrozen = string.Equals(
        Path.GetFileName(options.DatasetPath),
        Path.GetFileName(FrozenDatasetIdentity.DefaultRelativeBinaryPath),
        StringComparison.OrdinalIgnoreCase);
    using var store = B1ReferenceWorkflow.Create(
        approved,
        dataset,
        options.ReferenceDirectory!,
        allowReplaceExisting: allowReplace,
        requireFrozenN480Identity: requireFrozen);

    Console.WriteLine($"Reference written. binaryFile={store.Metadata.BinaryFile}");
    Console.WriteLine($"binarySha256={store.BinarySha256}");
    Console.WriteLine($"manifest={Path.Combine(store.DirectoryPath, OutputReferenceStore.ManifestFileName)}");
    return 0;
}

static int RunLoadReference(CliOptions options)
{
    Require(options.DatasetPath, "--dataset");
    Require(options.ReferenceDirectory, "--reference-dir");

    var modelPath = ResolveModelPath(options.ModelPath);
    using var approved = ApprovedInferenceSession.Create(modelPath);
    FlatFloat32Dataset dataset;
    if (string.Equals(
            Path.GetFileName(options.DatasetPath),
            Path.GetFileName(FrozenDatasetIdentity.DefaultRelativeBinaryPath),
            StringComparison.OrdinalIgnoreCase))
    {
        dataset = FrozenDatasetIdentity.LoadAndRequire(
            options.DatasetPath!,
            approved.Contract.InputElementsPerSample).Dataset;
    }
    else
    {
        dataset = FlatFloat32Dataset.Load(options.DatasetPath!, approved.Contract.InputElementsPerSample);
    }

    using var store = B1ReferenceWorkflow.LoadVerified(approved, dataset, options.ReferenceDirectory!);
    Console.WriteLine("Reference load: PASS");
    Console.WriteLine($"binarySha256={store.BinarySha256}");
    Console.WriteLine($"sampleCount={store.SampleCount}");
    Console.WriteLine($"outputWidth={store.OutputWidth}");
    return 0;
}

static int RunRepeatability(CliOptions options)
{
    Require(options.DatasetPath, "--dataset");
    Require(options.ReferenceDirectory, "--reference-dir");

    var modelPath = ResolveModelPath(options.ModelPath);
    using var approved = ApprovedInferenceSession.Create(modelPath);
    var dataset = FlatFloat32Dataset.Load(options.DatasetPath!, approved.Contract.InputElementsPerSample);

    using var store = B1ReferenceWorkflow.LoadVerified(approved, dataset, options.ReferenceDirectory!);

    // Independent untimed B1 into a throwaway buffer — never compare the store to itself.
    var candidate = BatchSizeOneExecutor.ExecuteToNewArray(approved, dataset);
    var policy = TolerancePolicy.Pending;
    if (options.Atol is not null && options.Rtol is not null)
    {
        // Optional probe values for development only; official freeze remains pending.
        policy = TolerancePolicy.CreateFrozen("cli-probe-not-official", options.Atol.Value, options.Rtol.Value);
        Console.WriteLine("WARNING: Using CLI probe atol/rtol. This is not an official frozen policy.");
    }

    var report = OutputComparer.Compare(
        repetition: -1,
        scenarioId: ExperimentScenarios.B1,
        actual: candidate,
        completeness: BufferCompleteness.Complete,
        reference: store.Logits,
        sampleCount: store.SampleCount,
        outputWidth: store.OutputWidth,
        policy: policy,
        referenceBinarySha256: store.BinarySha256);

    Console.WriteLine($"Repeatability status: {report.Status}");
    Console.WriteLine($"maxAbsDiff={report.MaxAbsDiff}");
    Console.WriteLine($"bitwiseEqual={report.BitwiseEqual}");
    Console.WriteLine($"argmaxMismatchCount={report.ArgmaxMismatchCount}");
    if (report.Message is not null)
    {
        Console.WriteLine(report.Message);
    }

    if (!policy.IsFrozen)
    {
        Console.WriteLine("Numerical acceptance not applied because TolerancePolicy is pending calibration.");
        // Structural completeness of the independent run is still required.
        return report.ShapeOk && report.AllFinite && report.BufferCompleteness == BufferCompleteness.Complete
            ? 0
            : 1;
    }

    return report.IsSummaryEligible ? 0 : 1;
}

static void Require(string? value, string name)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        throw new ArgumentException($"Missing required argument {name}.");
    }
}

static void PrintConfiguration(SessionOptions options)
{
    Console.WriteLine("Session configuration:");
    Console.WriteLine($"  ExecutionMode: {options.ExecutionMode}");
    Console.WriteLine($"  IntraOpNumThreads: {options.IntraOpNumThreads}");
    Console.WriteLine($"  InterOpNumThreads: {options.InterOpNumThreads}");
    Console.WriteLine($"  GraphOptimizationLevel: {options.GraphOptimizationLevel}");
    Console.WriteLine("  ExecutionProvider: CPU (AppendExecutionProvider_CPU, useArena=1)");
    Console.WriteLine("  GPU providers: none");
}

static void PrintMetadata(string role, IReadOnlyDictionary<string, NodeMetadata> metadata)
{
    Console.WriteLine($"{role} metadata:");
    foreach (var (name, node) in metadata)
    {
        Console.WriteLine($"  Name: {name}");
        Console.WriteLine($"  ElementType: {node.ElementType.FullName}");
        Console.WriteLine($"  ElementDataType: {node.ElementDataType}");
        Console.WriteLine($"  IsTensor: {node.IsTensor}");
        Console.WriteLine($"  Dimensions: [{string.Join(", ", node.Dimensions)}]");
        Console.WriteLine($"  SymbolicDimensions: [{string.Join(", ", node.SymbolicDimensions.Select(s => string.IsNullOrEmpty(s) ? "\"\"" : s))}]");
    }

    Console.WriteLine();
}

static bool ValidateInterface(
    IReadOnlyDictionary<string, NodeMetadata> inputs,
    IReadOnlyDictionary<string, NodeMetadata> outputs)
{
    var failures = new List<string>();
    if (inputs.Count != 1 || outputs.Count != 1)
    {
        failures.Add(
            $"Expected exactly one input and one output; found {inputs.Count} input(s) and {outputs.Count} output(s).");
    }
    else
    {
        ValidateTensor("Input", inputs.Single().Value, 4, [3, 224, 224], "[N, 3, 224, 224]", failures);
        ValidateTensor("Output", outputs.Single().Value, 2, [1000], "[N, 1000]", failures);
    }

    if (failures.Count == 0)
    {
        Console.WriteLine("Interface validation: PASS");
        Console.WriteLine();
        return true;
    }

    Console.WriteLine("Interface validation: FAIL");
    foreach (var failure in failures)
    {
        Console.WriteLine($"  {failure}");
    }

    Console.WriteLine("Inference was not run.");
    return false;
}

static void ValidateTensor(
    string role,
    NodeMetadata node,
    int expectedRank,
    int[] fixedDimensions,
    string expectedShape,
    List<string> failures)
{
    if (!node.IsTensor)
    {
        failures.Add($"{role} is not a tensor.");
    }

    if (node.ElementType != typeof(float))
    {
        failures.Add($"{role} element type is {node.ElementType.FullName}; expected System.Single (float32).");
    }

    var dimensions = node.Dimensions;
    if (dimensions.Length != expectedRank)
    {
        failures.Add($"{role} rank is {dimensions.Length}; expected {expectedRank} for {expectedShape}.");
        failures.Add($"{role} shape [{string.Join(", ", dimensions)}] is not compatible with {expectedShape}.");
    }
    else
    {
        for (var index = 0; index < fixedDimensions.Length; index++)
        {
            var actual = dimensions[index + 1];
            var expected = fixedDimensions[index];
            if (actual != expected)
            {
                failures.Add($"{role} dimension {index + 1} is {actual}; expected {expected}.");
            }
        }
    }

    var symbolic = node.SymbolicDimensions.Length > 0 ? node.SymbolicDimensions[0] : "";
    var dynamicBatch = !string.IsNullOrEmpty(symbolic) || (dimensions.Length > 0 && dimensions[0] < 0);
    if (!dynamicBatch)
    {
        failures.Add($"{role} batch dimension is fixed; expected a dynamic batch dimension.");
    }
}

static bool RunFunctionalTest(InferenceSession session, ModelContract contract, int batchSize, string testName)
{
    Console.WriteLine($"{testName} — batch size {batchSize}");
    try
    {
        var values = CreateFunctionalInput(batchSize, contract.InputElementsPerSample);
        var input = new DenseTensor<float>(values, [batchSize, contract.Channels, contract.Height, contract.Width]);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(contract.InputName, input)
        };

        using var results = session.Run(inputs);
        var destination = new float[batchSize * contract.OutputWidth];
        Array.Fill(destination, float.NaN);
        OutputCopyGuard.CopyVerified(
            results,
            contract.OutputName,
            expectedBatchSize: batchSize,
            outputWidth: contract.OutputWidth,
            destination: destination,
            destinationSampleOffset: 0);

        var allFinite = destination.All(float.IsFinite);
        Console.WriteLine($"  Output name: {contract.OutputName}");
        Console.WriteLine($"  Output length: {destination.Length}");
        Console.WriteLine($"  CopyGuard + shape: PASS");
        Console.WriteLine($"  Finite check: {(allFinite ? "PASS" : "FAIL")}");
        Console.WriteLine($"  {testName}: {(allFinite ? "PASS" : "FAIL")}");
        return allFinite;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  {testName}: FAIL");
        Console.WriteLine($"  {ex.GetType().Name}: {ex.Message}");
        return false;
    }
}

static float[] CreateFunctionalInput(int batchSize, int elementsPerSample)
{
    var values = new float[batchSize * elementsPerSample];
    for (var i = 0; i < values.Length; i++)
    {
        var mixed = (uint)(i * 1103515245 + 12345);
        values[i] = (mixed & 0x7fffffff) / 2147483648f * 4f - 2f;
    }

    return values;
}

static string ResolveModelPath(string? explicitPath)
{
    if (!string.IsNullOrWhiteSpace(explicitPath))
    {
        var requested = Path.GetFullPath(explicitPath);
        if (!File.Exists(requested))
        {
            throw new FileNotFoundException("The model path argument does not exist.", requested);
        }

        return requested;
    }

    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        var candidate = Path.Combine(directory.FullName, "models", "resnet18-v1-7.onnx");
        if (File.Exists(candidate))
        {
            return Path.GetFullPath(candidate);
        }
    }

    throw new FileNotFoundException(
        "Could not find models/resnet18-v1-7.onnx. Pass --model <path>.");
}

enum AppMode
{
    Milestone1Verify,
    CreateReference,
    RegenerateReference,
    LoadReference,
    CheckRepeatability,
    GenerateDataset,
    EstimateN,
    M7DryRun
}

sealed class CliOptions
{
    public AppMode Mode { get; init; } = AppMode.Milestone1Verify;
    public string? ModelPath { get; init; }
    public string? DatasetPath { get; init; }
    public string? ReferenceDirectory { get; init; }
    public string? OutputDirectory { get; init; }
    public string? EvidencePath { get; init; }
    public string? TolerancePolicyPath { get; init; }
    public string? OperatorNotes { get; init; }
    public int? SampleCount { get; init; }
    public double? Atol { get; init; }
    public double? Rtol { get; init; }

    public static CliOptions Parse(string[] args)
    {
        var mode = AppMode.Milestone1Verify;
        string? model = null;
        string? dataset = null;
        string? referenceDir = null;
        string? outputDir = null;
        string? evidencePath = null;
        string? tolerancePolicyPath = null;
        string? operatorNotes = null;
        int? sampleCount = null;
        double? atol = null;
        double? rtol = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--create-reference":
                    mode = AppMode.CreateReference;
                    break;
                case "--regenerate-reference":
                    mode = AppMode.RegenerateReference;
                    break;
                case "--load-reference":
                    mode = AppMode.LoadReference;
                    break;
                case "--check-repeatability":
                    mode = AppMode.CheckRepeatability;
                    break;
                case "--generate-dataset":
                    mode = AppMode.GenerateDataset;
                    break;
                case "--estimate-n":
                    mode = AppMode.EstimateN;
                    break;
                case "--m7-dry-run":
                    mode = AppMode.M7DryRun;
                    break;
                case "--model":
                    model = RequireValue(args, ref i, arg);
                    break;
                case "--dataset":
                    dataset = RequireValue(args, ref i, arg);
                    break;
                case "--reference-dir":
                    referenceDir = RequireValue(args, ref i, arg);
                    break;
                case "--out-dir":
                    outputDir = RequireValue(args, ref i, arg);
                    break;
                case "--evidence":
                    evidencePath = RequireValue(args, ref i, arg);
                    break;
                case "--tolerance-policy":
                    tolerancePolicyPath = RequireValue(args, ref i, arg);
                    break;
                case "--operator-notes":
                    operatorNotes = RequireValue(args, ref i, arg);
                    break;
                case "--sample-count":
                    sampleCount = int.Parse(RequireValue(args, ref i, arg));
                    break;
                case "--atol":
                    atol = double.Parse(RequireValue(args, ref i, arg));
                    break;
                case "--rtol":
                    rtol = double.Parse(RequireValue(args, ref i, arg));
                    break;
                case "--help":
                case "-h":
                    PrintHelp();
                    Environment.Exit(0);
                    break;
                default:
                    if (!arg.StartsWith('-') && model is null && mode == AppMode.Milestone1Verify)
                    {
                        model = arg;
                    }
                    else
                    {
                        throw new ArgumentException($"Unknown argument: {arg}");
                    }

                    break;
            }
        }

        return new CliOptions
        {
            Mode = mode,
            ModelPath = model,
            DatasetPath = dataset,
            ReferenceDirectory = referenceDir,
            OutputDirectory = outputDir,
            EvidencePath = evidencePath,
            TolerancePolicyPath = tolerancePolicyPath,
            OperatorNotes = operatorNotes,
            SampleCount = sampleCount,
            Atol = atol,
            Rtol = rtol
        };
    }

    private static string RequireValue(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"Missing value for {name}.");
        }

        index++;
        return args[index];
    }

    private static void PrintHelp()
    {
        Console.WriteLine("ParallelInferenceResearch");
        Console.WriteLine("  (default)                 Milestone 1 model verification");
        Console.WriteLine("  --create-reference        Explicit B1 reference creation");
        Console.WriteLine("  --regenerate-reference    Explicit B1 reference replacement");
        Console.WriteLine("  --load-reference          Fail-closed reference load");
        Console.WriteLine("  --check-repeatability     Independent B1 vs stored reference");
        Console.WriteLine("  --generate-dataset        Write deterministic float32 NCHW dataset + sidecar");
        Console.WriteLine("  --estimate-n              WP3 Sequential duration estimation / N-selection (not official benchmark)");
        Console.WriteLine("  --m7-dry-run              M7 structural dry-run (no official timed Execute / no G8 campaign)");
        Console.WriteLine("  --model <path>            ONNX model path");
        Console.WriteLine("  --dataset <path>          Existing float32 NCHW dataset file (or Pilot-256 path for --estimate-n)");
        Console.WriteLine("  --reference-dir <path>    Directory for reference-b1 artifacts");
        Console.WriteLine("  --out-dir <path>          Output directory for --generate-dataset / datasets dir for --estimate-n / M7 dry-run");
        Console.WriteLine("  --evidence <path>         Evidence JSON path for --estimate-n or G8 readiness for --m7-dry-run");
        Console.WriteLine("  --tolerance-policy <path> Frozen tolerance policy JSON (load/verify only)");
        Console.WriteLine("  --operator-notes <text>   Optional operator environment notes (RD-7)");
        Console.WriteLine("  --sample-count <n>        Sample count for --generate-dataset");
        Console.WriteLine("  --atol / --rtol           Optional probe values for repeatability only");
    }
}
