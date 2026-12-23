using System;
using System.Collections.Generic;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Media;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls.Shapes
{
    /// <summary>
    /// Draws a <see cref="Geometry"/>: its figures filled with <see cref="Shape.Fill"/> (even-odd, an open figure
    /// filled as if closed) and stroked with <see cref="Shape.Stroke"/> on top (a closed figure's stroke closes
    /// too). Painted in its colours into a generated texture, drawn at the bounds; the geometry's units are the
    /// layout's, from the bounds' top-left.
    /// </summary>
    public sealed class Path : Shape
    {
        static Path()
        {
            StylePropertyRegistry.Global.RegisterType<Path>(nameof(Path));
        }

        // Sub-rows sampled per pixel row for the fill's coverage (its edges' anti-aliasing).
        const int FILL_SUBSAMPLES = 4;

        static int _nextTextureId;
        readonly int _textureId = System.Threading.Interlocked.Increment(ref _nextTextureId);
        IDynamicTexture _texture;
        IDynamicTextureFactory _factory;
        Geometry _paintedData;
        Vector2I _paintedSize;
        float _paintedThickness;
        Color _paintedStroke;
        Color _paintedFill;
        string _paintedPen;
        bool _painted;

        public static readonly StyledProperty<Geometry> DataProperty =
            StyledProperty.Register<Path, Geometry>(nameof(Data), null, UiInvalidation.Measure | UiInvalidation.Render);

        public Geometry Data
        {
            get { return GetValue(DataProperty); }
            set { SetValue(DataProperty, value); }
        }

        protected override void DrawSelf(RenderContext context)
        {
            bool stroked = Stroke != null && StrokeThickness > 0f;
            bool filled = Fill != null;
            if (Data == null || !stroked && !filled ||
                Bounds.Width <= 0f || Bounds.Height <= 0f || context.DynamicTextures == null)
                return;
            Vector2I requested = new Vector2I(
                Math.Max(1, (int)Math.Ceiling(Bounds.Width * context.RenderScaling)),
                Math.Max(1, (int)Math.Ceiling(Bounds.Height * context.RenderScaling)));
            Vector2I size = context.DynamicTextures.FitToSupportedSize(requested);
            if (size.X <= 0 || size.Y <= 0) return;
            if (_texture == null || !ReferenceEquals(_factory, context.DynamicTextures) || _texture.Size != size)
            {
                DisposeTexture();
                _factory = context.DynamicTextures;
                _texture = _factory.Create("AcruxPath_" + _textureId, size);
            }
            if (_texture == null || !_texture.IsAvailable) return;

            float thickness = stroked ? StrokeThickness * context.RenderScaling : 0f;
            Color stroke = stroked ? Stroke.FallbackColor : Color.Transparent;
            Color fill = filled ? Fill.FallbackColor : Color.Transparent;
            float[] dashes = stroked ? DashPattern(1f) : null;
            // Everything else the pixels depend on, as one key.
            string pen = Stretch + "|" + StrokeLineCap + "|" + StrokeJoin + "|" + StrokeMiterLimit + "|" + StrokeDashOffset + "|" +
                         (dashes == null ? "" : string.Join(",", dashes)) + "|" + Bounds.Width + "x" + Bounds.Height;
            if (!_painted || !ReferenceEquals(_paintedData, Data) || !_paintedSize.Equals(size) ||
                Math.Abs(_paintedThickness - thickness) > .01f || _paintedStroke != stroke || _paintedFill != fill ||
                _paintedPen != pen)
            {
                // Geometry units to layout units (the stretch), then to texture pixels.
                float fitX = size.X / (float)requested.X, fitY = size.Y / (float)requested.Y;
                Vector2 pixels = new Vector2(context.RenderScaling * fitX, context.RenderScaling * fitY);
                GeometryFigure[] figures = Transform(Data.TransformedFigures, StretchTransform(Bounds.Size), pixels);
                float lineWidth = Math.Max(1f, thickness * Math.Min(fitX, fitY));
                float[] dashPixels = stroked ? DashPattern(lineWidth) : null;
                float dashOffset = StrokeDashOffset * lineWidth;
                PenLineCap cap = StrokeLineCap;
                PenLineJoin join = StrokeJoin;
                float miterLimit = StrokeMiterLimit;
                _texture.Update(canvas =>
                {
                    canvas.Clear(Color.Transparent);
                    if (filled && fill.A > 0)
                        FillFigures(canvas, figures, Vector2.One, fill);
                    if (stroked && stroke.A > 0)
                    {
                        var polylines = new List<KeyValuePair<Vector2[], bool>>(figures.Length);
                        foreach (var figure in figures)
                            polylines.Add(new KeyValuePair<Vector2[], bool>(figure.Points, figure.IsClosed));
                        StrokeRasterizer.Stroke(canvas, polylines, lineWidth, cap, join, miterLimit, dashPixels, dashOffset, stroke);
                    }
                });
                _paintedPen = pen;
                _paintedData = Data;
                _paintedSize = size;
                _paintedThickness = thickness;
                _paintedStroke = stroke;
                _paintedFill = fill;
                _painted = true;
            }
            // Painted in its own colours: drawn untinted.
            context.DrawTexture(_texture.Source, Bounds, Color.White);
        }

        /// <summary>
        /// Avalonia's Shape sizing: with Stretch None, the geometry's right and bottom; otherwise the geometry's size
        /// (plus the stroke) scaled to fit the space as the stretch says.
        /// </summary>
        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            RectangleF? bounds = GeometryBounds();
            if (bounds == null)
                return Vector2.Zero;
            RectangleF box = bounds.Value;
            float stroke = Stroke != null ? Math.Max(0f, StrokeThickness) : 0f;
            if (Stretch == Stretch.None)
                return new Vector2(Math.Max(0f, box.Right), Math.Max(0f, box.Bottom));
            Vector2 natural = new Vector2(box.Width + stroke, box.Height + stroke);
            Vector2 space = new Vector2(float.IsInfinity(availableSize.X) ? natural.X : availableSize.X,
                float.IsInfinity(availableSize.Y) ? natural.Y : availableSize.Y);
            Vector2 scale = StretchScale(new Vector2(box.Width, box.Height), space - new Vector2(stroke));
            return new Vector2(box.Width * scale.X + stroke, box.Height * scale.Y + stroke);
        }

        RectangleF? GeometryBounds()
        {
            if (Data == null)
                return null;
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (var figure in Data.TransformedFigures)
            {
                foreach (Vector2 p in figure.Points)
                {
                    left = Math.Min(left, p.X);
                    top = Math.Min(top, p.Y);
                    right = Math.Max(right, p.X);
                    bottom = Math.Max(bottom, p.Y);
                }
            }
            return left > right ? (RectangleF?)null : new RectangleF(left, top, right - left, bottom - top);
        }

        // The scale fitting a geometry of this size into space, per Stretch (1 for a flat dimension).
        Vector2 StretchScale(Vector2 geometry, Vector2 space)
        {
            float sx = geometry.X > 0f ? Math.Max(0f, space.X) / geometry.X : 1f;
            float sy = geometry.Y > 0f ? Math.Max(0f, space.Y) / geometry.Y : 1f;
            if (geometry.X <= 0f) sx = sy;
            if (geometry.Y <= 0f) sy = sx;
            switch (Stretch)
            {
                case Stretch.Fill:
                    return new Vector2(sx, sy);
                case Stretch.Uniform:
                    return new Vector2(Math.Min(sx, sy));
                case Stretch.UniformToFill:
                    return new Vector2(Math.Max(sx, sy));
                default:
                    return Vector2.One;
            }
        }

        // Geometry to layout units: (scale, offset). Stretched geometry moves to the top-left, inset by half the stroke.
        KeyValuePair<Vector2, Vector2> StretchTransform(Vector2 size)
        {
            RectangleF? bounds = GeometryBounds();
            if (Stretch == Stretch.None || bounds == null)
                return new KeyValuePair<Vector2, Vector2>(Vector2.One, Vector2.Zero);
            RectangleF box = bounds.Value;
            float stroke = Stroke != null ? Math.Max(0f, StrokeThickness) : 0f;
            Vector2 scale = StretchScale(new Vector2(box.Width, box.Height), size - new Vector2(stroke));
            return new KeyValuePair<Vector2, Vector2>(scale, new Vector2(stroke * .5f) - box.Position * scale);
        }

        static GeometryFigure[] Transform(GeometryFigure[] figures, KeyValuePair<Vector2, Vector2> stretch, Vector2 pixels)
        {
            var result = new GeometryFigure[figures.Length];
            for (int f = 0; f < figures.Length; f++)
            {
                Vector2[] source = figures[f].Points;
                var points = new Vector2[source.Length];
                for (int i = 0; i < source.Length; i++)
                    points[i] = (source[i] * stretch.Key + stretch.Value) * pixels;
                result[f] = new GeometryFigure(points, figures[f].IsClosed);
            }
            return result;
        }

        // Even-odd scanline fill: each pixel row samples FILL_SUBSAMPLES sub-rows, and every inside span adds its
        // exact horizontal overlap to the pixels it crosses, so edges blend by their coverage.
        static void FillFigures(PixelCanvas canvas, GeometryFigure[] figures, Vector2 scale, Color color)
        {
            var edges = new List<Vector4>();
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (var figure in figures)
            {
                Vector2[] points = figure.Points;
                for (int i = 0; i < points.Length; i++)
                {
                    // Every figure fills closed: its last edge returns to its first point.
                    Vector2 a = points[i] * scale, b = points[(i + 1) % points.Length] * scale;
                    if (a.Y == b.Y)
                        continue;
                    edges.Add(new Vector4(a.X, a.Y, b.X, b.Y));
                    top = Math.Min(top, Math.Min(a.Y, b.Y));
                    bottom = Math.Max(bottom, Math.Max(a.Y, b.Y));
                }
            }
            if (edges.Count == 0)
                return;

            int firstRow = Math.Max(0, (int)Math.Floor(top));
            int lastRow = Math.Min(canvas.Height - 1, (int)Math.Ceiling(bottom));
            var coverage = new float[canvas.Width];
            var crossings = new List<float>();
            for (int y = firstRow; y <= lastRow; y++)
            {
                Array.Clear(coverage, 0, coverage.Length);
                bool any = false;
                for (int sub = 0; sub < FILL_SUBSAMPLES; sub++)
                {
                    float sampleY = y + (sub + .5f) / FILL_SUBSAMPLES;
                    crossings.Clear();
                    foreach (var edge in edges)
                    {
                        // Half-open in y, so a vertex two edges share counts once.
                        float y0 = edge.Y, y1 = edge.W;
                        if (sampleY < Math.Min(y0, y1) || sampleY >= Math.Max(y0, y1))
                            continue;
                        crossings.Add(edge.X + (sampleY - y0) / (y1 - y0) * (edge.Z - edge.X));
                    }
                    crossings.Sort();
                    for (int i = 0; i + 1 < crossings.Count; i += 2)
                    {
                        float left = Math.Max(0f, crossings[i]);
                        float right = Math.Min(canvas.Width, crossings[i + 1]);
                        for (int x = (int)Math.Floor(left); x < right; x++)
                        {
                            float overlap = Math.Min(right, x + 1f) - Math.Max(left, x);
                            if (overlap <= 0f)
                                continue;
                            coverage[x] += overlap / FILL_SUBSAMPLES;
                            any = true;
                        }
                    }
                }

                if (!any)
                    continue;
                for (int x = 0; x < coverage.Length; x++)
                    if (coverage[x] > 0f)
                        canvas.BlendPixel(x, y, color, coverage[x]);
            }
        }

        void DisposeTexture()
        {
            if (_texture != null) _texture.Dispose();
            _texture = null;
            _factory = null;
            _paintedData = null;
            _painted = false;
        }

        public override void Dispose()
        {
            DisposeTexture();
            base.Dispose();
        }
    }
}
