using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Calibration;

/// <summary>
/// Deterministic candidate-policy evaluation for calibration reporting.
/// Never freezes a production policy and never invents a selected (atol, rtol) pair.
/// </summary>
public static class CalibrationCandidateEvaluator
{
    /// <summary>
    /// Evaluate explicit candidate thresholds against candidate vs reference logits on a sample partition.
    /// Relative-difference statistics may be undefined where |r| == 0; the comparison formula is unchanged (RD-3).
    /// </summary>
    public static CalibrationObservationReport EvaluatePartition(
        string scenarioId,
        float[] candidatePartitionLogits,
        ReadOnlySpan<float> referencePartitionLogits,
        int partitionSampleCount,
        int outputWidth,
        int startSampleInclusive,
        string partitionId,
        string datasetSha256,
        string referenceBinarySha256,
        string sessionConfiguration,
        string onnxRuntimeVersion,
        string dotnetRuntimeVersion,
        IReadOnlyList<(string CandidateId, double Atol, double Rtol)> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidatePartitionLogits);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(scenarioId);

        var expected = checked(partitionSampleCount * outputWidth);
        if (candidatePartitionLogits.Length != expected || referencePartitionLogits.Length != expected)
        {
            throw new ArgumentException("Partition logit lengths do not match sampleCount*outputWidth.");
        }

        var absDiffs = new double[expected];
        double maxAbs = 0;
        double? maxRelDefined = null;
        long relUndefined = 0;

        for (var i = 0; i < expected; i++)
        {
            var x = candidatePartitionLogits[i];
            var r = referencePartitionLogits[i];
            if (!float.IsFinite(x) || !float.IsFinite(r))
            {
                throw new InvalidOperationException(
                    "Non-finite values are structural failures; calibration observation requires finite logits.");
            }

            var abs = Math.Abs((double)x - r);
            absDiffs[i] = abs;
            if (abs > maxAbs)
            {
                maxAbs = abs;
            }

            var denom = Math.Abs((double)r);
            if (denom == 0.0)
            {
                relUndefined++;
            }
            else
            {
                var rel = abs / denom;
                if (maxRelDefined is null || rel > maxRelDefined.Value)
                {
                    maxRelDefined = rel;
                }
            }
        }

        Array.Sort(absDiffs);
        var evaluations = new List<CandidatePolicyEvaluation>(candidates.Count);
        foreach (var (candidateId, atol, rtol) in candidates)
        {
            if (atol < 0 || rtol < 0 || double.IsNaN(atol) || double.IsNaN(rtol) ||
                double.IsInfinity(atol) || double.IsInfinity(rtol))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(candidates),
                    "Candidate atol/rtol must be finite and non-negative.");
            }

            long failingElements = 0;
            var failingSamples = new bool[partitionSampleCount];
            var firstFailing = new List<int>(OutputComparer.MaxFirstFailingSamples);
            for (var sample = 0; sample < partitionSampleCount; sample++)
            {
                var row = sample * outputWidth;
                for (var c = 0; c < outputWidth; c++)
                {
                    var index = row + c;
                    var x = candidatePartitionLogits[index];
                    var r = referencePartitionLogits[index];
                    // RD-3: only |x - r| <= atol + rtol * |r| (no near-zero special cases).
                    var ok = Math.Abs((double)x - r) <= atol + rtol * Math.Abs((double)r);
                    if (!ok)
                    {
                        failingElements++;
                        if (!failingSamples[sample])
                        {
                            failingSamples[sample] = true;
                            if (firstFailing.Count < OutputComparer.MaxFirstFailingSamples)
                            {
                                firstFailing.Add(startSampleInclusive + sample);
                            }
                        }
                    }
                }
            }

            var failingSampleCount = failingSamples.Count(f => f);
            evaluations.Add(new CandidatePolicyEvaluation
            {
                CandidateId = candidateId,
                Atol = atol,
                Rtol = rtol,
                FailingElementCount = failingElements,
                FailingSampleCount = failingSampleCount,
                FirstFailingSampleIndices = firstFailing,
                WouldPass = failingElements == 0
            });
        }

        return new CalibrationObservationReport
        {
            ProcedureId = SamplePartitionSpec.ProcedureId,
            PartitionId = partitionId,
            StartSampleInclusive = startSampleInclusive,
            SampleCount = partitionSampleCount,
            DatasetSha256 = datasetSha256,
            ReferenceBinarySha256 = referenceBinarySha256,
            ScenarioId = scenarioId,
            SessionConfiguration = sessionConfiguration,
            OnnxRuntimeVersion = onnxRuntimeVersion,
            DotnetRuntimeVersion = dotnetRuntimeVersion,
            MaxAbsDiff = maxAbs,
            MaxRelDiffDefined = maxRelDefined,
            RelDiffUndefinedCount = relUndefined,
            AbsP50 = PercentileSorted(absDiffs, 0.50),
            AbsP90 = PercentileSorted(absDiffs, 0.90),
            AbsP99 = PercentileSorted(absDiffs, 0.99),
            AbsP100 = absDiffs.Length == 0 ? 0 : absDiffs[^1],
            CandidateEvaluations = evaluations
        };
    }

    private static double PercentileSorted(double[] sortedAscending, double p)
    {
        if (sortedAscending.Length == 0)
        {
            return 0;
        }

        if (p <= 0)
        {
            return sortedAscending[0];
        }

        if (p >= 1)
        {
            return sortedAscending[^1];
        }

        var idx = (int)Math.Ceiling(p * sortedAscending.Length) - 1;
        if (idx < 0)
        {
            idx = 0;
        }

        if (idx >= sortedAscending.Length)
        {
            idx = sortedAscending.Length - 1;
        }

        return sortedAscending[idx];
    }
}
