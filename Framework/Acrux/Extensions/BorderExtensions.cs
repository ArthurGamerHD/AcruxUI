using System;
using Acrux.Controls;
using Acrux.Core;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>Border members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class BorderExtensions
    {
        [ClientObsolete("Set Background (a colour converts to a solid brush).")]
        public static Color GetBackgroundColor(Border border) => border.BackgroundColor;

        [ClientObsolete("Set Background (a colour converts to a solid brush).")]
        public static void SetBackgroundColor(Border border, Color value) => border.BackgroundColor = value;

        [ClientObsolete("Bind Background instead.")]
        public static Func<Color> GetBackgroundColorProvider(Border border) => border.BackgroundColorProvider;

        [ClientObsolete("Bind Background instead.")]
        public static void SetBackgroundColorProvider(Border border, Func<Color> value) => border.BackgroundColorProvider = value;

        [ClientObsolete("Bind BorderBrush instead.")]
        public static Func<Color> GetBorderColorProvider(Border border) => border.BorderColorProvider;

        [ClientObsolete("Bind BorderBrush instead.")]
        public static void SetBorderColorProvider(Border border, Func<Color> value) => border.BorderColorProvider = value;
    }
}
