using ParallelInferenceResearch.Inference;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;

namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Explicit untimed B1 create/verify workflow (RD-4 / RD-8).
/// Runner preflight only loads/verifies; it never creates or regenerates B1.
/// </summary>
public static class B1ReferenceWorkflow
{
    public static OutputReferenceStore Create(
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset,
        string referenceDirectory,
        bool allowReplaceExisting,
        bool requireFrozenN480Identity = true)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        ArgumentNullException.ThrowIfNull(dataset);
        ExecutorPreconditions.RequireOnDiskDatasetIdentity(dataset);
        if (requireFrozenN480Identity &&
            (dataset.SampleCount != FrozenDatasetIdentity.SampleCount ||
             !string.Equals(dataset.Sha256, FrozenDatasetIdentity.NormativeSha256, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Official B1 reference creation requires the normative frozen N=480 dataset identity.");
        }

        approvedSession.GetOrtHandles(out var session, out var options);
        var logits = BatchSizeOneExecutor.ExecuteToNewArray(
            session,
            options,
            approvedSession.Contract,
            dataset);

        var expectations = BuildExpectations(approvedSession, dataset);
        return OutputReferenceStore.CreateOrRegenerate(
            referenceDirectory,
            logits,
            expectations,
            allowReplaceExisting);
    }

    public static OutputReferenceStore LoadVerified(
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset frozenDataset,
        string referenceDirectory)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        ArgumentNullException.ThrowIfNull(frozenDataset);
        var expectations = BuildExpectations(approvedSession, frozenDataset);
        return OutputReferenceStore.LoadVerified(referenceDirectory, expectations);
    }

    public static ReferenceIdentityExpectations BuildExpectations(
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset frozenDataset)
    {
        var contract = approvedSession.Contract;
        return new ReferenceIdentityExpectations
        {
            ModelFile = contract.ModelFileName,
            ModelSha256 = contract.ModelSha256,
            DatasetSha256 = frozenDataset.Sha256,
            SampleCount = frozenDataset.SampleCount,
            OutputWidth = contract.OutputWidth,
            DatasetSeed = FrozenDatasetIdentity.DataSeed.ToString(),
            DatasetPrngAlgorithm = FrozenDatasetIdentity.PrngAlgorithm,
            OnnxRuntimeVersion = contract.OnnxRuntimeVersion,
            DotnetRuntimeVersion = approvedSession.Snapshot.DotnetRuntimeVersion,
            ExecutionProvider = contract.ExecutionProvider,
            SessionConfiguration = contract.SessionConfiguration,
            OutputTensorName = contract.OutputName
        };
    }
}
