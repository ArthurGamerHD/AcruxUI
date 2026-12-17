using System;
using Acrux.Controls;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>Slider members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class SliderExtensions
    {
        // The slider's look comes from its template parts (PART_Track, PART_Fill, PART_Thumb), styled like any Border:
        // these values are kept for old clients and no longer drawn.
        [ClientObsolete("Style the template's PART_Track instead.")]
        public static readonly StyledProperty<BackgroundBrush> TrackBackgroundProperty =
            StyledProperty.RegisterAttachedInternal<Slider, BackgroundBrush>(typeof(SliderExtensions), "TrackBackground",
                new SolidColorBrush(new Color(82, 98, 107)));

        [ClientObsolete("Style the template's PART_Fill instead.")]
        public static readonly StyledProperty<BackgroundBrush> FillBackgroundProperty =
            StyledProperty.RegisterAttachedInternal<Slider, BackgroundBrush>(typeof(SliderExtensions), "FillBackground",
                new SolidColorBrush(new Color(80, 160, 255)));

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static readonly StyledProperty<BackgroundBrush> ThumbBackgroundProperty =
            StyledProperty.RegisterAttachedInternal<Slider, BackgroundBrush>(typeof(SliderExtensions), "ThumbBackground",
                new SolidColorBrush(Color.White));

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static readonly StyledProperty<Color> ThumbShadowProperty =
            StyledProperty.RegisterAttachedInternal<Slider, Color>(typeof(SliderExtensions), "ThumbShadow",
                new Color(0, 0, 0, 90));

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static readonly StyledProperty<Vector2> ThumbShadowOffsetProperty =
            StyledProperty.RegisterAttachedInternal<Slider, Vector2>(typeof(SliderExtensions), "ThumbShadowOffset",
                new Vector2(1f, 1f));

        [ClientObsolete("Style the template's PART_Track instead.")]
        public static BackgroundBrush GetTrackBackground(Slider slider) => slider.GetValue(TrackBackgroundProperty);

        [ClientObsolete("Style the template's PART_Track instead.")]
        public static void SetTrackBackground(Slider slider, BackgroundBrush value) => slider.SetValue(TrackBackgroundProperty, value);

        [ClientObsolete("Style the template's PART_Fill instead.")]
        public static BackgroundBrush GetFillBackground(Slider slider) => slider.GetValue(FillBackgroundProperty);

        [ClientObsolete("Style the template's PART_Fill instead.")]
        public static void SetFillBackground(Slider slider, BackgroundBrush value) => slider.SetValue(FillBackgroundProperty, value);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static BackgroundBrush GetThumbBackground(Slider slider) => slider.GetValue(ThumbBackgroundProperty);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static void SetThumbBackground(Slider slider, BackgroundBrush value) => slider.SetValue(ThumbBackgroundProperty, value);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static Color GetThumbShadow(Slider slider) => slider.GetValue(ThumbShadowProperty);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static void SetThumbShadow(Slider slider, Color value) => slider.SetValue(ThumbShadowProperty, value);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static Vector2 GetThumbShadowOffset(Slider slider) => slider.GetValue(ThumbShadowOffsetProperty);

        [ClientObsolete("Style the template's PART_Thumb instead.")]
        public static void SetThumbShadowOffset(Slider slider, Vector2 value) => slider.SetValue(ThumbShadowOffsetProperty, value);

        [ClientObsolete("Bind Value instead.")]
        public static Func<float> GetValueProvider(Slider slider) => slider.ValueProvider;

        [ClientObsolete("Bind Value instead.")]
        public static void SetValueProvider(Slider slider, Func<float> value) => slider.ValueProvider = value;
    }
}
