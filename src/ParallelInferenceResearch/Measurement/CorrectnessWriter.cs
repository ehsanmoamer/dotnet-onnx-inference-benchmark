using System.Globalization;
using System.Text;
using ParallelInferenceResearch.Validation;

namespace ParallelInferenceResearch.Measurement;

public static class CorrectnessWriter
{
    public static void WriteCsv(string path, IEnumerable<ValidationReport> reports)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(reports);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var sb = new StringBuilder();
        sb.AppendLine(
            "repetition,scenario_id,status,buffer_completeness,shape_ok,all_finite,bitwise_equal," +
            "numerical_policy_applied,max_abs_diff,max_rel_diff,worst_abs_sample_index,worst_abs_class_index," +
            "failing_element_count,failing_sample_count,first_failing_sample_indices,argmax_mismatch_count," +
            "tolerance_policy_id,reference_binary_sha256,message");

        foreach (var r in reports)
        {
            sb.Append(r.Repetition).Append(',');
            sb.Append(Escape(r.ScenarioId)).Append(',');
            sb.Append(r.Status).Append(',');
            sb.Append(r.BufferCompleteness).Append(',');
            sb.Append(r.ShapeOk).Append(',');
            sb.Append(r.AllFinite).Append(',');
            sb.Append(r.BitwiseEqual).Append(',');
            sb.Append(r.NumericalPolicyApplied).Append(',');
            sb.Append(Format(r.MaxAbsDiff)).Append(',');
            sb.Append(Format(r.MaxRelDiff)).Append(',');
            sb.Append(r.WorstAbsSampleIndex).Append(',');
            sb.Append(r.WorstAbsClassIndex).Append(',');
            sb.Append(r.FailingElementCount).Append(',');
            sb.Append(r.FailingSampleCount).Append(',');
            sb.Append(Escape(string.Join(';', r.FirstFailingSampleIndices))).Append(',');
            sb.Append(r.ArgmaxMismatchCount).Append(',');
            sb.Append(Escape(r.TolerancePolicyId)).Append(',');
            sb.Append(Escape(r.ReferenceBinarySha256 ?? "")).Append(',');
            sb.Append(Escape(r.Message ?? ""));
            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static string Format(double value) =>
        double.IsNaN(value) ? "NaN" : value.ToString("G17", CultureInfo.InvariantCulture);

    private static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
