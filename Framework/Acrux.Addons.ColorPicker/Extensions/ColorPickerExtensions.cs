using System.Collections.Generic;
using Acrux.Addons;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>ColorView members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ColorViewExtensions
    {
        [ClientObsolete("Read PaletteColors (this is its default).")]
        public static readonly IList<Color> DefaultPalette = ColorView.DefaultPalette;

        [ClientObsolete("Read Color.")]
        public static string GetHexText(ColorView view) => view.HexText;
    }
}

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>ColorSlider geometry, sized to Space Engineers' slider textures as Slider's (SpaceEngineersSlider).</summary>
    public static class SpaceEngineersColorSlider
    {
        public static readonly StyledProperty<float> TrackHeightProperty =
            StyledProperty.Alias(ColorSlider.TrackHeightProperty, "SpaceEngineersColorSlider.TrackHeight");

        public static readonly StyledProperty<float> TrackInsetProperty =
            StyledProperty.Alias(ColorSlider.TrackInsetProperty, "SpaceEngineersColorSlider.TrackInset");

        public static readonly StyledProperty<float> ThumbSizeProperty =
            StyledProperty.Alias(ColorSlider.ThumbSizeProperty, "SpaceEngineersColorSlider.ThumbSize");

        public static float GetTrackHeight(ColorSlider slider) => slider.TrackHeight;
        public static void SetTrackHeight(ColorSlider slider, float value) => slider.TrackHeight = value;
        public static float GetTrackInset(ColorSlider slider) => slider.TrackInset;
        public static void SetTrackInset(ColorSlider slider, float value) => slider.TrackInset = value;
        public static float GetThumbSize(ColorSlider slider) => slider.ThumbSize;
        public static void SetThumbSize(ColorSlider slider, float value) => slider.ThumbSize = value;
    }
}
