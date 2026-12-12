namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// Extracts a contiguous sample range from a row-major [N, outputWidth] logit buffer.
/// </summary>
public static class LogitPartition
{
    public static float[] Extract(
        ReadOnlySpan<float> fullLogits,
        int fullSampleCount,
        int outputWidth,
        int startSampleInclusive,
        int sampleCount)
    {
        if (outputWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(outputWidth));
        }

        if (startSampleInclusive < 0 || sampleCount <= 0 ||
            startSampleInclusive + sampleCount > fullSampleCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(startSampleInclusive),
                "Sample range is outside the buffer.");
        }

        var expectedFull = checked(fullSampleCount * outputWidth);
        if (fullLogits.Length != expectedFull)
        {
            throw new ArgumentException(
                $"Logits length {fullLogits.Length} != fullSampleCount*outputWidth ({expectedFull}).",
                nameof(fullLogits));
        }

        var length = checked(sampleCount * outputWidth);
        var slice = new float[length];
        fullLogits.Slice(startSampleInclusive * outputWidth, length).CopyTo(slice);
        return slice;
    }
}
