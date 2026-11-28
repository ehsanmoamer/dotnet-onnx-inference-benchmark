using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Batch-size-1 runner used for explicit B1 reference generation and untimed repeatability.
/// Not a full benchmark strategy suite.
/// </summary>
public static class BatchSizeOneExecutor
{
    public static void ExecuteIntoBuffer(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        OfficialBufferSlot slot)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(slot);

        try
        {
            for (var i = 0; i < dataset.SampleCount; i++)
            {
                var sample = dataset.GetSample(i).ToArray();
                var tensor = new DenseTensor<float>(sample, [1, contract.Channels, contract.Height, contract.Width]);
                var inputs = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor(contract.InputName, tensor)
                };

                using var results = session.Run(inputs);
                OutputCopyGuard.CopyVerified(
                    results,
                    contract.OutputName,
                    expectedBatchSize: 1,
                    outputWidth: contract.OutputWidth,
                    destination: slot.Buffer,
                    destinationSampleOffset: i);
            }

            slot.MarkComplete();
        }
        catch
        {
            slot.MarkPartialOrFailed();
            throw;
        }
    }

    public static float[] ExecuteToNewArray(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset)
    {
        var buffer = new float[checked(dataset.SampleCount * contract.OutputWidth)];
        Array.Fill(buffer, float.NaN);
        var slot = new OfficialBufferSlot(buffer);
        ExecuteIntoBuffer(session, contract, dataset, slot);
        if (slot.Completeness != BufferCompleteness.Complete)
        {
            throw new InvalidOperationException("Batch-size-1 execution did not complete.");
        }

        return buffer;
    }
}
