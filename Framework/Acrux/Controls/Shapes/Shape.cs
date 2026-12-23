using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Media;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls.Shapes
{
    /// <summary>Media.PenLineCap.</summary>
    public enum PenLineCap
    {
        Flat,
        Round,
        Square
    }

    /// <summary>Media.PenLineJoin: how a stroke's corners are drawn.</summary>
    public enum PenLineJoin
    {
        Miter,
        Bevel,
        Round
    }

    /// <summary>Base of shapes: stroked with <see cref="Stroke"/>, filled with <see cref="Fill"/> where they support it.</summary>
    public abstract class Shape : VisualElement
    {
        static Shape() { }

        public static readonly StyledProperty<BackgroundBrush> FillProperty =
            StyledProperty.Register<Shape, BackgroundBrush>(nameof(Fill), null, UiInvalidation.Render);
        public static readonly StyledProperty<BackgroundBrush> StrokeProperty =
            StyledProperty.Register<Shape, BackgroundBrush>(nameof(Stroke), null, UiInvalidation.Render);
        public static readonly StyledProperty<float> StrokeThicknessProperty =
            StyledProperty.Register<Shape, float>(nameof(StrokeThickness), 0f, UiInvalidation.Render);
        public static readonly StyledProperty<PenLineCap> StrokeLineCapProperty =
            StyledProperty.Register<Shape, PenLineCap>(nameof(StrokeLineCap), PenLineCap.Flat, UiInvalidation.Render);
        public static readonly StyledProperty<PenLineJoin> StrokeJoinProperty =
            StyledProperty.Register<Shape, PenLineJoin>(nameof(StrokeJoin), PenLineJoin.Miter, UiInvalidation.Render);
        public static readonly StyledProperty<float> StrokeMiterLimitProperty =
            StyledProperty.Register<Shape, float>(nameof(StrokeMiterLimit), 10f, UiInvalidation.Render);
        public static readonly StyledProperty<DashArray> StrokeDashArrayProperty =
            StyledProperty.Register<Shape, DashArray>(nameof(StrokeDashArray), null, UiInvalidation.Render);
        public static readonly StyledProperty<float> StrokeDashOffsetProperty =
            StyledProperty.Register<Shape, float>(nameof(StrokeDashOffset), 0f, UiInvalidation.Render);
        public static readonly StyledProperty<Stretch> StretchProperty =
            StyledProperty.Register<Shape, Stretch>(nameof(Stretch), Stretch.None, UiInvalidation.Measure | UiInvalidation.Render);

        /// <summary>The area the shape encloses (its brush's colour); null leaves it empty.</summary>
        public BackgroundBrush Fill
        {
            get { return GetValue(FillProperty); }
            set { SetValue(FillProperty, value); }
        }

        public BackgroundBrush Stroke
        {
            get { return GetValue(StrokeProperty); }
            set { SetValue(StrokeProperty, value); }
        }

        public float StrokeThickness
        {
            get { return GetValue(StrokeThicknessProperty); }
            set { SetValue(StrokeThicknessProperty, value); }
        }

        public PenLineCap StrokeLineCap
        {
            get { return GetValue(StrokeLineCapProperty); }
            set { SetValue(StrokeLineCapProperty, value); }
        }

        /// <summary>How corners are drawn: mitered (up to <see cref="StrokeMiterLimit"/>, else beveled), beveled or round.</summary>
        public PenLineJoin StrokeJoin
        {
            get { return GetValue(StrokeJoinProperty); }
            set { SetValue(StrokeJoinProperty, value); }
        }

        /// <summary>The longest miter, over the stroke's thickness; a sharper corner is beveled.</summary>
        public float StrokeMiterLimit
        {
            get { return GetValue(StrokeMiterLimitProperty); }
            set { SetValue(StrokeMiterLimitProperty, value); }
        }

        /// <summary>Dash and gap lengths in turn, in multiples of <see cref="StrokeThickness"/>; null strokes solid.</summary>
        public DashArray StrokeDashArray
        {
            get { return GetValue(StrokeDashArrayProperty); }
            set { SetValue(StrokeDashArrayProperty, value); }
        }

        /// <summary>How far into the dash pattern the stroke starts, in multiples of <see cref="StrokeThickness"/>.</summary>
        public float StrokeDashOffset
        {
            get { return GetValue(StrokeDashOffsetProperty); }
            set { SetValue(StrokeDashOffsetProperty, value); }
        }

        /// <summary>How the geometry is fitted to the bounds; None draws it in layout units from the top-left.</summary>
        public Stretch Stretch
        {
            get { return GetValue(StretchProperty); }
            set { SetValue(StretchProperty, value); }
        }

        /// <summary>The dash pattern in pixels for a stroke this wide (null when solid).</summary>
        internal float[] DashPattern(float width)
        {
            DashArray dashes = StrokeDashArray;
            if (dashes == null || dashes.Count == 0)
                return null;
            var pattern = new float[dashes.Count];
            float total = 0f;
            for (int i = 0; i < pattern.Length; i++)
            {
                pattern[i] = System.Math.Max(0f, dashes[i]) * width;
                total += pattern[i];
            }
            return total > 0f ? pattern : null;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            return Vector2.Zero;
        }
    }
}
