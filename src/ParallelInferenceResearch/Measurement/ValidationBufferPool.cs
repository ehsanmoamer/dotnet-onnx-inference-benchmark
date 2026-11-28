using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Option C official output buffer pool: allocate and NaN-pre-touch outside timed Execute.
/// </summary>
public sealed class ValidationBufferPool
{
    private readonly Dictionary<(int Repetition, string ScenarioId), OfficialBufferSlot> _slots;
    private readonly long _allocatedBytes;

    private ValidationBufferPool(
        IReadOnlyList<string> scenarioIds,
        int repetitionCount,
        int sampleCount,
        int outputWidth,
        long allocatedBytes,
        Dictionary<(int, string), OfficialBufferSlot> slots)
    {
        ScenarioIds = scenarioIds;
        RepetitionCount = repetitionCount;
        SampleCount = sampleCount;
        OutputWidth = outputWidth;
        _allocatedBytes = allocatedBytes;
        _slots = slots;
    }

    public IReadOnlyList<string> ScenarioIds { get; }
    public int RepetitionCount { get; }
    public int SampleCount { get; }
    public int OutputWidth { get; }
    public long AllocatedBytes => _allocatedBytes;
    public int BufferElementCount => checked(SampleCount * OutputWidth);

    public static long ComputeRequiredBytes(int repetitionCount, int scenarioCount, int sampleCount, int outputWidth)
    {
        if (repetitionCount <= 0 || scenarioCount <= 0 || sampleCount <= 0 || outputWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(repetitionCount), "All sizing arguments must be positive.");
        }

        return checked((long)repetitionCount * scenarioCount * sampleCount * outputWidth * sizeof(float));
    }

    /// <summary>
    /// Fail-closed budget check then allocate and NaN-pre-touch. Must run before preparation/warm-up.
    /// </summary>
    public static ValidationBufferPool AllocateAndPreTouch(
        IReadOnlyList<string> scenarioIds,
        int repetitionCount,
        int sampleCount,
        int outputWidth,
        long maxValidationBufferPoolBytes)
    {
        ArgumentNullException.ThrowIfNull(scenarioIds);
        if (scenarioIds.Count == 0)
        {
            throw new ArgumentException("At least one scenario id is required.", nameof(scenarioIds));
        }

        var required = ComputeRequiredBytes(repetitionCount, scenarioIds.Count, sampleCount, outputWidth);
        if (required > maxValidationBufferPoolBytes)
        {
            throw new InvalidOperationException(
                $"Validation buffer pool requires {required} bytes for " +
                $"{repetitionCount} repetitions × {scenarioIds.Count} scenarios × {sampleCount} samples × {outputWidth} floats, " +
                $"which exceeds MaxValidationBufferPoolBytes={maxValidationBufferPoolBytes}. Aborting before timed execution.");
        }

        var slots = new Dictionary<(int, string), OfficialBufferSlot>();
        var elements = checked(sampleCount * outputWidth);
        for (var rep = 0; rep < repetitionCount; rep++)
        {
            foreach (var scenario in scenarioIds)
            {
                var buffer = new float[elements];
                Array.Fill(buffer, float.NaN);
                slots[(rep, scenario)] = new OfficialBufferSlot(buffer);
            }
        }

        return new ValidationBufferPool(scenarioIds.ToArray(), repetitionCount, sampleCount, outputWidth, required, slots);
    }

    public OfficialBufferSlot GetSlot(int repetition, string scenarioId)
    {
        if (!_slots.TryGetValue((repetition, scenarioId), out var slot))
        {
            throw new KeyNotFoundException($"No official buffer for repetition={repetition}, scenario={scenarioId}.");
        }

        return slot;
    }

    public IEnumerable<KeyValuePair<(int Repetition, string ScenarioId), OfficialBufferSlot>> EnumerateSlots() =>
        _slots.OrderBy(kv => kv.Key.Repetition).ThenBy(kv => kv.Key.ScenarioId, StringComparer.Ordinal);
}

/// <summary>
/// One official (repetition, scenario) buffer with completeness metadata separate from float contents.
/// </summary>
public sealed class OfficialBufferSlot
{
    public OfficialBufferSlot(float[] buffer)
    {
        Buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        Completeness = BufferCompleteness.Unused;
    }

    public float[] Buffer { get; }
    public BufferCompleteness Completeness { get; private set; }

    /// <summary>
    /// Marks a successful full copy. Refused once the slot is <see cref="BufferCompleteness.PartialOrFailed"/>
    /// so a poisoned buffer cannot become summary-acceptable.
    /// </summary>
    public void MarkComplete()
    {
        if (Completeness == BufferCompleteness.PartialOrFailed)
        {
            throw new InvalidOperationException(
                "Official buffer is PartialOrFailed and cannot transition back to Complete.");
        }

        Completeness = BufferCompleteness.Complete;
    }

    /// <summary>
    /// Marks the buffer poisoned after a partial or failed Execute. Terminal for acceptance:
    /// deferred validation must reject it, and <see cref="MarkComplete"/> must not clear it.
    /// </summary>
    public void MarkPartialOrFailed() => Completeness = BufferCompleteness.PartialOrFailed;
}
