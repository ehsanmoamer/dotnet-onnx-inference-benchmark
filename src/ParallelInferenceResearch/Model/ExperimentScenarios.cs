namespace ParallelInferenceResearch.Model;

/// <summary>Approved eight scenarios. Do not change without researcher authorization.</summary>
public static class ExperimentScenarios
{
    public const string S1 = "S1";
    public const string C2 = "C2";
    public const string C4 = "C4";
    public const string C8 = "C8";
    public const string B1 = "B1";
    public const string B8 = "B8";
    public const string B16 = "B16";
    public const string B32 = "B32";

    public static IReadOnlyList<string> All { get; } =
    [
        S1, C2, C4, C8, B1, B8, B16, B32
    ];
}
