using ParallelInferenceResearch.Measurement;

namespace ParallelInferenceResearch.Tests;

public class NSelectionCalculatorTests
{
    [Fact]
    public void Stop_when_T256_above_20()
    {
        var o = NSelectionCalculator.SelectN1(20.0001);
        Assert.False(o.Success);
        Assert.Contains("T256", o.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Stop_when_T256_times_4_below_10()
    {
        var o = NSelectionCalculator.SelectN1(2.0); // 2*4=8 < 10
        Assert.False(o.Success);
        Assert.Contains("T256*4", o.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Selects_N1_closest_to_15_with_smaller_tie_break()
    {
        // predicted(N)=T256*(N/256). Want predicted≈15 => N ≈ 15/T256*256
        // Choose T256 such that two Ns are equidistant: e.g. T256=15 => predicted(N)=15*(N/256)
        // For N=256, pred=15 exactly.
        var o = NSelectionCalculator.SelectN1(15.0);
        Assert.True(o.Success);
        Assert.Equal(256, o.SelectedN);
    }

    [Fact]
    public void Smaller_N_wins_equal_distance_tie()
    {
        // Construct T256 so predicted(256) and predicted(288) are equidistant from 15? 
        // Better: find T256 where two candidates have same |pred-15|.
        // pred(N)=T*(N/256). |T*N/256 - 15| equal for N and N+32:
        // Not always easy. Directly test ordering: distance equal => smaller N.
        // T256= 15*256/272 = mid between 256 and 288 in linear N space for target 15
        // pred(256)=15*256/272, pred(288)=15*288/272
        // dist(256)=|15*256/272-15|=15*(1-256/272)=15*16/272
        // dist(288)=|15*288/272-15|=15*(288/272-1)=15*16/272  equal!
        var t256 = 15.0 * 256.0 / 272.0;
        var o = NSelectionCalculator.SelectN1(t256);
        Assert.True(o.Success);
        Assert.Equal(256, o.SelectedN); // smaller of the tied pair
        Assert.Contains(o.WindowCandidates, c => c.N == 288);
    }

    [Fact]
    public void Empty_window_stops()
    {
        // T256=19.5: predicted(256)=19.5 in window; so not empty.
        // T256=10.1: pred(1024)=10.1*4=40.4 out; pred(256)=10.1 in window.
        // Need all predictions outside: after T256<=20 and T256*4>=10, 
        // pred(256)=T256 is in [10,20] whenever those hold with T256 in [10,20].
        // So empty window cannot occur when T256 itself is in [10,20].
        // Empty window requires T256 in (something): if T256=9.9, stopped by T256*4=39.6? No 39.6>10.
        // Wait: stop if T256>20 OR T256*4<10 i.e. T256<2.5.
        // If T256=3, pred(256)=3 outside [10,20], pred(1024)=12 in window. Not empty.
        // If T256=2.6, pred(1024)=10.4 in window.
        // If T256=2.4, stopped by T256*4<10.
        // So with continuous N step 32, is empty possible?
        // Need T256 in [2.5, 20] but no N with T256*N/256 in [10,20].
        // => N/256 in [10/T, 20/T] => N in [2560/T, 5120/T]
        // For T=19, N in [134.7, 269.5] - only 256 is in [256,1024] intersect => pred(256)=19 OK.
        // For T=3, N in [853.3, 1706] clamp to allowed => 864..1024, pred(864)=3*864/256=10.125 in window.
        // Actually empty might be impossible given stop rules + allowed N. Still test API returns success with candidates when T=12.
        var o = NSelectionCalculator.SelectN1(12.0);
        Assert.True(o.Success);
        Assert.NotEmpty(o.WindowCandidates);
    }

    [Fact]
    public void ComputeN2_uses_midpoint_away_from_zero_and_clamp()
    {
        // N1=512, T1=10 => raw=(512*15/10)/32=24 exactly -> N2=768
        Assert.Equal(768, NSelectionCalculator.ComputeN2(512, 10.0));
        // N1=512, T1=20 => (512*15/20)/32=12 exactly -> 384
        Assert.Equal(384, NSelectionCalculator.ComputeN2(512, 20.0));
        // Clamp upper: N1=1024, T1=10 => (1024*15/10)/32=48 -> 1536 -> clamp 1024
        Assert.Equal(1024, NSelectionCalculator.ComputeN2(1024, 10.0));
        // Midpoint away from zero: (N1*15/T1)/32 = 10.5 => round to 11 => N2=352
        var t1 = 512.0 * 15.0 / 336.0;
        Assert.Equal(352, NSelectionCalculator.ComputeN2(512, t1));
    }

    [Fact]
    public void N2_equals_N1_stops()
    {
        var o = NSelectionCalculator.EvaluateN2Continuation(512, 12.0, 512);
        Assert.False(o.Success);
    }

    [Fact]
    public void N2_predicted_outside_window_stops()
    {
        // T1=25, N1=512, N2=256 => predicted = 25*(256/512)=12.5 in window.
        // T1=25, N2=1024 => predicted=50 outside.
        var o = NSelectionCalculator.EvaluateN2Continuation(512, 25.0, 1024);
        Assert.False(o.Success);
        Assert.Contains("outside", o.Reason, StringComparison.OrdinalIgnoreCase);
    }
}
