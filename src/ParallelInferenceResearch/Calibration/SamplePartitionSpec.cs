namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// RD-1 deterministic sample-level split on the frozen N=480 dataset.
/// Partitions are complete samples only (never individual output elements).
/// </summary>
public static class SamplePartitionSpec
{
    public const int FullSampleCount = 480;

    public const int CalibrationStartInclusive = 0;
    public const int CalibrationCount = 96; // samples 0–95
    public const int CalibrationEndExclusive = CalibrationStartInclusive + CalibrationCount;

    public const int ConfirmationStartInclusive = 96;
    public const int ConfirmationCount = 384; // samples 96–479
    public const int ConfirmationEndExclusive = ConfirmationStartInclusive + ConfirmationCount;

    public const string CalibrationPartitionId = "calibration-0-95";
    public const string ConfirmationPartitionId = "confirmation-96-479";
    public const string ProcedureId = "m7-rd1-sample-partition-v1";

    static SamplePartitionSpec()
    {
        if (CalibrationCount + ConfirmationCount != FullSampleCount ||
            CalibrationEndExclusive != ConfirmationStartInclusive ||
            ConfirmationEndExclusive != FullSampleCount)
        {
            throw new InvalidOperationException("Sample partition constants are inconsistent with N=480.");
        }
    }

    public static void ValidateCoversFull(int sampleCount)
    {
        if (sampleCount != FullSampleCount)
        {
            throw new InvalidOperationException(
                $"Sample partitions apply only to frozen N={FullSampleCount}; got {sampleCount}.");
        }
    }
}
