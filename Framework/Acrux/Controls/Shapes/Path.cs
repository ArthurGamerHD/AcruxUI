using System;
using System.Collections.Generic;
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
            if (!_painted || !ReferenceEquals(_paintedData, Data) || !_paintedSize.Equals(size) ||
                Math.Abs(_paintedThickness - thickness) > .01f || _paintedStroke != stroke || _paintedFill != fill)
            {
                GeometryFigure[] figures = Data.Figures;
                // Geometry units to texture pixels.
                float fitX = size.X / (float)requested.X, fitY = size.Y / (float)requested.Y;
                Vector2 scale = new Vector2(context.RenderScaling * fitX, context.RenderScaling * fitY);
                int lineWidth = Math.Max(1, (int)Math.Round(thickness * Math.Min(fitX, fitY)));
                _texture.Update(canvas =>
                {
                    canvas.Clear(Color.Transparent);
                    if (filled && fill.A > 0)
                        FillFigures(canvas, figures, scale, fill);
                    if (stroked && stroke.A > 0)
                        StrokeFigures(canvas, figures, scale, stroke, lineWidth);
                });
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

        static void StrokeFigures(PixelCanvas canvas, GeometryFigure[] figures, Vector2 scale, Color color, int width)
        {
            foreach (var figure in figures)
            {
                Vector2[] points = figure.Points;
                int count = figure.IsClosed ? points.Length + 1 : points.Length;
                for (int i = 1; i < count; i++)
                {
                    Vector2 a = points[i - 1] * scale, b = points[i % points.Length] * scale;
                    canvas.DrawLine((int)Math.Round(a.X), (int)Math.Round(a.Y), (int)Math.Round(b.X),
                        (int)Math.Round(b.Y), color, width);
                }
            }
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
