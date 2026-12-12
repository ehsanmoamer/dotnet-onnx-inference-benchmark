using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Sealed official Session+options pairing. Only <see cref="Create"/> may construct instances.
/// Owns and disposes both <see cref="InferenceSession"/> and <see cref="SessionOptions"/> exactly once
/// (Session before Options). Does not claim native ORT settings can be inspected after construction.
/// </summary>
public sealed class ApprovedInferenceSession : IDisposable
{
    private readonly InferenceSession _session;
    private readonly SessionOptions _sessionOptions;
    private bool _disposed;

    private ApprovedInferenceSession(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        ApprovedSessionConfigurationSnapshot snapshot)
    {
        _session = session;
        _sessionOptions = sessionOptions;
        Contract = contract;
        Snapshot = snapshot;
    }

    public ModelContract Contract { get; }
    public ApprovedSessionConfigurationSnapshot Snapshot { get; }

    /// <summary>
    /// Factory-only creation: create approved options, validate once, construct Session with those options.
    /// </summary>
    public static ApprovedInferenceSession Create(string modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            throw new ArgumentException("Model path is required.", nameof(modelPath));
        }

        var fullPath = Path.GetFullPath(modelPath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("ONNX model file not found.", fullPath);
        }

        SessionOptions? options = null;
        InferenceSession? session = null;
        try
        {
            options = ModelContract.CreateApprovedSessionOptions();
            ExecutorPreconditions.ValidateApprovedSessionOptions(options);
            session = new InferenceSession(fullPath, options);
            var contract = ModelContract.FromSession(fullPath, session);
            var snapshot = new ApprovedSessionConfigurationSnapshot
            {
                ExecutionMode = options.ExecutionMode,
                IntraOpNumThreads = options.IntraOpNumThreads,
                InterOpNumThreads = options.InterOpNumThreads,
                GraphOptimizationLevel = options.GraphOptimizationLevel,
                ExecutionProviderIdentity = contract.ExecutionProvider,
                ApprovedConfigurationText = ExecutorPreconditions.ApprovedSessionConfiguration,
                ModelPath = contract.ModelPath,
                ModelSha256 = contract.ModelSha256,
                OnnxRuntimeVersion = contract.OnnxRuntimeVersion,
                DotnetRuntimeVersion = Environment.Version.ToString()
            };
            var wrapper = new ApprovedInferenceSession(session, options, contract, snapshot);
            session = null;
            options = null;
            return wrapper;
        }
        finally
        {
            session?.Dispose();
            options?.Dispose();
        }
    }

    /// <summary>
    /// Internal unwrap for official executors that still operate on ORT types.
    /// Not a public dual-parameter API; callers cannot supply a foreign Session/options pair.
    /// </summary>
    internal void GetOrtHandles(out InferenceSession session, out SessionOptions sessionOptions)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        session = _session;
        sessionOptions = _sessionOptions;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        // Dispose Session before SessionOptions (ORT C# usage ownership pattern).
        _session.Dispose();
        _sessionOptions.Dispose();
    }
}
