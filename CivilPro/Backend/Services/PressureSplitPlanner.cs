using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CivilPro.Models;
namespace CivilPro.Services
{
    // SDK-independent planning. Existing pipes are never divided in network mode.
    public static class PressureSplitPlanner
    {
        public static void ValidateCount(int count) { if (count < 2 || count > 100) throw new ArgumentException("Choose 2–100 results."); }
        public static double[] Manual(string text, int count)
        {
            var pieces = (text ?? "").Split(';');
            if (pieces.Length != count - 1) throw new ArgumentException("Enter exactly count minus one ascending break values, separated by semicolons.");
            var result = pieces.Select(p => { double v; if (!double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out v) || double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("Invalid manual break value."); return v; }).ToArray();
            if (result.Any(v => v <= 0) || result.Zip(result.Skip(1), (a,b) => b <= a).Any(b => b)) throw new ArgumentException("Break values must be positive and strictly increasing.");
            return result;
        }
        public static int[] PipeCuts(double[] lengths, int count, PressureSplitBalance balance, string manual)
        {
            ValidateCount(count);
            if (lengths == null || lengths.Length < count || lengths.Any(l => l <= 0 || double.IsNaN(l) || double.IsInfinity(l))) throw new ArgumentException("Each result needs at least one valid pipe.");
            if (balance == PressureSplitBalance.Manual)
            {
                var values = Manual(manual, count);
                if (values.Any(v => v != Math.Truncate(v) || v >= lengths.Length)) throw new ArgumentException("Network break values are pipe ordinals (after pipe 3, etc.), below total pipe count.");
                return values.Select(v => (int)v).ToArray();
            }
            var cuts = new List<int>(); int previous = 0; double total = lengths.Sum();
            var prefix = new double[lengths.Length+1]; for (int i=0;i<lengths.Length;i++) prefix[i+1]=prefix[i]+lengths[i];
            for (int group=1;group<count;group++)
            {
                int minimum=previous+1, maximum=lengths.Length-(count-group);
                int cut = balance == PressureSplitBalance.PipeCount ? (int)((long)lengths.Length*group/count) :
                    Enumerable.Range(minimum,maximum-minimum+1).OrderBy(i=>Math.Abs(prefix[i]-total*group/count)).ThenBy(i=>i).First();
                cut=Math.Max(minimum,Math.Min(maximum,cut)); cuts.Add(cut); previous=cut;
            }
            return cuts.ToArray();
        }
        public static double[] RunCuts(double length, double[] pipeEnds, int count, PressureSplitBalance balance, string manual)
        {
            ValidateCount(count);
            if (length <= 0 || double.IsNaN(length) || double.IsInfinity(length)) throw new ArgumentException("Invalid pipe-run path length.");
            double[] cuts;
            if (balance == PressureSplitBalance.Manual) cuts=Manual(manual,count);
            else if (balance == PressureSplitBalance.Length) cuts=Enumerable.Range(1,count-1).Select(i=>length*i/count).ToArray();
            else
            {
                if (pipeEnds == null || pipeEnds.Length < count || pipeEnds.Any(d=>double.IsNaN(d)||double.IsInfinity(d))) throw new ArgumentException("Pipe-count splitting needs at least one pipe per result.");
                var ends=pipeEnds.OrderBy(v=>v).ToArray(); cuts=Enumerable.Range(1,count-1).Select(i=>ends[(int)((long)ends.Length*i/count)-1]).ToArray();
            }
            if (cuts.Any(d=>d<=0.001 || d>=length-0.001) || cuts.Zip(cuts.Skip(1),(a,b)=>b-a<=0.001).Any(v=>v)) throw new ArgumentException("Breaks must be distinct and inside the selected run, away from its endpoints.");
            return cuts;
        }
    }
}
