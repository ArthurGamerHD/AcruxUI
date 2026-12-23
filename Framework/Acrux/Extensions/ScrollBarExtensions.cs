using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Styling;

namespace Acrux.Extensions
{
    /// <summary>ScrollBar members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ScrollBarExtensions
    {
        [ClientObsolete("Style the template's Track and Thumb instead.")]
        public static readonly StyledProperty<BackgroundBrush> TrackBackgroundProperty = ScrollBar.TrackBackgroundProperty;

        [ClientObsolete("Style the template's Thumb instead.")]
        public static readonly StyledProperty<BackgroundBrush> ThumbBackgroundProperty = ScrollBar.ThumbBackgroundProperty;

        [ClientObsolete("Style the template's Track and Thumb instead.")]
        public static BackgroundBrush GetTrackBackground(ScrollBar bar) => bar.TrackBackground;

        [ClientObsolete("Style the template's Track and Thumb instead.")]
        public static void SetTrackBackground(ScrollBar bar, BackgroundBrush value) => bar.TrackBackground = value;

        [ClientObsolete("Style the template's Thumb instead.")]
        public static BackgroundBrush GetThumbBackground(ScrollBar bar) => bar.ThumbBackground;

        [ClientObsolete("Style the template's Thumb instead.")]
        public static void SetThumbBackground(ScrollBar bar, BackgroundBrush value) => bar.ThumbBackground = value;
    }

    /// <summary>Track members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class TrackExtensions
    {
        [ClientObsolete("Style the ScrollBar template's Border behind the Track instead.")]
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty = Track.BackgroundProperty;

        [ClientObsolete("Style the ScrollBar template's Border behind the Track instead.")]
        public static BackgroundBrush GetBackground(Track track) => track.Background;

        [ClientObsolete("Style the ScrollBar template's Border behind the Track instead.")]
        public static void SetBackground(Track track, BackgroundBrush value) => track.Background = value;
    }

    /// <summary>Thumb members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ThumbExtensions
    {
        [ClientObsolete("Set Background in a :pointerover style.")]
        public static readonly StyledProperty<BackgroundBrush> PointerOverBackgroundProperty = Thumb.PointerOverBackgroundProperty;

        [ClientObsolete("Set Background in a :pressed style.")]
        public static readonly StyledProperty<BackgroundBrush> PressedBackgroundProperty = Thumb.PressedBackgroundProperty;

        [ClientObsolete("Handle the DragStarted event.")]
        public static System.Action<VRageMath.Vector2> GetDragStarted(Thumb thumb) => thumb.DragStartedCallback;

        [ClientObsolete("Handle the DragStarted event.")]
        public static void SetDragStarted(Thumb thumb, System.Action<VRageMath.Vector2> value) => thumb.DragStartedCallback = value;

        [ClientObsolete("Handle the DragDelta event.")]
        public static System.Action<VRageMath.Vector2, VRageMath.Vector2> GetDragDelta(Thumb thumb) => thumb.DragDeltaCallback;

        [ClientObsolete("Handle the DragDelta event.")]
        public static void SetDragDelta(Thumb thumb, System.Action<VRageMath.Vector2, VRageMath.Vector2> value) => thumb.DragDeltaCallback = value;

        [ClientObsolete("Handle the DragCompleted event.")]
        public static System.Action GetDragCompleted(Thumb thumb) => thumb.DragCompletedCallback;

        [ClientObsolete("Handle the DragCompleted event.")]
        public static void SetDragCompleted(Thumb thumb, System.Action value) => thumb.DragCompletedCallback = value;

        [ClientObsolete("Set Background in a :pointerover style.")]
        public static BackgroundBrush GetPointerOverBackground(Thumb thumb) => thumb.PointerOverBackground;

        [ClientObsolete("Set Background in a :pointerover style.")]
        public static void SetPointerOverBackground(Thumb thumb, BackgroundBrush value) => thumb.PointerOverBackground = value;

        [ClientObsolete("Set Background in a :pressed style.")]
        public static BackgroundBrush GetPressedBackground(Thumb thumb) => thumb.PressedBackground;

        [ClientObsolete("Set Background in a :pressed style.")]
        public static void SetPressedBackground(Thumb thumb, BackgroundBrush value) => thumb.PressedBackground = value;
    }
}
