namespace ParallelInferenceResearch.Validation;

/// <summary>
/// Deferred full correctness validation against a B1 reference buffer.
/// Must not be called inside timed Execute.
/// </summary>
public static class OutputComparer
{
    public const int MaxFirstFailingSamples = 10;

    public static ValidationReport Compare(
        int repetition,
        string scenarioId,
        float[] actual,
        BufferCompleteness completeness,
        ReadOnlySpan<float> reference,
        int sampleCount,
        int outputWidth,
        TolerancePolicy policy,
        string? referenceBinarySha256)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(scenarioId);
        ArgumentNullException.ThrowIfNull(policy);

        var expectedLength = checked(sampleCount * outputWidth);
        if (completeness != BufferCompleteness.Complete)
        {
            return StructuralFail(
                repetition,
                scenarioId,
                completeness,
                shapeOk: false,
                allFinite: false,
                policy.PolicyId,
                referenceBinarySha256,
                $"Buffer completeness is {completeness}; deferred validation rejects incomplete buffers.");
        }

        if (actual.Length != expectedLength || reference.Length != expectedLength)
        {
            return StructuralFail(
                repetition,
                scenarioId,
                completeness,
                shapeOk: false,
                allFinite: false,
                policy.PolicyId,
                referenceBinarySha256,
                $"Length mismatch: actual={actual.Length}, reference={reference.Length}, expected={expectedLength}.");
        }

        var allFinite = true;
        for (var i = 0; i < actual.Length; i++)
        {
            if (!float.IsFinite(actual[i]) || !float.IsFinite(reference[i]))
            {
                allFinite = false;
                break;
            }
        }

        if (!allFinite)
        {
            return StructuralFail(
                repetition,
                scenarioId,
                completeness,
                shapeOk: true,
                allFinite: false,
                policy.PolicyId,
                referenceBinarySha256,
                "Non-finite values detected in actual or reference buffer.");
        }

        double maxAbs = 0;
        double maxRel = 0;
        var worstAbsSample = -1;
        var worstAbsClass = -1;
        long failingElements = 0;
        var failingSampleFlags = new bool[sampleCount];
        var firstFailing = new List<int>(MaxFirstFailingSamples);
        var numericalApplied = policy.TryGetThresholds(out var atol, out var rtol);

        for (var sample = 0; sample < sampleCount; sample++)
        {
            var row = sample * outputWidth;
            for (var c = 0; c < outputWidth; c++)
            {
                var index = row + c;
                var x = actual[index];
                var r = reference[index];
                var abs = Math.Abs((double)x - r);
                if (abs > maxAbs)
                {
                    maxAbs = abs;
                    worstAbsSample = sample;
                    worstAbsClass = c;
                }

                var denom = Math.Abs(r);
                if (denom > 0)
                {
                    maxRel = Math.Max(maxRel, abs / denom);
                }

                if (numericalApplied)
                {
                    var limit = atol + rtol * denom;
                    if (abs > limit)
                    {
                        failingElements++;
                        if (!failingSampleFlags[sample])
                        {
                            failingSampleFlags[sample] = true;
                            if (firstFailing.Count < MaxFirstFailingSamples)
                            {
                                firstFailing.Add(sample);
                            }
                        }
                    }
                }
            }
        }

        var failingSampleCount = 0;
        for (var i = 0; i < failingSampleFlags.Length; i++)
        {
            if (failingSampleFlags[i])
            {
                failingSampleCount++;
            }
        }

        var bitwise = maxAbs == 0.0;
        var argmaxMismatches = CountArgmaxMismatches(actual, reference, sampleCount, outputWidth);

        if (!numericalApplied)
        {
            return new ValidationReport
            {
                Repetition = repetition,
                ScenarioId = scenarioId,
                Status = ValidationStatus.PendingCalibration,
                BufferCompleteness = completeness,
                ShapeOk = true,
                AllFinite = true,
                BitwiseEqual = bitwise,
                NumericalPolicyApplied = false,
                MaxAbsDiff = maxAbs,
                MaxRelDiff = maxRel,
                WorstAbsSampleIndex = worstAbsSample,
                WorstAbsClassIndex = worstAbsClass,
                FailingElementCount = 0,
                FailingSampleCount = 0,
                FirstFailingSampleIndices = Array.Empty<int>(),
                ArgmaxMismatchCount = argmaxMismatches,
                TolerancePolicyId = policy.PolicyId,
                ReferenceBinarySha256 = referenceBinarySha256,
                Message = "Numerical tolerance is pending calibration; numerical acceptance was not applied."
            };
        }

        if (failingElements > 0)
        {
            return new ValidationReport
            {
                Repetition = repetition,
                ScenarioId = scenarioId,
                Status = ValidationStatus.InvalidNumerical,
                BufferCompleteness = completeness,
                ShapeOk = true,
                AllFinite = true,
                BitwiseEqual = bitwise,
                NumericalPolicyApplied = true,
                MaxAbsDiff = maxAbs,
                MaxRelDiff = maxRel,
                WorstAbsSampleIndex = worstAbsSample,
                WorstAbsClassIndex = worstAbsClass,
                FailingElementCount = failingElements,
                FailingSampleCount = failingSampleCount,
                FirstFailingSampleIndices = firstFailing,
                ArgmaxMismatchCount = argmaxMismatches,
                TolerancePolicyId = policy.PolicyId,
                ReferenceBinarySha256 = referenceBinarySha256,
                Message = "Common numerical acceptance policy failed."
            };
        }

        var status = (!bitwise || argmaxMismatches > 0)
            ? ValidationStatus.ValidWithDiagnosticNote
            : ValidationStatus.Valid;

        return new ValidationReport
        {
            Repetition = repetition,
            ScenarioId = scenarioId,
            Status = status,
            BufferCompleteness = completeness,
            ShapeOk = true,
            AllFinite = true,
            BitwiseEqual = bitwise,
            NumericalPolicyApplied = true,
            MaxAbsDiff = maxAbs,
            MaxRelDiff = maxRel,
            WorstAbsSampleIndex = worstAbsSample,
            WorstAbsClassIndex = worstAbsClass,
            FailingElementCount = 0,
            FailingSampleCount = 0,
            FirstFailingSampleIndices = Array.Empty<int>(),
            ArgmaxMismatchCount = argmaxMismatches,
            TolerancePolicyId = policy.PolicyId,
            ReferenceBinarySha256 = referenceBinarySha256,
            Message = null
        };
    }

    private static ValidationReport StructuralFail(
        int repetition,
        string scenarioId,
        BufferCompleteness completeness,
        bool shapeOk,
        bool allFinite,
        string policyId,
        string? referenceSha,
        string message) =>
        new()
        {
            Repetition = repetition,
            ScenarioId = scenarioId,
            Status = ValidationStatus.InvalidStructural,
            BufferCompleteness = completeness,
            ShapeOk = shapeOk,
            AllFinite = allFinite,
            BitwiseEqual = false,
            NumericalPolicyApplied = false,
            MaxAbsDiff = double.NaN,
            MaxRelDiff = double.NaN,
            WorstAbsSampleIndex = -1,
            WorstAbsClassIndex = -1,
            FailingElementCount = 0,
            FailingSampleCount = 0,
            FirstFailingSampleIndices = Array.Empty<int>(),
            ArgmaxMismatchCount = -1,
            TolerancePolicyId = policyId,
            ReferenceBinarySha256 = referenceSha,
            Message = message
        };

    private static int CountArgmaxMismatches(
        float[] actual,
        ReadOnlySpan<float> reference,
        int sampleCount,
        int outputWidth)
    {
        var mismatches = 0;
        for (var sample = 0; sample < sampleCount; sample++)
        {
            var row = sample * outputWidth;
            var aBest = 0;
            var rBest = 0;
            var aVal = actual[row];
            var rVal = reference[row];
            for (var c = 1; c < outputWidth; c++)
            {
                var av = actual[row + c];
                var rv = reference[row + c];
                if (av > aVal)
                {
                    aVal = av;
                    aBest = c;
                }

                if (rv > rVal)
                {
                    rVal = rv;
                    rBest = c;
                }
            }

            if (aBest != rBest)
            {
                mismatches++;
            }
        }

        return mismatches;
    }
}
