using System;
using System.Text.RegularExpressions;

namespace CivilPro.Models
{
    public enum XrefLayerMode { KeepLayersIntact, ResetAllLayers }
    public sealed class XrefLayerState
    {
        public bool IsOff { get; set; }
        public bool IsFrozen { get; set; }
    }
    public static class XrefLayerPolicy
    {
        // True Bind mangles each dependent-name separator to $n$. Do not
        // assume $0$: previous binds can force any non-negative integer.
        public static bool MatchesBoundName(string qualifiedName, string boundName)
        {
            if (string.IsNullOrEmpty(qualifiedName) || string.IsNullOrEmpty(boundName)) return false;
            var pattern = "^" + Regex.Escape(qualifiedName).Replace("\\|", @"\$[0-9]+\$") + "$";
            return Regex.IsMatch(boundName, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        public static XrefLayerState Desired(XrefLayerMode mode, XrefLayerState source)
        {
            if (mode != XrefLayerMode.KeepLayersIntact && mode != XrefLayerMode.ResetAllLayers) throw new ArgumentOutOfRangeException(nameof(mode));
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new XrefLayerState { IsOff = mode == XrefLayerMode.KeepLayersIntact && source.IsOff,
                IsFrozen = mode == XrefLayerMode.KeepLayersIntact && source.IsFrozen };
        }
    }
}
