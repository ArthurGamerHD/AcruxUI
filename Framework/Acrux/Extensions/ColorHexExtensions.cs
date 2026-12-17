using System;
using System.Globalization;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>Hex text for the game's colors (Avalonia's Color.ToString and Color.TryParse, for VRageMath.Color).</summary>
    public static class ColorHexExtensions
    {
        /// <summary>#RRGGBB, or #RRGGBBAA with <paramref name="alpha"/> (the alpha trailing).</summary>
        public static string ToHex(this Color color, bool alpha)
        {
            string hex = "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
            return alpha ? hex + color.A.ToString("X2") : hex;
        }

        /// <summary>
        /// Reads #RGB, #RRGGBB or #RRGGBBAA (the # optional); a color without alpha keeps <paramref name="alpha"/>.
        /// </summary>
        public static bool TryParseHex(string text, byte alpha, out Color color)
        {
            color = default(Color);
            if (text == null)
                return false;
            text = text.Trim();
            if (text.StartsWith("#", StringComparison.Ordinal))
                text = text.Substring(1);
            if (text.Length == 3)
                text = new string(new[] { text[0], text[0], text[1], text[1], text[2], text[2] });
            if (text.Length != 6 && text.Length != 8)
                return false;
            uint value;
            if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
                return false;
            if (text.Length == 6)
                color = new Color((byte)(value >> 16), (byte)(value >> 8), (byte)value, alpha);
            else
                color = new Color((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }
    }
}
