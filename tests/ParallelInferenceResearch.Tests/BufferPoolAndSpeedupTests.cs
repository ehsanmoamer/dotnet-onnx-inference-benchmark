using ParallelInferenceResearch.Measurement;
using ParallelInferenceResearch.Model;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Tests;

public class BufferPoolAndSpeedupTests
{
    [Fact]
    public void Memory_budget_fails_closed_before_allocation()
    {
        var required = ValidationBufferPool.ComputeRequiredBytes(5, 8, 256, 1000);
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ValidationBufferPool.AllocateAndPreTouch(
                ExperimentScenarios.All,
                repetitionCount: 5,
                sampleCount: 256,
                outputWidth: 1000,
                maxValidationBufferPoolBytes: required - 1));
        Assert.Contains("exceeds", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PreTouch_fills_nan_and_slots_are_keyed()
    {
        var pool = ValidationBufferPool.AllocateAndPreTouch(
            ["S1", "B1"],
            repetitionCount: 2,
            sampleCount: 3,
            outputWidth: 4,
            maxValidationBufferPoolBytes: 10_000_000);

        var slot = pool.GetSlot(1, "B1");
        Assert.Equal(BufferCompleteness.Unused, slot.Completeness);
        Assert.All(slot.Buffer, v => Assert.True(float.IsNaN(v)));
        slot.MarkComplete();
        Assert.Equal(BufferCompleteness.Complete, slot.Completeness);
        slot.MarkPartialOrFailed();
        Assert.Equal(BufferCompleteness.PartialOrFailed, slot.Completeness);
    }

    [Fact]
    public void Paired_speedup_requires_valid_s1_and_scenario_same_repetition()
    {
        var timings = new List<RawTimingRecord>
        {
            new() { Repetition = 0, ScenarioId = "S1", ElapsedMilliseconds = 100 },
            new() { Repetition = 0, ScenarioId = "C2", ElapsedMilliseconds = 50 },
            new() { Repetition = 1, ScenarioId = "S1", ElapsedMilliseconds = 100 },
            new() { Repetition = 1, ScenarioId = "C2", ElapsedMilliseconds = 40 }
        };

        var correctness = new List<ValidationReport>
        {
            Valid(0, "S1"),
            Valid(0, "C2"),
            Valid(1, "S1"),
            Invalid(1, "C2")
        };

        var results = PairedSpeedupAggregator.Compute(timings, correctness, ["S1", "C2"]);
        var r0 = Assert.Single(results, r => r.Repetition == 0);
        Assert.True(r0.Included);
        Assert.Equal(2.0, r0.Speedup);

        var r1 = Assert.Single(results, r => r.Repetition == 1);
        Assert.False(r1.Included);
        Assert.Equal(SpeedupExclusionReason.InvalidScenario, r1.ExclusionReason);
        Assert.Contains("valid_pairs=1", PairedSpeedupAggregator.FormatExclusionSummary(results));
    }

    [Fact]
    public void Invalid_s1_excludes_all_pairs_in_repetition_without_dropping_raw_rows()
    {
        var timings = new List<RawTimingRecord>
        {
            new() { Repetition = 0, ScenarioId = "S1", ElapsedMilliseconds = 100 },
            new() { Repetition = 0, ScenarioId = "B8", ElapsedMilliseconds = 20 }
        };
        var correctness = new List<ValidationReport>
        {
            Invalid(0, "S1"),
            Valid(0, "B8")
        };

        var results = PairedSpeedupAggregator.Compute(timings, correctness, ExperimentScenarios.All.ToList());
        Assert.All(results.Where(r => r.Repetition == 0), r =>
        {
            Assert.False(r.Included);
            Assert.Equal(SpeedupExclusionReason.InvalidOrMissingS1, r.ExclusionReason);
        });
        Assert.Equal(2, timings.Count); // raw records preserved
    }

    [Fact]
    public void Deferred_runner_rejects_poisoned_slots()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pir-def-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var logits = Enumerable.Repeat(1f, 8).ToArray();
        var expectations = new ReferenceIdentityExpectations
        {
            ModelFile = "m.onnx",
            ModelSha256 = "m",
            DatasetSha256 = "d",
            SampleCount = 2,
            OutputWidth = 4,
            OnnxRuntimeVersion = "ort",
            DotnetRuntimeVersion = Environment.Version.ToString(),
            ExecutionProvider = "CPU",
            SessionConfiguration = "cfg",
            OutputTensorName = "out"
        };
        using var reference = OutputReferenceStore.CreateOrRegenerate(dir, logits, expectations, false);
        var pool = ValidationBufferPool.AllocateAndPreTouch(["S1"], 1, 2, 4, 1_000_000);
        var slot = pool.GetSlot(0, "S1");
        Array.Copy(logits, slot.Buffer, logits.Length);
        slot.MarkPartialOrFailed();

        var reports = DeferredValidationRunner.ValidatePool(
            pool, reference, TolerancePolicy.CreateFrozen("t", 0, 0));
        Assert.Equal(ValidationStatus.InvalidStructural, Assert.Single(reports).Status);
    }

    [Fact]
    public void Poisoned_buffer_cannot_become_complete_or_pass_deferred_validation()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pir-poison-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var logits = Enumerable.Repeat(1f, 8).ToArray();
        var expectations = new ReferenceIdentityExpectations
        {
            ModelFile = "m.onnx",
            ModelSha256 = "m",
            DatasetSha256 = "d",
            SampleCount = 2,
            OutputWidth = 4,
            OnnxRuntimeVersion = "ort",
            DotnetRuntimeVersion = Environment.Version.ToString(),
            ExecutionProvider = "CPU",
            SessionConfiguration = "cfg",
            OutputTensorName = "out"
        };
        using var reference = OutputReferenceStore.CreateOrRegenerate(dir, logits, expectations, false);
        var pool = ValidationBufferPool.AllocateAndPreTouch(["S1"], 1, 2, 4, 1_000_000);
        var slot = pool.GetSlot(0, "S1");
        Array.Copy(logits, slot.Buffer, logits.Length);
        slot.MarkPartialOrFailed();

        var ex = Assert.Throws<InvalidOperationException>(() => slot.MarkComplete());
        Assert.Contains("PartialOrFailed", ex.Message, StringComparison.Ordinal);
        Assert.Equal(BufferCompleteness.PartialOrFailed, slot.Completeness);

        var report = Assert.Single(
            DeferredValidationRunner.ValidatePool(pool, reference, TolerancePolicy.CreateFrozen("t", 0, 0)));
        Assert.Equal(ValidationStatus.InvalidStructural, report.Status);
        Assert.False(report.IsSummaryEligible);
    }

    private static ValidationReport Valid(int rep, string scenario) =>
        new()
        {
            Repetition = rep,
            ScenarioId = scenario,
            Status = ValidationStatus.Valid,
            BufferCompleteness = BufferCompleteness.Complete,
            ShapeOk = true,
            AllFinite = true,
            BitwiseEqual = true,
            NumericalPolicyApplied = true,
            MaxAbsDiff = 0,
            MaxRelDiff = 0,
            WorstAbsSampleIndex = -1,
            WorstAbsClassIndex = -1,
            FailingElementCount = 0,
            FailingSampleCount = 0,
            FirstFailingSampleIndices = Array.Empty<int>(),
            ArgmaxMismatchCount = 0,
            TolerancePolicyId = "t",
            ReferenceBinarySha256 = "x"
        };

    private static ValidationReport Invalid(int rep, string scenario) =>
        new()
        {
            Repetition = rep,
            ScenarioId = scenario,
            Status = ValidationStatus.InvalidNumerical,
            BufferCompleteness = BufferCompleteness.Complete,
            ShapeOk = true,
            AllFinite = true,
            BitwiseEqual = false,
            NumericalPolicyApplied = true,
            MaxAbsDiff = 1,
            MaxRelDiff = 1,
            WorstAbsSampleIndex = 0,
            WorstAbsClassIndex = 0,
            FailingElementCount = 1,
            FailingSampleCount = 1,
            FirstFailingSampleIndices = [0],
            ArgmaxMismatchCount = 0,
            TolerancePolicyId = "t",
            ReferenceBinarySha256 = "x"
        };
}
