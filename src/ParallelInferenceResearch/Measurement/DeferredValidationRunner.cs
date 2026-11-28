using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Runs full correctness validation after timed executions. Must not be called inside Stopwatch.
/// </summary>
public static class DeferredValidationRunner
{
    public static IReadOnlyList<ValidationReport> ValidatePool(
        ValidationBufferPool pool,
        OutputReferenceStore reference,
        TolerancePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(policy);

        if (pool.SampleCount != reference.SampleCount || pool.OutputWidth != reference.OutputWidth)
        {
            throw new InvalidOperationException("Pool dimensions do not match the loaded B1 reference.");
        }

        var reports = new List<ValidationReport>();
        foreach (var ((repetition, scenarioId), slot) in pool.EnumerateSlots())
        {
            reports.Add(OutputComparer.Compare(
                repetition,
                scenarioId,
                slot.Buffer,
                slot.Completeness,
                reference.Logits,
                pool.SampleCount,
                pool.OutputWidth,
                policy,
                reference.BinarySha256));
        }

        return reports;
    }
}
