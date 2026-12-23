using System;
using Acrux.Controls;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Addons
{
    /// <summary>
    /// ColorSlider (Avalonia.Controls.Primitives, Avalonia.Controls.ColorPicker package): a slider for one component of a color, its track the gradient that
    /// component runs through with the others held where they are. Hue runs 0-360, saturation and value 0-100, red,
    /// green, blue and alpha 0-255. The track is drawn as solid strips (no generated texture), so it follows every
    /// change of the other components at no texture cost.
    /// </summary>
    public sealed class ColorSlider : RangeBase
    {
        static ColorSlider() { }

        // Strips across the track: one every few pixels, enough that the hue track reads as smooth.
        const float STRIP_WIDTH = 3f;
        const int MIN_STRIPS = 16;
        const int MAX_STRIPS = 120;

        Border _thumb;
        bool _syncing;

        public static readonly StyledProperty<Color> ColorProperty =
            StyledProperty.Register<ColorSlider, Color>(nameof(Color), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<HsvColor> HsvColorProperty =
            StyledProperty.Register<ColorSlider, HsvColor>(nameof(HsvColor), new HsvColor(0d, 0d, 1d),
                UiInvalidation.Render);
        public static readonly StyledProperty<ColorModel> ColorModelProperty =
            StyledProperty.Register<ColorSlider, ColorModel>(nameof(ColorModel), ColorModel.Rgba, UiInvalidation.Render);
        public static readonly StyledProperty<ColorComponent> ColorComponentProperty =
            StyledProperty.Register<ColorSlider, ColorComponent>(nameof(ColorComponent), ColorComponent.Component1,
                UiInvalidation.Render);
        /// <summary>
        /// IsPerceptive (Avalonia): the hue track shown at full saturation and value, the saturation track at full
        /// value, so they read whatever the color is (a dark or gray color would show them all but black).
        /// </summary>
        public static readonly StyledProperty<bool> IsPerceptiveProperty =
            StyledProperty.Register<ColorSlider, bool>(nameof(IsPerceptive), true, UiInvalidation.Render);
        internal static readonly StyledProperty<float> TrackHeightProperty =
            StyledProperty.Register<ColorSlider, float>(nameof(TrackHeight), 12f, UiInvalidation.Arrange);
        internal static readonly StyledProperty<float> TrackInsetProperty =
            StyledProperty.Register<ColorSlider, float>(nameof(TrackInset), 9f, UiInvalidation.Arrange);
        internal static readonly StyledProperty<float> ThumbSizeProperty =
            StyledProperty.Register<ColorSlider, float>(nameof(ThumbSize), 18f, UiInvalidation.Arrange);

        public ColorSlider()
        {
            UpdateRange();
        }

        public Color Color
        {
            get { return GetValue(ColorProperty); }
            set { SetValue(ColorProperty, value); }
        }

        public HsvColor HsvColor
        {
            get { return GetValue(HsvColorProperty); }
            set { SetValue(HsvColorProperty, value); }
        }

        public ColorModel ColorModel
        {
            get { return GetValue(ColorModelProperty); }
            set { SetValue(ColorModelProperty, value); }
        }

        public ColorComponent ColorComponent
        {
            get { return GetValue(ColorComponentProperty); }
            set { SetValue(ColorComponentProperty, value); }
        }

        public bool IsPerceptive
        {
            get { return GetValue(IsPerceptiveProperty); }
            set { SetValue(IsPerceptiveProperty, value); }
        }

        internal float TrackHeight
        {
            get { return GetValue(TrackHeightProperty); }
            set { SetValue(TrackHeightProperty, value); }
        }

        internal float TrackInset
        {
            get { return GetValue(TrackInsetProperty); }
            set { SetValue(TrackInsetProperty, value); }
        }

        internal float ThumbSize
        {
            get { return GetValue(ThumbSizeProperty); }
            set { SetValue(ThumbSizeProperty, value); }
        }

        /// <summary>ColorChanged (Avalonia): the slider was moved; <see cref="Color"/> and <see cref="HsvColor"/> hold the new color.</summary>
        public Action<Color> ColorChanged { get; set; }

        public override bool AcceptsKeyboardFocus
        {
            get { return true; }
        }

        protected override void OnApplyTemplate()
        {
            _thumb = GetTemplateChild<Border>("PART_Thumb");
            UpdateThumb();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (_syncing)
                return;
            if (property == ColorProperty)
            {
                // A color set from outside: its HSV, keeping the hue where the color has none.
                _syncing = true;
                try
                {
                    // The HSV it was given when it makes this color (the view sets both): no drift from rounding.
                    if (HsvColor.ToColor() != Color)
                        HsvColor = HsvColor.FromColor(Color, HsvColor);
                }
                finally
                {
                    _syncing = false;
                }
                UpdateValueFromColor();
            }
            else if (property == HsvColorProperty || property == ColorModelProperty || property == ColorComponentProperty)
            {
                UpdateRange();
                UpdateValueFromColor();
            }
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureStyleApplied();
            return new Vector2(Math.Min(availableSize.X, 260f), Math.Min(availableSize.Y, 28f));
        }

        protected override bool HitTestSelf(Vector2 point) { return true; }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ArrangeTemplate(bounds);
            if (_thumb == null)
                return;
            RectangleF track = TrackBounds(bounds);
            float thumb = Math.Max(1f, Math.Min(ThumbSize, bounds.Height));
            float fraction = Fraction(Value);
            _thumb.Arrange(new RectangleF(track.X + track.Width * fraction - thumb * 0.5f,
                bounds.Center.Y - thumb * 0.5f, thumb, thumb));
        }

        protected override void DrawSelf(RenderContext context)
        {
            // The gradient: the component from its minimum to its maximum, the others where they are.
            RectangleF track = TrackBounds(Bounds);
            int strips = (int)MathHelper.Clamp(track.Width / STRIP_WIDTH, MIN_STRIPS, MAX_STRIPS);
            float width = track.Width / strips;
            for (int i = 0; i < strips; i++)
            {
                float t = (i + 0.5f) / strips;
                // Each strip overlaps the next by a pixel, so no seam shows between them.
                context.Fill(new RectangleF(track.X + i * width, track.Y, width + 1f, track.Height),
                    ColorAt(MathHelper.Lerp(Minimum, EffectiveMaximum, t), true));
            }
            ArrangeChildren(Bounds);
        }

        internal override void PointerPressedCore(Vector2 point) { CommitFromPoint(point); }

        internal override void PointerMovedCore(Vector2 point, Vector2 delta)
        {
            if (IsPressed)
                CommitFromPoint(point);
        }

        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null)
                return;
            float step = Math.Max(1f, (EffectiveMaximum - Minimum) / 100f);
            if (input.IsNewKeyPressed(Key.Left) || input.IsNewKeyPressed(Key.Down))
                Commit(Value - step);
            else if (input.IsNewKeyPressed(Key.Right) || input.IsNewKeyPressed(Key.Up))
                Commit(Value + step);
            else if (input.IsNewKeyPressed(Key.Home))
                Commit(Minimum);
            else if (input.IsNewKeyPressed(Key.End))
                Commit(EffectiveMaximum);
        }

        void CommitFromPoint(Vector2 point)
        {
            RectangleF track = TrackBounds(Bounds);
            if (track.Width <= 0f)
                return;
            float fraction = MathHelper.Clamp((point.X - track.X) / track.Width, 0f, 1f);
            Commit(MathHelper.Lerp(Minimum, EffectiveMaximum, fraction));
        }

        // The user moved the slider: the color takes the new component value.
        void Commit(float value)
        {
            value = Coerce(value);
            _syncing = true;
            try
            {
                SetCurrentValue(value);
                if (ColorModel == ColorModel.Hsva && ColorComponent != ColorComponent.Alpha)
                {
                    HsvColor hsv = WithComponent(HsvColor, value);
                    HsvColor = hsv;
                    Color = hsv.ToColor();
                }
                else
                {
                    Color color = WithComponent(Color, value);
                    Color = color;
                    HsvColor = HsvColor.FromColor(color, HsvColor);
                }
            }
            finally
            {
                _syncing = false;
            }
            UpdateThumb();
            Invalidate(UiInvalidation.Render);
            Action<Color> changed = ColorChanged;
            if (changed != null)
                changed(Color);
            RaiseValueChanged(value);
        }

        void UpdateRange()
        {
            float maximum = ColorComponent == ColorComponent.Alpha || ColorModel == ColorModel.Rgba ? 255f
                : ColorComponent == ColorComponent.Component1 ? 360f : 100f;
            bool was = _syncing;
            _syncing = true;
            try
            {
                Minimum = 0f;
                Maximum = maximum;
            }
            finally
            {
                _syncing = was;
            }
        }

        void UpdateValueFromColor()
        {
            bool was = _syncing;
            _syncing = true;
            try
            {
                SetCurrentValue(ComponentOf(Color, HsvColor));
            }
            finally
            {
                _syncing = was;
            }
            UpdateThumb();
            Invalidate(UiInvalidation.Render | UiInvalidation.Arrange);
        }

        void UpdateThumb()
        {
            if (_thumb != null)
            {
                Color color = Color;
                color.A = 255;
                _thumb.Background = new SolidColorBrush(color);
            }
        }

        // The component's value in the slider's range.
        float ComponentOf(Color color, HsvColor hsv)
        {
            if (ColorComponent == ColorComponent.Alpha)
                return color.A;
            if (ColorModel == ColorModel.Hsva)
            {
                switch (ColorComponent)
                {
                    case ColorComponent.Component1:
                        return (float)hsv.H;
                    case ColorComponent.Component2:
                        return (float)(hsv.S * 100d);
                    default:
                        return (float)(hsv.V * 100d);
                }
            }
            switch (ColorComponent)
            {
                case ColorComponent.Component1:
                    return color.R;
                case ColorComponent.Component2:
                    return color.G;
                default:
                    return color.B;
            }
        }

        HsvColor WithComponent(HsvColor hsv, float value)
        {
            switch (ColorComponent)
            {
                case ColorComponent.Component1:
                    return new HsvColor(Math.Min(value, 359.999f), hsv.S, hsv.V, hsv.A);
                case ColorComponent.Component2:
                    return new HsvColor(hsv.H, value / 100d, hsv.V, hsv.A);
                case ColorComponent.Component3:
                    return new HsvColor(hsv.H, hsv.S, value / 100d, hsv.A);
                default:
                    return new HsvColor(hsv.H, hsv.S, hsv.V, value / 255d);
            }
        }

        Color WithComponent(Color color, float value)
        {
            byte b = (byte)MathHelper.Clamp((int)Math.Round(value), 0, 255);
            switch (ColorComponent)
            {
                case ColorComponent.Component1:
                    color.R = b;
                    break;
                case ColorComponent.Component2:
                    color.G = b;
                    break;
                case ColorComponent.Component3:
                    color.B = b;
                    break;
                default:
                    color.A = b;
                    break;
            }
            return color;
        }

        // The color the track shows at a component value.
        Color ColorAt(float value, bool forTrack)
        {
            if (ColorModel == ColorModel.Hsva && ColorComponent != ColorComponent.Alpha)
            {
                HsvColor hsv = HsvColor;
                if (forTrack && IsPerceptive)
                {
                    if (ColorComponent == ColorComponent.Component1)
                        hsv = new HsvColor(hsv.H, 1d, 1d, 1d);
                    else if (ColorComponent == ColorComponent.Component2)
                        hsv = new HsvColor(hsv.H, hsv.S, 1d, 1d);
                }
                Color shown = WithComponent(hsv, value).ToColor();
                shown.A = 255;
                return shown;
            }
            Color color = WithComponent(Color, value);
            if (ColorComponent != ColorComponent.Alpha)
                color.A = 255;
            return color;
        }

        float Fraction(float value)
        {
            float range = EffectiveMaximum - Minimum;
            return range <= 0.0001f ? 0f : MathHelper.Clamp((value - Minimum) / range, 0f, 1f);
        }

        RectangleF TrackBounds(RectangleF rect)
        {
            float height = Math.Max(1f, Math.Min(TrackHeight, rect.Height));
            float inset = Math.Max(0f, Math.Min(TrackInset, rect.Width * 0.5f));
            return new RectangleF(rect.X + inset, rect.Center.Y - height * 0.5f, Math.Max(1f, rect.Width - inset * 2f),
                height);
        }
    }
}
