using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Controls.Primitives;
using Acrux.Layout;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>ScrollViewer members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ScrollViewerExtensions
    {
        [ClientObsolete("Set Offset.")]
        public static void ScrollTo(this ScrollViewer viewer, float horizontalOffset, float verticalOffset)
        {
            viewer.Offset = new Vector2(horizontalOffset, verticalOffset);
        }

        [ClientObsolete("Set Offset to the current Offset plus the delta.")]
        public static void ScrollBy(this ScrollViewer viewer, float horizontalDelta, float verticalDelta)
        {
            viewer.Offset += new Vector2(horizontalDelta, verticalDelta);
        }

        // ---- offsets and sizes: Avalonia's are vectors

        [ClientObsolete("Use Offset.X.")]
        public static float GetHorizontalOffset(ScrollViewer viewer) => viewer.HorizontalOffset;

        [ClientObsolete("Set Offset.")]
        public static void SetHorizontalOffset(ScrollViewer viewer, float value) => viewer.HorizontalOffset = value;

        [ClientObsolete("Use Offset.Y.")]
        public static float GetVerticalOffset(ScrollViewer viewer) => viewer.VerticalOffset;

        [ClientObsolete("Set Offset.")]
        public static void SetVerticalOffset(ScrollViewer viewer, float value) => viewer.VerticalOffset = value;

        [ClientObsolete("Use Extent.X.")]
        public static float GetExtentWidth(ScrollViewer viewer) => viewer.ExtentWidth;

        [ClientObsolete("Use Extent.Y.")]
        public static float GetExtentHeight(ScrollViewer viewer) => viewer.ExtentHeight;

        [ClientObsolete("Use Viewport.X.")]
        public static float GetViewportWidth(ScrollViewer viewer) => viewer.ViewportWidth;

        [ClientObsolete("Use Viewport.Y.")]
        public static float GetViewportHeight(ScrollViewer viewer) => viewer.ViewportHeight;

        [ClientObsolete("Use ScrollBarMaximum.X.")]
        public static float GetMaxHorizontalOffset(ScrollViewer viewer) => viewer.MaxHorizontalOffset;

        [ClientObsolete("Use ScrollBarMaximum.Y.")]
        public static float GetMaxVerticalOffset(ScrollViewer viewer) => viewer.MaxVerticalOffset;

        // ---- scrolling behaviour

        [ClientObsolete("Set HorizontalScrollBarVisibility (Disabled turns scrolling off).")]
        public static bool GetHorizontalScrollEnabled(ScrollViewer viewer) => viewer.HorizontalScrollEnabled;

        [ClientObsolete("Set HorizontalScrollBarVisibility (Disabled turns scrolling off).")]
        public static void SetHorizontalScrollEnabled(ScrollViewer viewer, bool value) => viewer.HorizontalScrollEnabled = value;

        [ClientObsolete("Set VerticalScrollBarVisibility (Disabled turns scrolling off).")]
        public static bool GetVerticalScrollEnabled(ScrollViewer viewer) => viewer.VerticalScrollEnabled;

        [ClientObsolete("Set VerticalScrollBarVisibility (Disabled turns scrolling off).")]
        public static void SetVerticalScrollEnabled(ScrollViewer viewer, bool value) => viewer.VerticalScrollEnabled = value;

        [ClientObsolete("Use SmallChange.Y.")]
        public static float GetWheelStep(ScrollViewer viewer) => viewer.WheelStep;

        [ClientObsolete("Set SmallChange.")]
        public static void SetWheelStep(ScrollViewer viewer, float value) => viewer.WheelStep = value;

        [ClientObsolete("Set IsEnabled.")]
        public static bool GetInputEnabled(ScrollViewer viewer) => viewer.InputEnabled;

        [ClientObsolete("Set IsEnabled.")]
        public static void SetInputEnabled(ScrollViewer viewer, bool value) => viewer.InputEnabled = value;

        [ClientObsolete("Call InvalidateMeasure.")]
        public static void RefreshContentLayout(this ScrollViewer viewer) => viewer.RefreshContentLayout();

        // ---- scroll bar look: style the ScrollBar parts of the template instead; these are no longer drawn

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarColors(this ScrollViewer viewer, Color trackColor, Color thumbColor) =>
            viewer.SetScrollBarColors(trackColor, thumbColor);

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<float> ScrollBarVisualWidthPixelsProperty = ScrollViewer.ScrollBarVisualWidthPixelsProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<float> ScrollBarSideMarginPixelsProperty = ScrollViewer.ScrollBarSideMarginPixelsProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<float> ScrollBarEndMarginPixelsProperty = ScrollViewer.ScrollBarEndMarginPixelsProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> ScrollBarTrackBackgroundProperty = ScrollViewer.ScrollBarTrackBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> ScrollBarThumbBackgroundProperty = ScrollViewer.ScrollBarThumbBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> VerticalScrollBarTrackBackgroundProperty = ScrollViewer.VerticalScrollBarTrackBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> VerticalScrollBarThumbBackgroundProperty = ScrollViewer.VerticalScrollBarThumbBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> HorizontalScrollBarTrackBackgroundProperty = ScrollViewer.HorizontalScrollBarTrackBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static readonly StyledProperty<BackgroundBrush> HorizontalScrollBarThumbBackgroundProperty = ScrollViewer.HorizontalScrollBarThumbBackgroundProperty;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static float GetScrollBarVisualWidthPixels(ScrollViewer viewer) => viewer.ScrollBarVisualWidthPixels;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarVisualWidthPixels(ScrollViewer viewer, float value) => viewer.ScrollBarVisualWidthPixels = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static float GetScrollBarSideMarginPixels(ScrollViewer viewer) => viewer.ScrollBarSideMarginPixels;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarSideMarginPixels(ScrollViewer viewer, float value) => viewer.ScrollBarSideMarginPixels = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static float GetScrollBarEndMarginPixels(ScrollViewer viewer) => viewer.ScrollBarEndMarginPixels;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarEndMarginPixels(ScrollViewer viewer, float value) => viewer.ScrollBarEndMarginPixels = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetScrollBarTrackBackground(ScrollViewer viewer) => viewer.ScrollBarTrackBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarTrackBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.ScrollBarTrackBackground = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetScrollBarThumbBackground(ScrollViewer viewer) => viewer.ScrollBarThumbBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetScrollBarThumbBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.ScrollBarThumbBackground = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetVerticalScrollBarTrackBackground(ScrollViewer viewer) => viewer.VerticalScrollBarTrackBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetVerticalScrollBarTrackBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.VerticalScrollBarTrackBackground = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetVerticalScrollBarThumbBackground(ScrollViewer viewer) => viewer.VerticalScrollBarThumbBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetVerticalScrollBarThumbBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.VerticalScrollBarThumbBackground = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetHorizontalScrollBarTrackBackground(ScrollViewer viewer) => viewer.HorizontalScrollBarTrackBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetHorizontalScrollBarTrackBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.HorizontalScrollBarTrackBackground = value;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static BackgroundBrush GetHorizontalScrollBarThumbBackground(ScrollViewer viewer) => viewer.HorizontalScrollBarThumbBackground;

        [ClientObsolete("Style the template's ScrollBar instead.")]
        public static void SetHorizontalScrollBarThumbBackground(ScrollViewer viewer, BackgroundBrush value) => viewer.HorizontalScrollBarThumbBackground = value;

        // ---- ScrollChanged arguments: Avalonia's carry deltas; read the ScrollViewer for the values

        [ClientObsolete("Read the ScrollViewer's Offset instead (OffsetDelta is the change).")]
        public static Vector2 GetOldOffset(ScrollChangedEventArgs args) => args.OldOffset;

        [ClientObsolete("Read the ScrollViewer's Offset instead (OffsetDelta is the change).")]
        public static Vector2 GetNewOffset(ScrollChangedEventArgs args) => args.NewOffset;

        [ClientObsolete("Read the ScrollViewer's Extent instead.")]
        public static Vector2 GetExtent(ScrollChangedEventArgs args) => args.Extent;

        [ClientObsolete("Read the ScrollViewer's Viewport instead.")]
        public static Vector2 GetViewport(ScrollChangedEventArgs args) => args.Viewport;
    }
}
