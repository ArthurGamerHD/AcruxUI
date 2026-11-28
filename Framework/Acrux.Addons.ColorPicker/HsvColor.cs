using System;
using VRageMath;

namespace Acrux.Addons
{
    /// <summary>
    /// HsvColor (Avalonia.Media): hue in degrees (0-360), saturation, value and alpha (0-1). A color picker keeps one
    /// next to its RGB color, so the hue survives where RGB loses it (a gray, black) and the sliders stay put.
    /// </summary>
    public struct HsvColor : IEquatable<HsvColor>
    {
        public HsvColor(double hue, double saturation, double value, double alpha = 1d)
        {
            H = Wrap(hue);
            S = Clamp01(saturation);
            V = Clamp01(value);
            A = Clamp01(alpha);
        }

        public double H { get; }
        public double S { get; }
        public double V { get; }
        public double A { get; }

        public static HsvColor FromColor(Color color)
        {
            double r = color.R / 255d, g = color.G / 255d, b = color.B / 255d;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;
            double h = 0d;
            if (delta > 0d)
            {
                if (max == r)
                    h = 60d * (((g - b) / delta) % 6d);
                else if (max == g)
                    h = 60d * ((b - r) / delta + 2d);
                else
                    h = 60d * ((r - g) / delta + 4d);
            }
            double s = max <= 0d ? 0d : delta / max;
            return new HsvColor(h, s, max, color.A / 255d);
        }

        /// <summary>
        /// The HSV of <paramref name="color"/>, keeping <paramref name="previous"/>'s hue (and saturation) where the
        /// color does not decide them: a gray has no hue, black no saturation either.
        /// </summary>
        public static HsvColor FromColor(Color color, HsvColor previous)
        {
            HsvColor hsv = FromColor(color);
            double h = hsv.S <= 0d || hsv.V <= 0d ? previous.H : hsv.H;
            double s = hsv.V <= 0d ? previous.S : hsv.S;
            return new HsvColor(h, s, hsv.V, hsv.A);
        }

        public Color ToColor()
        {
            double c = V * S;
            double hp = H / 60d;
            double x = c * (1d - Math.Abs(hp % 2d - 1d));
            double r = 0d, g = 0d, b = 0d;
            if (hp < 1d) { r = c; g = x; }
            else if (hp < 2d) { r = x; g = c; }
            else if (hp < 3d) { g = c; b = x; }
            else if (hp < 4d) { g = x; b = c; }
            else if (hp < 5d) { r = x; b = c; }
            else { r = c; b = x; }
            double m = V - c;
            return new Color(ToByte(r + m), ToByte(g + m), ToByte(b + m), ToByte(A));
        }

        public bool Equals(HsvColor other)
        {
            return H.Equals(other.H) && S.Equals(other.S) && V.Equals(other.V) && A.Equals(other.A);
        }

        public override bool Equals(object obj)
        {
            return obj is HsvColor && Equals((HsvColor)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = H.GetHashCode();
                hash = (hash * 397) ^ S.GetHashCode();
                hash = (hash * 397) ^ V.GetHashCode();
                return (hash * 397) ^ A.GetHashCode();
            }
        }

        public override string ToString()
        {
            return "H " + H.ToString("0.#") + " S " + S.ToString("0.###") + " V " + V.ToString("0.###") + " A " +
                   A.ToString("0.###");
        }

        static double Wrap(double hue)
        {
            if (double.IsNaN(hue) || double.IsInfinity(hue))
                return 0d;
            hue %= 360d;
            return hue < 0d ? hue + 360d : hue;
        }

        static double Clamp01(double value)
        {
            return double.IsNaN(value) ? 0d : value < 0d ? 0d : value > 1d ? 1d : value;
        }

        static byte ToByte(double unit)
        {
            double value = Math.Round(Clamp01(unit) * 255d);
            return (byte)value;
        }
    }
}
