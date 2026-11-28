using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Minimal execution-safety checks for copying ORT outputs into a preallocated buffer.
/// This is not the correctness acceptance test.
/// </summary>
public static class OutputCopyGuard
{
    public static void CopyVerified(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results,
        string expectedOutputName,
        int expectedBatchSize,
        int outputWidth,
        float[] destination,
        int destinationSampleOffset)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(expectedOutputName);
        ArgumentNullException.ThrowIfNull(destination);

        if (expectedBatchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedBatchSize));
        }

        if (outputWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(outputWidth));
        }

        if (destinationSampleOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationSampleOffset));
        }

        DisposableNamedOnnxValue? named = null;
        foreach (var value in results)
        {
            if (value.Name == expectedOutputName)
            {
                named = value;
                break;
            }
        }

        if (named is null)
        {
            throw new InvalidOperationException(
                $"Expected output tensor '{expectedOutputName}' was not returned by InferenceSession.Run.");
        }

        var tensor = named.AsTensor<float>();
        if (tensor.Rank != 2)
        {
            throw new InvalidOperationException(
                $"Output '{expectedOutputName}' rank is {tensor.Rank}; expected 2.");
        }

        if (tensor.Dimensions[0] != expectedBatchSize || tensor.Dimensions[1] != outputWidth)
        {
            throw new InvalidOperationException(
                $"Output '{expectedOutputName}' shape is [{tensor.Dimensions[0]}, {tensor.Dimensions[1]}]; " +
                $"expected [{expectedBatchSize}, {outputWidth}].");
        }

        var elementCount = checked(expectedBatchSize * outputWidth);
        if (tensor.Length != elementCount)
        {
            throw new InvalidOperationException(
                $"Output '{expectedOutputName}' length is {tensor.Length}; expected {elementCount}.");
        }

        var destOffset = checked(destinationSampleOffset * outputWidth);
        if (destOffset > destination.Length ||
            elementCount > destination.Length - destOffset)
        {
            throw new InvalidOperationException(
                $"Destination slice [{destOffset}, {destOffset + elementCount}) exceeds buffer length {destination.Length}.");
        }

        // Contiguous copy. DenseTensor may expose a Memory; fall back to indexer if needed.
        if (tensor is DenseTensor<float> dense && dense.Buffer.Length >= elementCount)
        {
            dense.Buffer.Span.Slice(0, elementCount).CopyTo(destination.AsSpan(destOffset, elementCount));
            return;
        }

        for (var i = 0; i < elementCount; i++)
        {
            destination[destOffset + i] = tensor.GetValue(i);
        }
    }
}
