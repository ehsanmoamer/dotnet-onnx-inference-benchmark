using ParallelInferenceResearch.Inference;

namespace ParallelInferenceResearch.Tests;

public class WorkloadPartitionTests
{
    [Theory]
    [InlineData(480, 2)]
    [InlineData(480, 4)]
    [InlineData(480, 8)]
    [InlineData(32, 2)]
    [InlineData(32, 4)]
    [InlineData(32, 8)]
    public void Contiguous_partitions_cover_every_sample_exactly_once(int sampleCount, int workerCount)
    {
        var ranges = WorkloadPartition.CreateContiguousPartitions(sampleCount, workerCount);
        Assert.Equal(workerCount, ranges.Length);
        Assert.All(ranges, r => Assert.Equal(sampleCount / workerCount, r.Length));
        WorkloadPartition.ValidateCoverage(ranges, sampleCount);

        // Contiguous and ordered.
        Assert.Equal(0, ranges[0].StartInclusive);
        for (var i = 1; i < ranges.Length; i++)
        {
            Assert.Equal(ranges[i - 1].EndExclusive, ranges[i].StartInclusive);
        }

        Assert.Equal(sampleCount, ranges[^1].EndExclusive);
    }

    [Fact]
    public void Non_divisible_sample_count_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            WorkloadPartition.CreateContiguousPartitions(480, 7));
    }

    [Fact]
    public void Overlapping_or_gapped_ranges_fail_validation()
    {
        Assert.Throws<InvalidOperationException>(() =>
            WorkloadPartition.ValidateCoverage(
                [new SampleRange(0, 10), new SampleRange(5, 20)],
                sampleCount: 20));

        Assert.Throws<InvalidOperationException>(() =>
            WorkloadPartition.ValidateCoverage(
                [new SampleRange(0, 10), new SampleRange(11, 20)],
                sampleCount: 20));
    }
}
