using Acrux.Controls.Primitives;
using Acrux.Core.PropertySystem;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>Scroll bar geometry of Space Engineers' screens.</summary>
    public static class SpaceEngineersScrollBar
    {
        public static readonly StyledProperty<float> ThicknessProperty = ScrollBar.ThicknessProperty;
        public static readonly StyledProperty<float> MinimumThumbLengthProperty = ScrollBar.MinimumThumbLengthProperty;

        /// <summary>Width of a vertical bar, height of a horizontal one.</summary>
        public static float GetThickness(ScrollBar bar) => bar.Thickness;
        public static void SetThickness(ScrollBar bar, float value) => bar.Thickness = value;

        /// <summary>Shortest the thumb gets, however long the content.</summary>
        public static float GetMinimumThumbLength(ScrollBar bar) => bar.MinimumThumbLength;
        public static void SetMinimumThumbLength(ScrollBar bar, float value) => bar.MinimumThumbLength = value;
    }
}
