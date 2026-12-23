using System;
using System.Collections.Generic;
using System.Globalization;
using VRageMath;

namespace Acrux.Media
{
    /// <summary>
    /// Avalonia's BoxShadow: a shadow of a border's shape, moved by OffsetX/OffsetY, grown by Spread and softened by
    /// Blur, or drawn inside the border when IsInset.
    /// </summary>
    public sealed class BoxShadow
    {
        public BoxShadow(float offsetX, float offsetY, float blur, float spread, Color color, bool isInset)
        {
            OffsetX = offsetX;
            OffsetY = offsetY;
            Blur = Math.Max(0f, blur);
            Spread = spread;
            Color = color;
            IsInset = isInset;
        }

        public float OffsetX { get; }
        public float OffsetY { get; }
        public float Blur { get; }
        public float Spread { get; }
        public Color Color { get; }
        public bool IsInset { get; }

        /// <summary>Parses "[inset] offsetX offsetY [blur [spread]] color", as Avalonia does.</summary>
        public static BoxShadow Parse(string value)
        {
            string[] parts = (value ?? string.Empty).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int first = 0;
            bool inset = parts.Length > 0 && string.Equals(parts[0], "inset", StringComparison.OrdinalIgnoreCase);
            if (inset)
                first = 1;
            int numbers = parts.Length - first - 1;
            if (numbers < 2 || numbers > 4)
                throw new FormatException("Invalid BoxShadow '" + value + "'; expected \"[inset] x y [blur [spread]] color\".");
            var values = new float[4];
            for (int i = 0; i < numbers; i++)
                values[i] = float.Parse(parts[first + i], NumberStyles.Float, CultureInfo.InvariantCulture);
            Color color = Acrux.Markup.PropertyConverter.ParseColor(parts[parts.Length - 1]);
            return new BoxShadow(values[0], values[1], values[2], values[3], color, inset);
        }

        public override bool Equals(object obj)
        {
            var other = obj as BoxShadow;
            return other != null && OffsetX == other.OffsetX && OffsetY == other.OffsetY && Blur == other.Blur &&
                   Spread == other.Spread && Color == other.Color && IsInset == other.IsInset;
        }

        public override int GetHashCode()
        {
            return ((OffsetX.GetHashCode() * 397 ^ OffsetY.GetHashCode()) * 397 ^ Blur.GetHashCode()) * 397 ^ Color.GetHashCode();
        }

        public override string ToString()
        {
            return (IsInset ? "inset " : string.Empty) + OffsetX.ToString(CultureInfo.InvariantCulture) + " " +
                   OffsetY.ToString(CultureInfo.InvariantCulture) + " " + Blur.ToString(CultureInfo.InvariantCulture) + " " +
                   Spread.ToString(CultureInfo.InvariantCulture) + " #" + Color.A.ToString("X2") + Color.R.ToString("X2") +
                   Color.G.ToString("X2") + Color.B.ToString("X2");
        }
    }

    /// <summary>Avalonia's BoxShadows: one or more <see cref="BoxShadow"/>s, written comma-separated.</summary>
    public sealed class BoxShadows
    {
        readonly BoxShadow[] _shadows;

        public BoxShadows(BoxShadow shadow)
        {
            if (shadow == null)
                throw new ArgumentNullException(nameof(shadow));
            _shadows = new[] { shadow };
        }

        BoxShadows(BoxShadow[] shadows)
        {
            _shadows = shadows;
        }

        public int Count => _shadows.Length;

        public BoxShadow this[int index] => _shadows[index];

        /// <summary>Parses comma-separated shadows, each "[inset] offsetX offsetY [blur [spread]] color".</summary>
        public static BoxShadows Parse(string value)
        {
            var shadows = new List<BoxShadow>();
            foreach (string part in SplitShadows(value ?? string.Empty))
                if (part.Trim().Length > 0)
                    shadows.Add(BoxShadow.Parse(part));
            if (shadows.Count == 0)
                throw new FormatException("Invalid BoxShadows '" + value + "'; expected at least one shadow.");
            return new BoxShadows(shadows.ToArray());
        }

        // Splits at commas outside parentheses, so colors such as rgb(1,2,3) stay whole.
        static List<string> SplitShadows(string value)
        {
            var parts = new List<string>();
            int depth = 0;
            int start = 0;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '(')
                    depth++;
                else if (value[i] == ')')
                    depth--;
                else if (value[i] == ',' && depth == 0)
                {
                    parts.Add(value.Substring(start, i - start));
                    start = i + 1;
                }
            }
            parts.Add(value.Substring(start));
            return parts;
        }

        // The first shadow drawn outside the border, which is the one Acrux draws.
        internal BoxShadow FirstOutset
        {
            get
            {
                for (int i = 0; i < _shadows.Length; i++)
                    if (!_shadows[i].IsInset)
                        return _shadows[i];
                return null;
            }
        }

        public override bool Equals(object obj)
        {
            var other = obj as BoxShadows;
            if (other == null || other._shadows.Length != _shadows.Length)
                return false;
            for (int i = 0; i < _shadows.Length; i++)
                if (!_shadows[i].Equals(other._shadows[i]))
                    return false;
            return true;
        }

        public override int GetHashCode()
        {
            return _shadows.Length == 0 ? 0 : _shadows[0].GetHashCode();
        }

        public override string ToString()
        {
            var parts = new string[_shadows.Length];
            for (int i = 0; i < _shadows.Length; i++)
                parts[i] = _shadows[i].ToString();
            return string.Join(", ", parts);
        }
    }
}
