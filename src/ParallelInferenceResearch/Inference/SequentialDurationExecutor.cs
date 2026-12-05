using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Limited Sequential duration-estimation Execute path for WP3 (T256/T1/T2).
/// Not the official S1–B32 study runner. Outputs may be discarded after timing.
/// </summary>
public static class SequentialDurationExecutor
{
    public sealed record PassResult(TimeSpan Elapsed, int SamplesProcessed, long DestinationBytes);

    /// <summary>
    /// One Sequential pass: one <c>Run</c> per sample into a preallocated destination buffer.
    /// When <paramref name="timeIt"/> is true, only this pass is timed.
    /// </summary>
    public static PassResult RunPass(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        bool timeIt)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(destinationOutput);

        var expectedLen = checked(dataset.SampleCount * contract.OutputWidth);
        if (destinationOutput.Length < expectedLen)
        {
            throw new ArgumentException(
                $"Destination buffer length {destinationOutput.Length} < required {expectedLen}.",
                nameof(destinationOutput));
        }

        if (dataset.ElementsPerSample != contract.InputElementsPerSample)
        {
            throw new InvalidOperationException(
                $"Dataset elementsPerSample {dataset.ElementsPerSample} != contract {contract.InputElementsPerSample}.");
        }

        Stopwatch? sw = timeIt ? Stopwatch.StartNew() : null;
        try
        {
            for (var i = 0; i < dataset.SampleCount; i++)
            {
                // Tensor wrapping from contiguous sample memory is inside the timed region when timeIt.
                var sampleMemory = dataset.Values.AsMemory(
                    i * dataset.ElementsPerSample,
                    dataset.ElementsPerSample);
                var tensor = new DenseTensor<float>(
                    sampleMemory,
                    [1, contract.Channels, contract.Height, contract.Width]);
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
                    destination: destinationOutput,
                    destinationSampleOffset: i);
            }
        }
        finally
        {
            sw?.Stop();
        }

        return new PassResult(
            Elapsed: sw?.Elapsed ?? TimeSpan.Zero,
            SamplesProcessed: dataset.SampleCount,
            DestinationBytes: checked((long)expectedLen * sizeof(float)));
    }

    /// <summary>
    /// Untimed Sequential work for exactly <paramref name="duration"/> wall-clock time
    /// on the same dataset N (cycles samples as needed).
    /// </summary>
    public static PassResult RunPreparation(
        InferenceSession session,
        ModelContract contract,
        FlatFloat32Dataset dataset,
        float[] destinationOutput,
        TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        ArgumentNullException.ThrowIfNull(destinationOutput);
        var sw = Stopwatch.StartNew();
        var samples = 0;
        while (sw.Elapsed < duration)
        {
            for (var i = 0; i < dataset.SampleCount && sw.Elapsed < duration; i++)
            {
                var sampleMemory = dataset.Values.AsMemory(
                    i * dataset.ElementsPerSample,
                    dataset.ElementsPerSample);
                var tensor = new DenseTensor<float>(
                    sampleMemory,
                    [1, contract.Channels, contract.Height, contract.Width]);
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
                    destination: destinationOutput,
                    destinationSampleOffset: i);
                samples++;
            }
        }

        sw.Stop();
        return new PassResult(sw.Elapsed, samples, destinationOutput.Length * (long)sizeof(float));
    }
}
