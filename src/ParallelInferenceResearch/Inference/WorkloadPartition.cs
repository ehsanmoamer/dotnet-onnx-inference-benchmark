namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Contiguous sample partitions for Concurrent scenarios.
/// Partitions cover [0, sampleCount) exactly once with no overlap.
/// </summary>
public readonly record struct SampleRange(int StartInclusive, int EndExclusive)
{
    public int Length => checked(EndExclusive - StartInclusive);

    public void Validate(int sampleCount)
    {
        if (StartInclusive < 0 || EndExclusive < StartInclusive || EndExclusive > sampleCount)
        {
            throw new InvalidOperationException(
                $"Invalid sample range [{StartInclusive}, {EndExclusive}) for sampleCount={sampleCount}.");
        }
    }
}

public static class WorkloadPartition
{
    /// <summary>
    /// Splits <paramref name="sampleCount"/> samples into <paramref name="workerCount"/> contiguous partitions.
    /// Requires <c>sampleCount % workerCount == 0</c> (approved N and worker counts).
    /// </summary>
    public static SampleRange[] CreateContiguousPartitions(int sampleCount, int workerCount)
    {
        if (sampleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        if (workerCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workerCount));
        }

        if (sampleCount % workerCount != 0)
        {
            throw new InvalidOperationException(
                $"Sample count {sampleCount} is not divisible by worker count {workerCount}; " +
                "approved Concurrent scenarios require even contiguous partitions.");
        }

        var partitionSize = sampleCount / workerCount;
        var ranges = new SampleRange[workerCount];
        for (var w = 0; w < workerCount; w++)
        {
            var start = checked(w * partitionSize);
            ranges[w] = new SampleRange(start, start + partitionSize);
        }

        ValidateCoverage(ranges, sampleCount);
        return ranges;
    }

    public static void ValidateCoverage(IReadOnlyList<SampleRange> ranges, int sampleCount)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        if (ranges.Count == 0)
        {
            throw new ArgumentException("At least one partition is required.", nameof(ranges));
        }

        var covered = new bool[sampleCount];
        foreach (var range in ranges)
        {
            range.Validate(sampleCount);
            for (var i = range.StartInclusive; i < range.EndExclusive; i++)
            {
                if (covered[i])
                {
                    throw new InvalidOperationException($"Sample {i} is assigned to more than one partition.");
                }

                covered[i] = true;
            }
        }

        for (var i = 0; i < sampleCount; i++)
        {
            if (!covered[i])
            {
                throw new InvalidOperationException($"Sample {i} is missing from all partitions.");
            }
        }
    }
}
