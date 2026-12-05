namespace ParallelInferenceResearch.Dataset;

/// <summary>
/// Approved IEEE-754 binary32 mapping from a PCG32 uint output into [-2, 2).
/// Operation order must not be algebraically rearranged.
/// </summary>
public static class ApprovedFloatMapping
{
    public const string MappingId =
        "uint-r-shift-8-mantissa-times-1over16777216-times-4-minus-2";

    /// <summary>
    /// Maps <paramref name="r"/> with the exact approved sequence:
    /// <c>mantissa = r &gt;&gt; 8; u = mantissa * (1.0f / 16777216.0f); x = (u * 4.0f) - 2.0f;</c>
    /// </summary>
    public static float Map(uint r)
    {
        uint mantissa = r >> 8;
        float u = mantissa * (1.0f / 16777216.0f);
        float x = (u * 4.0f) - 2.0f;
        return x;
    }
}
