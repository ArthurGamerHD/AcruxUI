using System;
using System.Collections.Generic;
using System.Globalization;
using VRageMath;

namespace Acrux.Media
{
    /// <summary>
    /// A path geometry subset: figures of straight and curved segments, open or closed. Every figure encloses an
    /// area (an open one as if closed) that <see cref="Controls.Shapes.Path"/> can fill.
    /// </summary>
    public abstract class Geometry
    {
        /// <summary>Every figure's points in order, flattened: what the first, open-only geometry exposed.</summary>
        internal abstract Vector2[] Points { get; }

        /// <summary>The figures, curves flattened to points.</summary>
        internal abstract GeometryFigure[] Figures { get; }

        public static Geometry Parse(string data)
        {
            return StreamGeometry.Parse(data);
        }

        /// <summary>Applied to the geometry's points (about the origin; a RotateTransform's CenterX/Y are in geometry
        /// units) before the shape lays it out.</summary>
        public Acrux.Styling.Transform Transform { get; set; }

        GeometryFigure[] _transformedFrom;
        Acrux.Styling.Transform _transformedBy;
        GeometryFigure[] _transformed;

        /// <summary>The figures with <see cref="Transform"/> applied.</summary>
        internal GeometryFigure[] TransformedFigures
        {
            get
            {
                GeometryFigure[] figures = Figures;
                Acrux.Styling.Transform transform = Transform;
                if (transform == null)
                    return figures;
                if (ReferenceEquals(figures, _transformedFrom) && Equals(transform, _transformedBy) && _transformed != null)
                    return _transformed;
                Vector2 scale = transform.ScaleFactor;
                Vector2 offset = transform.Offset;
                Vector2 center = transform.RotationCenter;
                float radians = transform.RotationRadians;
                float cos = (float)Math.Cos(radians), sin = (float)Math.Sin(radians);
                var result = new GeometryFigure[figures.Length];
                for (int f = 0; f < figures.Length; f++)
                {
                    Vector2[] source = figures[f].Points;
                    var points = new Vector2[source.Length];
                    for (int i = 0; i < source.Length; i++)
                    {
                        Vector2 p = source[i] * scale - center;
                        points[i] = new Vector2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos) + center + offset;
                    }
                    result[f] = new GeometryFigure(points, figures[f].IsClosed);
                }
                _transformedFrom = figures;
                _transformedBy = transform;
                _transformed = result;
                return result;
            }
        }
    }

    /// <summary>One figure of a geometry: its points (curves flattened) and whether it closes back to its start.</summary>
    internal sealed class GeometryFigure
    {
        public readonly Vector2[] Points;
        public readonly bool IsClosed;

        public GeometryFigure(Vector2[] points, bool isClosed)
        {
            Points = points;
            IsClosed = isClosed;
        }
    }

    /// <summary>
    /// Parses SVG / Avalonia path data: M (move, starting a figure), L (line), H and V (horizontal and vertical
    /// line), C (cubic Bezier), Q (quadratic Bezier) and Z (close the figure); lower case is relative to the current
    /// point. Numbers are separated by spaces or commas, and a command may repeat its coordinates (after M they are
    /// lines).
    /// </summary>
    public sealed class StreamGeometry : Geometry
    {
        // Segments a curve is flattened into: plenty at the sizes UI shapes draw at.
        const int CURVE_SEGMENTS = 16;

        readonly Vector2[] _points;
        readonly GeometryFigure[] _figures;

        StreamGeometry(GeometryFigure[] figures)
        {
            _figures = figures;
            var points = new List<Vector2>();
            foreach (var figure in figures)
                points.AddRange(figure.Points);
            _points = points.ToArray();
        }

        internal override Vector2[] Points => _points;

        internal override GeometryFigure[] Figures => _figures;

        public static new StreamGeometry Parse(string data)
        {
            if (string.IsNullOrWhiteSpace(data))
                throw new FormatException("A path requires geometry data.");

            var figures = new List<GeometryFigure>();
            var points = new List<Vector2>();
            Vector2 current = Vector2.Zero;
            Vector2 start = Vector2.Zero;
            int index = 0;
            char command = '\0';
            while (true)
            {
                SkipSeparators(data, ref index);
                if (index == data.Length)
                    break;
                if (char.IsLetter(data[index]))
                {
                    command = data[index++];
                    if ("MmLlHhVvCcQqZz".IndexOf(command) < 0)
                        throw new FormatException("Unsupported path command '" + command + "'.");
                    if (command == 'Z' || command == 'z')
                    {
                        EndFigure(figures, points, true);
                        current = start;
                        command = '\0';
                        continue;
                    }
                }
                else if (command == '\0')
                    throw new FormatException("Path data must start with a command.");

                bool relative = char.IsLower(command);
                Vector2 origin = relative ? current : Vector2.Zero;
                // A segment without a figure (after Z, or first) starts one at the current point.
                if (char.ToUpperInvariant(command) != 'M' && points.Count == 0)
                {
                    start = current;
                    points.Add(current);
                }

                switch (char.ToUpperInvariant(command))
                {
                    case 'M':
                        EndFigure(figures, points, false);
                        current = origin + ReadPoint(data, ref index);
                        start = current;
                        points.Add(current);
                        command = relative ? 'l' : 'L';
                        break;
                    case 'L':
                        current = origin + ReadPoint(data, ref index);
                        points.Add(current);
                        break;
                    case 'H':
                        current = new Vector2((relative ? current.X : 0f) + ReadNumber(data, ref index), current.Y);
                        points.Add(current);
                        break;
                    case 'V':
                        current = new Vector2(current.X, (relative ? current.Y : 0f) + ReadNumber(data, ref index));
                        points.Add(current);
                        break;
                    case 'C':
                    {
                        Vector2 c1 = origin + ReadPoint(data, ref index);
                        Vector2 c2 = origin + ReadPoint(data, ref index);
                        Vector2 end = origin + ReadPoint(data, ref index);
                        Vector2 p0 = current;
                        for (int i = 1; i <= CURVE_SEGMENTS; i++)
                        {
                            float t = i / (float)CURVE_SEGMENTS, u = 1f - t;
                            points.Add(u * u * u * p0 + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * end);
                        }
                        current = end;
                        break;
                    }
                    case 'Q':
                    {
                        Vector2 c = origin + ReadPoint(data, ref index);
                        Vector2 end = origin + ReadPoint(data, ref index);
                        Vector2 p0 = current;
                        for (int i = 1; i <= CURVE_SEGMENTS; i++)
                        {
                            float t = i / (float)CURVE_SEGMENTS, u = 1f - t;
                            points.Add(u * u * p0 + 2f * u * t * c + t * t * end);
                        }
                        current = end;
                        break;
                    }
                }
            }

            EndFigure(figures, points, false);
            if (figures.Count == 0)
                throw new FormatException("A path requires at least two points.");
            return new StreamGeometry(figures.ToArray());
        }

        // A figure needs two points to draw; a lone move is dropped.
        static void EndFigure(List<GeometryFigure> figures, List<Vector2> points, bool closed)
        {
            if (points.Count >= 2)
                figures.Add(new GeometryFigure(points.ToArray(), closed));
            points.Clear();
        }

        static Vector2 ReadPoint(string data, ref int index)
        {
            float x = ReadNumber(data, ref index);
            float y = ReadNumber(data, ref index);
            return new Vector2(x, y);
        }

        static void SkipSeparators(string data, ref int index)
        {
            while (index < data.Length && (char.IsWhiteSpace(data[index]) || data[index] == ',')) index++;
        }

        static float ReadNumber(string data, ref int index)
        {
            SkipSeparators(data, ref index);
            int start = index;
            if (index < data.Length && (data[index] == '+' || data[index] == '-')) index++;
            while (index < data.Length && (char.IsDigit(data[index]) || data[index] == '.')) index++;
            if (index > start && index < data.Length && (data[index] == 'e' || data[index] == 'E'))
            {
                index++;
                if (index < data.Length && (data[index] == '+' || data[index] == '-')) index++;
                while (index < data.Length && char.IsDigit(data[index])) index++;
            }
            float result;
            if (start == index || !float.TryParse(data.Substring(start, index - start),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
                float.IsNaN(result) || float.IsInfinity(result))
                throw new FormatException("Invalid path coordinate.");
            return result;
        }
    }
}
