using System;
using Acrux.Controls;
using Acrux.Core;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>ProgressBar members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ProgressBarExtensions
    {
        /// <summary>The value's place between Minimum and Maximum, 0 to 1.</summary>
        [ClientObsolete("Use Percentage / 100.")]
        public static float GetFraction(this ProgressBar bar)
        {
            float range = Math.Max(bar.Minimum, bar.Maximum) - bar.Minimum;
            return range <= 0.0001f ? 0f : MathHelper.Clamp((bar.Value - bar.Minimum) / range, 0f, 1f);
        }

        [ClientObsolete("Set Value between Minimum and Maximum.")]
        public static void SetFraction(this ProgressBar bar, float fraction)
        {
            bar.Value = MathHelper.Lerp(bar.Minimum, Math.Max(bar.Minimum, bar.Maximum), MathHelper.Clamp(fraction, 0f, 1f));
        }
    }
}
