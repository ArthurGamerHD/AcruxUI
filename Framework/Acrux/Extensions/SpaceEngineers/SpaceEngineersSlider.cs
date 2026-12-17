using Acrux.Controls;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>
    /// Slider geometry for themes drawn from textures, as Space Engineers' (Keen's framed rail over the whole control,
    /// with the thumb running inside it). Set them in a style: &lt;Setter Property="SpaceEngineersSlider.ThumbSize" .../&gt;.
    /// </summary>
    public static class SpaceEngineersSlider
    {
        /// <summary>Height of the groove the thumb travels along.</summary>
        public static readonly StyledProperty<float> TrackHeightProperty = Attach("TrackHeight", 6f);

        /// <summary>Distance from each end of the slider to where the thumb's travel starts.</summary>
        public static readonly StyledProperty<float> TrackInsetProperty = Attach("TrackInset", 12f);

        /// <summary>Height the track is drawn at, when it differs from TrackHeight (negative: TrackHeight).</summary>
        public static readonly StyledProperty<float> TrackVisualHeightProperty = Attach("TrackVisualHeight", -1f);

        /// <summary>Inset the track is drawn at, when it differs from TrackInset (negative: TrackInset).</summary>
        public static readonly StyledProperty<float> TrackVisualInsetProperty = Attach("TrackVisualInset", -1f);

        public static readonly StyledProperty<float> ThumbSizeProperty = Attach("ThumbSize", 16f);

        public static float GetTrackHeight(Slider slider) => slider.GetValue(TrackHeightProperty);
        public static void SetTrackHeight(Slider slider, float value) => slider.SetValue(TrackHeightProperty, value);
        public static float GetTrackInset(Slider slider) => slider.GetValue(TrackInsetProperty);
        public static void SetTrackInset(Slider slider, float value) => slider.SetValue(TrackInsetProperty, value);
        public static float GetTrackVisualHeight(Slider slider) => slider.GetValue(TrackVisualHeightProperty);
        public static void SetTrackVisualHeight(Slider slider, float value) => slider.SetValue(TrackVisualHeightProperty, value);
        public static float GetTrackVisualInset(Slider slider) => slider.GetValue(TrackVisualInsetProperty);
        public static void SetTrackVisualInset(Slider slider, float value) => slider.SetValue(TrackVisualInsetProperty, value);
        public static float GetThumbSize(Slider slider) => slider.GetValue(ThumbSizeProperty);
        public static void SetThumbSize(Slider slider, float value) => slider.SetValue(ThumbSizeProperty, value);

        // The bare name stays a style alias, so styles written before the move keep working.
        static StyledProperty<float> Attach(string name, float defaultValue) =>
            StyledProperty.Alias(
                StyledProperty.RegisterAttached<Slider, float>(typeof(SpaceEngineersSlider), name, defaultValue,
                    UiInvalidation.Arrange),
                name);
    }
}
