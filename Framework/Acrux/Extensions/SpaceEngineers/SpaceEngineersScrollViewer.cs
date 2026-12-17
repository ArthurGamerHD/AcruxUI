using Acrux.Core.PropertySystem;
using Acrux.Layout;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>Scroll bar geometry of Space Engineers' screens, in pixels at 1080p.</summary>
    public static class SpaceEngineersScrollViewer
    {
        /// <summary>Width of the scroll bars.</summary>
        public static readonly StyledProperty<float> ScrollerWidthPixelsProperty = ScrollViewer.ScrollerWidthPixelsProperty;

        /// <summary>Shortest the thumb gets, however long the content.</summary>
        public static readonly StyledProperty<float> ScrollBarMinimumThumbPixelsProperty = ScrollViewer.ScrollBarMinimumThumbPixelsProperty;

        public static float GetScrollerWidthPixels(ScrollViewer viewer) => viewer.ScrollerWidthPixels;
        public static void SetScrollerWidthPixels(ScrollViewer viewer, float value) => viewer.ScrollerWidthPixels = value;
        public static float GetScrollBarMinimumThumbPixels(ScrollViewer viewer) => viewer.ScrollBarMinimumThumbPixels;
        public static void SetScrollBarMinimumThumbPixels(ScrollViewer viewer, float value) => viewer.ScrollBarMinimumThumbPixels = value;
    }
}
