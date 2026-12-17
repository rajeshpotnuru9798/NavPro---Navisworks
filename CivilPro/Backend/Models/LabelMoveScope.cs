using System.Collections.Generic;

namespace CivilPro.LabelOverlap
{
    // Explicit IDs only: never expand a pipe selection to its entire network or
    // attached structures. Empty selection must never mean "whole drawing".
    public static class LabelMoveScope
    {
        public static bool Includes<T>(ISet<T> selected, T labelId, T featureId)
            => selected != null && selected.Count > 0 && (selected.Contains(labelId) || selected.Contains(featureId));
    }
}
