using System.Reflection;
using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

// Milestone 1 only: load ResNet-18, inspect its interface, and run two functional
// inference checks. This program does not measure performance.

const string ModelSourceUrl =
    "https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx";
const string ModelZooPage =
    "https://github.com/onnx/models/blob/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx";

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
    var modelPath = ResolveModelPath(args);
    var fileInfo = new FileInfo(modelPath);
    var sha256 = ComputeSha256(modelPath);

    Console.WriteLine("ONNX Runtime session verification (Milestone 1)");
    Console.WriteLine("This run is a functional check. Elapsed time is not a performance result.");
    Console.WriteLine();
    Console.WriteLine($"Runtime: {Environment.Version}");
    Console.WriteLine($"ONNX Runtime: {DescribeOnnxRuntime()}");
    Console.WriteLine($"Model zoo page: {ModelZooPage}");
    Console.WriteLine($"Download URL: {ModelSourceUrl}");
    Console.WriteLine($"Model path: {fileInfo.FullName}");
    Console.WriteLine($"Model size (bytes): {fileInfo.Length}");
    Console.WriteLine($"SHA-256: {sha256}");
    Console.WriteLine();

    using var sessionOptions = CreateSessionOptions();
    PrintConfiguration(sessionOptions);

    using var session = new InferenceSession(fileInfo.FullName, sessionOptions);
    Console.WriteLine();
    PrintMetadata("Input", session.InputMetadata);
    PrintMetadata("Output", session.OutputMetadata);

    if (!ValidateInterface(session.InputMetadata, session.OutputMetadata))
    {
        return 1;
    }

    var inputName = session.InputMetadata.Keys.First();
    var outputName = session.OutputMetadata.Keys.First();
    var batch1Passed = RunFunctionalTest(session, inputName, outputName, batchSize: 1, testName: "Test A");
    var batch8Passed = RunFunctionalTest(session, inputName, outputName, batchSize: 8, testName: "Test B");

    Console.WriteLine();
    Console.WriteLine(batch1Passed && batch8Passed
        ? "Milestone 1 result: PASS"
        : "Milestone 1 result: FAIL");

    return batch1Passed && batch8Passed ? 0 : 1;
}

static SessionOptions CreateSessionOptions()
{
    var options = new SessionOptions
    {
        ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
        IntraOpNumThreads = 1,
        InterOpNumThreads = 1,
        GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
    };

    // The CPU package's default provider is CPU. This call records that choice
    // explicitly. useArena 1 is the API default, not an extra tuning sweep.
    options.AppendExecutionProvider_CPU(1);
    return options;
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
        Console.WriteLine($"  Dimensions: [{FormatDimensions(node.Dimensions)}]");
        Console.WriteLine($"  SymbolicDimensions: [{FormatSymbols(node.SymbolicDimensions)}]");
        Console.WriteLine($"  BatchDimension: {DescribeBatchDimension(node)}");
    }

    Console.WriteLine();
}

static string DescribeBatchDimension(NodeMetadata node)
{
    if (!node.IsTensor || node.Dimensions.Length == 0)
    {
        return "not a ranked tensor";
    }

    var numeric = node.Dimensions[0];
    var symbolic = BatchSymbol(node);
    return IsDynamicBatch(node)
        ? $"dynamic (numeric={numeric}, symbolic={DisplaySymbol(symbolic)})"
        : $"fixed (numeric={numeric})";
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
        ValidateTensor(
            "Input",
            inputs.Single().Value,
            expectedRank: 4,
            fixedDimensions: [3, 224, 224],
            expectedShape: "[N, 3, 224, 224]",
            failures);
        ValidateTensor(
            "Output",
            outputs.Single().Value,
            expectedRank: 2,
            fixedDimensions: [1000],
            expectedShape: "[N, 1000]",
            failures);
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
        failures.Add(
            $"{role} rank is {dimensions.Length}; expected {expectedRank} for {expectedShape}.");
        failures.Add($"{role} shape [{FormatDimensions(dimensions)}] is not compatible with {expectedShape}.");
    }
    else
    {
        for (var index = 0; index < fixedDimensions.Length; index++)
        {
            var actual = dimensions[index + 1];
            var expected = fixedDimensions[index];
            if (actual != expected)
            {
                var shown = actual < 0 ? $"dynamic ({actual})" : actual.ToString();
                failures.Add($"{role} dimension {index + 1} is {shown}; expected {expected}.");
            }
        }
    }

    if (!IsDynamicBatch(node))
    {
        var shown = dimensions.Length == 0 ? "missing" : $"fixed at {dimensions[0]}";
        failures.Add($"{role} batch dimension is {shown}; expected a dynamic batch dimension.");
    }
}

static bool IsDynamicBatch(NodeMetadata node)
{
    if (node.Dimensions.Length == 0)
    {
        return false;
    }

    return !string.IsNullOrEmpty(BatchSymbol(node)) || node.Dimensions[0] < 0;
}

static string BatchSymbol(NodeMetadata node) =>
    node.SymbolicDimensions.Length > 0 ? node.SymbolicDimensions[0] : "";

static bool RunFunctionalTest(
    InferenceSession session,
    string inputName,
    string outputName,
    int batchSize,
    string testName)
{
    Console.WriteLine($"{testName} — batch size {batchSize}");
    try
    {
        var values = CreateFunctionalInput(batchSize);
        var input = new DenseTensor<float>(values, [batchSize, 3, 224, 224]);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(inputName, input)
        };

        using var results = session.Run(inputs);
        var output = results.Single(result => result.Name == outputName).AsTensor<float>();
        var shapeMatches = output.Rank == 2
            && output.Dimensions[0] == batchSize
            && output.Dimensions[1] == 1000;
        var allFinite = true;
        foreach (var value in output)
        {
            if (!float.IsFinite(value))
            {
                allFinite = false;
                break;
            }
        }

        Console.WriteLine($"  Output name: {outputName}");
        Console.WriteLine($"  Output shape: [{string.Join(", ", output.Dimensions.ToArray())}]");
        Console.WriteLine($"  Output length: {output.Length}");
        Console.WriteLine($"  Shape check: {(shapeMatches ? "PASS" : "FAIL")}");
        Console.WriteLine($"  Finite check: {(allFinite ? "PASS" : "FAIL")}");
        var passed = shapeMatches && allFinite;
        Console.WriteLine($"  {testName}: {(passed ? "PASS" : "FAIL")}");
        return passed;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  {testName}: FAIL");
        Console.WriteLine($"  {ex.GetType().Name}: {ex.Message}");
        return false;
    }
}

// Deterministic values for this feasibility check only.
// The official experiment dataset and its seed belong to a later milestone.
static float[] CreateFunctionalInput(int batchSize)
{
    var values = new float[batchSize * 3 * 224 * 224];
    for (var i = 0; i < values.Length; i++)
    {
        var mixed = (uint)(i * 1103515245 + 12345);
        values[i] = (mixed & 0x7fffffff) / 2147483648f * 4f - 2f;
    }

    return values;
}

static string ResolveModelPath(string[] args)
{
    if (args.Length > 0)
    {
        var requested = Path.GetFullPath(args[0]);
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
        "Could not find models/resnet18-v1-7.onnx. Pass the model path as the first argument.");
}

static string ComputeSha256(string path)
{
    using var stream = File.OpenRead(path);
    var hash = SHA256.HashData(stream);
    return Convert.ToHexString(hash).ToLowerInvariant();
}

static string DescribeOnnxRuntime()
{
    var assembly = typeof(InferenceSession).Assembly;
    var informational = assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        ?.InformationalVersion;
    var version = assembly.GetName().Version?.ToString() ?? "unknown";
    return string.IsNullOrWhiteSpace(informational)
        ? version
        : $"{version} ({informational})";
}

static string FormatDimensions(int[] dimensions) =>
    dimensions.Length == 0 ? "" : string.Join(", ", dimensions);

static string FormatSymbols(string[] symbols) =>
    symbols.Length == 0 ? "" : string.Join(", ", symbols.Select(DisplaySymbol));

static string DisplaySymbol(string symbol) =>
    string.IsNullOrEmpty(symbol) ? "\"\"" : symbol;
