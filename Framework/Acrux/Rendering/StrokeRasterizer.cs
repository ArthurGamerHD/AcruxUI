using System;
using System.Collections.Generic;
using Acrux.Controls.Shapes;
using VRageMath;

namespace Acrux.Rendering
{
    /// <summary>
    /// Strokes polylines into a <see cref="PixelCanvas"/> as Avalonia's pen does: each segment a band of the pen's
    /// width, the ends capped (flat, square or round), the corners joined (miter up to the limit, else bevel; or
    /// round), optionally dashed. Every piece is a convex polygon rasterized with anti-aliased coverage; overlapping
    /// pieces take the larger coverage, so the stroke blends once.
    /// </summary>
    internal sealed class StrokeRasterizer
    {
        const int SUBSAMPLES = 4;

        readonly int _width;
        readonly int _height;
        readonly float[] _coverage;
        readonly float[] _row;
        readonly List<float> _crossings = new List<float>();
        float _half;
        PenLineCap _cap;
        PenLineJoin _join;
        float _miterLimit;

        StrokeRasterizer(int width, int height)
        {
            _width = width;
            _height = height;
            _coverage = new float[width * height];
            _row = new float[width];
        }

        /// <summary>
        /// Strokes each polyline (a closed one returns to its start, with no caps). dashes and dashOffset are in
        /// pixels; null or all-zero dashes draw solid.
        /// </summary>
        public static void Stroke(PixelCanvas canvas, IList<KeyValuePair<Vector2[], bool>> polylines, float width, PenLineCap cap,
            PenLineJoin join, float miterLimit, float[] dashes, float dashOffset, Color color)
        {
            if (width <= 0f || color.A == 0 || canvas.Width <= 0 || canvas.Height <= 0)
                return;
            var raster = new StrokeRasterizer(canvas.Width, canvas.Height)
            {
                _half = width * .5f,
                _cap = cap,
                _join = join,
                _miterLimit = Math.Max(1f, miterLimit)
            };
            bool dashed = dashes != null && dashes.Length > 0 && Sum(dashes) > 0f;
            foreach (var polyline in polylines)
            {
                List<Vector2> points = Clean(polyline.Key, polyline.Value);
                if (points.Count == 0)
                    continue;
                if (dashed)
                {
                    foreach (List<Vector2> dash in Dash(points, dashes, dashOffset))
                        raster.StrokeOpen(dash);
                }
                else if (polyline.Value && points.Count > 2)
                    raster.StrokeClosed(points);
                else
                    raster.StrokeOpen(points);
            }
            for (int y = 0; y < raster._height; y++)
            {
                int rowStart = y * raster._width;
                for (int x = 0; x < raster._width; x++)
                {
                    float c = raster._coverage[rowStart + x];
                    if (c > 0f)
                        canvas.BlendPixel(x, y, color, Math.Min(1f, c));
                }
            }
        }

        static float Sum(float[] values)
        {
            float total = 0f;
            foreach (float v in values)
                total += Math.Max(0f, v);
            return total;
        }

        // Drops repeated points; a closed polyline gets its first point again at the end.
        static List<Vector2> Clean(Vector2[] points, bool closed)
        {
            var result = new List<Vector2>(points.Length + 1);
            foreach (Vector2 p in points)
            {
                if (result.Count == 0 || Vector2.DistanceSquared(result[result.Count - 1], p) > 1e-6f)
                    result.Add(p);
            }
            if (closed && result.Count > 1 && Vector2.DistanceSquared(result[0], result[result.Count - 1]) > 1e-6f)
                result.Add(result[0]);
            return result;
        }

        // Splits a polyline into its dashes: on and off lengths in turn, starting dashOffset into the pattern.
        static IEnumerable<List<Vector2>> Dash(List<Vector2> points, float[] dashes, float dashOffset)
        {
            float total = 0f;
            var pattern = new float[dashes.Length % 2 == 0 ? dashes.Length : dashes.Length * 2];
            for (int i = 0; i < pattern.Length; i++)
            {
                pattern[i] = Math.Max(0f, dashes[i % dashes.Length]);
                total += pattern[i];
            }
            float phase = dashOffset % total;
            if (phase < 0f)
                phase += total;
            int index = 0;
            while (phase >= pattern[index])
            {
                phase -= pattern[index];
                index = (index + 1) % pattern.Length;
            }
            float remaining = pattern[index] - phase;
            bool on = index % 2 == 0;
            List<Vector2> current = on ? new List<Vector2> { points[0] } : null;
            if (points.Count == 1)
            {
                if (current != null)
                    yield return current;
                yield break;
            }
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float length = Vector2.Distance(a, b);
                float travelled = 0f;
                while (length - travelled > remaining)
                {
                    travelled += remaining;
                    Vector2 at = a + (b - a) * (travelled / length);
                    if (on)
                    {
                        current.Add(at);
                        yield return current;
                        current = null;
                    }
                    else
                        current = new List<Vector2> { at };
                    on = !on;
                    index = (index + 1) % pattern.Length;
                    remaining = pattern[index];
                }
                remaining -= length - travelled;
                if (on)
                    current.Add(b);
            }
            if (on && current != null && current.Count > 1)
                yield return current;
        }

        void StrokeOpen(List<Vector2> points)
        {
            if (points.Count == 1 || points.Count == 2 && Vector2.DistanceSquared(points[0], points[1]) < 1e-6f)
            {
                // A zero-length dash or figure: only round and square caps show it.
                if (_cap == PenLineCap.Round)
                    Disc(points[0]);
                else if (_cap == PenLineCap.Square)
                    Polygon(new[] { points[0] + new Vector2(-_half, -_half), points[0] + new Vector2(_half, -_half),
                        points[0] + new Vector2(_half, _half), points[0] + new Vector2(-_half, _half) });
                return;
            }
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                Vector2 direction = Vector2.Normalize(b - a);
                if (_cap == PenLineCap.Square)
                {
                    if (i == 1)
                        a -= direction * _half;
                    if (i == points.Count - 1)
                        b += direction * _half;
                }
                Segment(a, b, direction);
                if (i < points.Count - 1)
                    Join(points[i], direction, Vector2.Normalize(points[i + 1] - points[i]));
            }
            if (_cap == PenLineCap.Round)
            {
                Disc(points[0]);
                Disc(points[points.Count - 1]);
            }
        }

        // points ends with its first point again.
        void StrokeClosed(List<Vector2> points)
        {
            int count = points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i], b = points[i + 1];
                Vector2 direction = Vector2.Normalize(b - a);
                Segment(a, b, direction);
                // The point after b; past the end, the figure goes on from its start.
                Vector2 next = i + 2 <= count ? points[i + 2] : points[1];
                Join(b, direction, Vector2.Normalize(next - b));
            }
        }

        void Segment(Vector2 a, Vector2 b, Vector2 direction)
        {
            Vector2 n = new Vector2(-direction.Y, direction.X) * _half;
            Polygon(new[] { a + n, b + n, b - n, a - n });
        }

        void Join(Vector2 p, Vector2 d0, Vector2 d1)
        {
            if (_join == PenLineJoin.Round)
            {
                Disc(p);
                return;
            }
            Vector2 n0 = new Vector2(-d0.Y, d0.X), n1 = new Vector2(-d1.Y, d1.X);
            float turn = Vector2.Dot(n0, d1);
            if (Math.Abs(turn) < 1e-4f && Vector2.Dot(d0, d1) > 0f)
                return;
            // The outer side of the corner: away from the way the path turns.
            float side = turn > 0f ? -1f : 1f;
            Vector2 o0 = p + n0 * (_half * side), o1 = p + n1 * (_half * side);
            if (_join == PenLineJoin.Miter)
            {
                Vector2 bisector = n0 + n1;
                if (bisector.LengthSquared() > 1e-8f)
                {
                    bisector = Vector2.Normalize(bisector);
                    float cos = Vector2.Dot(bisector, n0);
                    // The miter's length over the half width is 1 / cos; the limit is over the full width, as in Avalonia.
                    if (cos > 1e-4f && 1f / cos <= _miterLimit)
                    {
                        Polygon(new[] { p, o0, p + bisector * (_half * side / cos), o1 });
                        return;
                    }
                }
            }
            Polygon(new[] { p, o0, o1 });
        }

        void Disc(Vector2 center)
        {
            int segments = Math.Max(8, Math.Min(64, (int)Math.Ceiling(_half * 3f)));
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                double angle = Math.PI * 2 * i / segments;
                points[i] = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * _half;
            }
            Polygon(points);
        }

        // A convex polygon (either winding): coverage per pixel from SUBSAMPLES rows of exact horizontal overlap.
        void Polygon(Vector2[] points)
        {
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (Vector2 p in points)
            {
                top = Math.Min(top, p.Y);
                bottom = Math.Max(bottom, p.Y);
            }
            int firstRow = Math.Max(0, (int)Math.Floor(top));
            int lastRow = Math.Min(_height - 1, (int)Math.Ceiling(bottom));
            for (int y = firstRow; y <= lastRow; y++)
            {
                int minX = _width, maxX = -1;
                for (int sub = 0; sub < SUBSAMPLES; sub++)
                {
                    float sampleY = y + (sub + .5f) / SUBSAMPLES;
                    _crossings.Clear();
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 a = points[i], b = points[(i + 1) % points.Length];
                        if (a.Y == b.Y || sampleY < Math.Min(a.Y, b.Y) || sampleY >= Math.Max(a.Y, b.Y))
                            continue;
                        _crossings.Add(a.X + (sampleY - a.Y) / (b.Y - a.Y) * (b.X - a.X));
                    }
                    if (_crossings.Count < 2)
                        continue;
                    _crossings.Sort();
                    float left = Math.Max(0f, _crossings[0]);
                    float right = Math.Min(_width, _crossings[_crossings.Count - 1]);
                    for (int x = (int)Math.Floor(left); x < right; x++)
                    {
                        float overlap = Math.Min(right, x + 1f) - Math.Max(left, x);
                        if (overlap <= 0f)
                            continue;
                        _row[x] += overlap / SUBSAMPLES;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                    }
                }
                int rowStart = y * _width;
                for (int x = minX; x <= maxX; x++)
                {
                    if (_row[x] > _coverage[rowStart + x])
                        _coverage[rowStart + x] = _row[x];
                    _row[x] = 0f;
                }
            }
        }
    }
}
