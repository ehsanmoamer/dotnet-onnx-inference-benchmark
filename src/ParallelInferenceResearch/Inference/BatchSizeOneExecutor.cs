using Microsoft.ML.OnnxRuntime;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Untimed B1 reference / repeatability facade.
/// Delegates exclusively to <see cref="BatchStrategyExecutor"/> with batch size 1
/// (the single authoritative B1 Batch path). Not a separate inference implementation.
/// </summary>
public static class BatchSizeOneExecutor
{
    public static void ExecuteIntoBuffer(
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset,
        OfficialBufferSlot slot)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        approvedSession.GetOrtHandles(out var session, out var sessionOptions);
        ExecuteIntoBuffer(session, sessionOptions, approvedSession.Contract, dataset, slot);
    }

    public static float[] ExecuteToNewArray(
        ApprovedInferenceSession approvedSession,
        FlatFloat32Dataset dataset)
    {
        ArgumentNullException.ThrowIfNull(approvedSession);
        approvedSession.GetOrtHandles(out var session, out var sessionOptions);
        return ExecuteToNewArray(session, sessionOptions, approvedSession.Contract, dataset);
    }

    public static void ExecuteIntoBuffer(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        OfficialBufferSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        BatchStrategyExecutor.Execute(
            session,
            sessionOptions,
            contract,
            dataset,
            destinationOutput: slot.Buffer,
            batchSize: 1,
            timeIt: false,
            officialSlot: slot);
    }

    public static float[] ExecuteToNewArray(
        InferenceSession session,
        SessionOptions sessionOptions,
        ModelContract contract,
        FlatFloat32Dataset dataset)
    {
        var buffer = new float[checked(dataset.SampleCount * contract.OutputWidth)];
        Array.Fill(buffer, float.NaN);
        var slot = new OfficialBufferSlot(buffer);
        ExecuteIntoBuffer(session, sessionOptions, contract, dataset, slot);
        if (slot.Completeness != BufferCompleteness.Complete)
        {
            throw new InvalidOperationException("B1 BatchStrategyExecutor execution did not complete.");
        }

        return buffer;
    }
}
