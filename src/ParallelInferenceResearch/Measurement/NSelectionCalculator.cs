namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Approved N-selection arithmetic for WP3. Pure functions; no timing.
/// </summary>
public static class NSelectionCalculator
{
    public const int MinN = 256;
    public const int MaxN = 1024;
    public const int Step = 32;
    public const double TargetSeconds = 15.0;
    public const double WindowMinSeconds = 10.0;
    public const double WindowMaxSeconds = 20.0;

    public sealed record Candidate(int N, double PredictedSeconds, double DistanceToTarget);

    public sealed record SelectionOutcome(
        bool Success,
        int? SelectedN,
        string Reason,
        IReadOnlyList<Candidate> WindowCandidates);

    public static IEnumerable<int> AllowedNValues()
    {
        for (var n = MinN; n <= MaxN; n += Step)
        {
            yield return n;
        }
    }

    public static double Predict(double t256Seconds, int n) =>
        t256Seconds * (n / (double)MinN);

    public static bool InWindow(double seconds) =>
        seconds >= WindowMinSeconds && seconds <= WindowMaxSeconds;

    /// <summary>
    /// Stop if T256 &gt; 20 or T256*4 &lt; 10. Otherwise select N1 with smaller-N tie-break.
    /// </summary>
    public static SelectionOutcome SelectN1(double t256Seconds)
    {
        if (t256Seconds > WindowMaxSeconds)
        {
            return new SelectionOutcome(
                false,
                null,
                $"Stop and reassess: T256={t256Seconds:R} s > {WindowMaxSeconds} s.",
                Array.Empty<Candidate>());
        }

        if (t256Seconds * 4.0 < WindowMinSeconds)
        {
            return new SelectionOutcome(
                false,
                null,
                $"Stop and reassess: T256*4={t256Seconds * 4.0:R} s < {WindowMinSeconds} s.",
                Array.Empty<Candidate>());
        }

        var candidates = new List<Candidate>();
        foreach (var n in AllowedNValues())
        {
            var predicted = Predict(t256Seconds, n);
            if (InWindow(predicted))
            {
                candidates.Add(new Candidate(n, predicted, Math.Abs(predicted - TargetSeconds)));
            }
        }

        if (candidates.Count == 0)
        {
            return new SelectionOutcome(
                false,
                null,
                "Stop and reassess: no allowed N has predicted duration within [10, 20] seconds.",
                candidates);
        }

        // Minimize |predicted-15|; on tie choose smaller N (stable sort by distance then N).
        var best = candidates
            .OrderBy(c => c.DistanceToTarget)
            .ThenBy(c => c.N)
            .First();

        return new SelectionOutcome(
            true,
            best.N,
            $"Selected N1={best.N} with predicted={best.PredictedSeconds:R} s.",
            candidates);
    }

    /// <summary>
    /// N2 = clamp(32 * round((N1 * 15 / T1) / 32), 256, 1024) with midpoint rounding away from zero.
    /// </summary>
    public static int ComputeN2(int n1, double t1Seconds)
    {
        if (n1 < MinN || n1 > MaxN || n1 % Step != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n1), "N1 must be an allowed N.");
        }

        if (t1Seconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(t1Seconds), "T1 must be positive.");
        }

        var raw = (n1 * TargetSeconds / t1Seconds) / Step;
        var rounded = Math.Round(raw, MidpointRounding.AwayFromZero);
        var n2 = (int)(Step * rounded);
        return Math.Clamp(n2, MinN, MaxN);
    }

    public static SelectionOutcome EvaluateN2Continuation(int n1, double t1Seconds, int n2)
    {
        if (n2 == n1)
        {
            return new SelectionOutcome(
                false,
                null,
                $"Stop and reassess: N2 equals N1 ({n1}).",
                Array.Empty<Candidate>());
        }

        var predictedAtN2 = t1Seconds * (n2 / (double)n1);
        if (!InWindow(predictedAtN2))
        {
            return new SelectionOutcome(
                false,
                null,
                $"Stop and reassess: predicted duration at N2={n2} is {predictedAtN2:R} s, outside [10, 20].",
                Array.Empty<Candidate>());
        }

        return new SelectionOutcome(
            true,
            n2,
            $"Continue with N2={n2}; predicted from T1={predictedAtN2:R} s.",
            Array.Empty<Candidate>());
    }
}
