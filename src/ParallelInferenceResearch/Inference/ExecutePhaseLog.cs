using System.Diagnostics;

namespace ParallelInferenceResearch.Inference;

/// <summary>
/// Diagnostic phase markers for proving timing-boundary order in tests.
/// Not used by the official benchmark campaign and not a performance metric.
/// </summary>
public enum ExecutePhase
{
    ApprovedSessionValidated = 1,
    SharedPreconditionsValidated = 2,
    PartitionSetupCompleted = 3,
    TimingStarted = 4,
    TasksScheduled = 5,
    TimedWorkCompleted = 6,
    TimingStopped = 7,
    ExecutorReturning = 8
}

public sealed class ExecutePhaseLog
{
    private readonly List<(ExecutePhase Phase, long TimestampTicks)> _entries = [];
    private readonly object _gate = new();

    public void Record(ExecutePhase phase)
    {
        lock (_gate)
        {
            _entries.Add((phase, Stopwatch.GetTimestamp()));
        }
    }

    public IReadOnlyList<(ExecutePhase Phase, long TimestampTicks)> Snapshot()
    {
        lock (_gate)
        {
            return _entries.ToArray();
        }
    }

    public void AssertOrder(params ExecutePhase[] expectedInOrder)
    {
        ArgumentNullException.ThrowIfNull(expectedInOrder);
        var snap = Snapshot();
        var index = 0;
        foreach (var expected in expectedInOrder)
        {
            while (index < snap.Count && snap[index].Phase != expected)
            {
                index++;
            }

            if (index >= snap.Count)
            {
                throw new InvalidOperationException(
                    $"Expected phase '{expected}' was not observed after prior phases. " +
                    $"Observed: {string.Join(" -> ", snap.Select(e => e.Phase))}");
            }

            index++;
        }
    }

    public bool HappenedBefore(ExecutePhase earlier, ExecutePhase later)
    {
        var snap = Snapshot();
        var iEarlier = snap.ToList().FindIndex(e => e.Phase == earlier);
        var iLater = snap.ToList().FindIndex(e => e.Phase == later);
        return iEarlier >= 0 && iLater >= 0 && iEarlier < iLater;
    }
}
