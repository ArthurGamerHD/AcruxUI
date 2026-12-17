using System;
using Acrux.Controls;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>TextBox members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class TextBoxExtensions
    {
        [ClientObsolete("Use FontSizeProperty.")]
        public static readonly StyledProperty<float> TextScaleProperty = TextBox.TextScaleProperty;

        [ClientObsolete("Use FontSize.")]
        public static float GetTextScale(TextBox box) => box.TextScale;

        [ClientObsolete("Set FontSize.")]
        public static void SetTextScale(TextBox box, float value) => box.TextScale = value;

        [ClientObsolete("Use Text.")]
        public static string GetValue(TextBox box) => box.Value;

        [ClientObsolete("Set Text.")]
        public static void SetValue(TextBox box, string value) => box.Value = value;

        [ClientObsolete("Use TextChanged.")]
        public static Action<string> GetValueChanged(TextBox box) => box.ValueChanged;

        [ClientObsolete("Set TextChanged.")]
        public static void SetValueChanged(TextBox box, Action<string> value) => box.ValueChanged = value;
    }

    /// <summary>TextBlock members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class TextBlockExtensions
    {
        [ClientObsolete("Bind Text instead.")]
        public static Func<string> GetTextProvider(TextBlock block) => block.TextProvider;

        [ClientObsolete("Bind Text instead.")]
        public static void SetTextProvider(TextBlock block, Func<string> value) => block.TextProvider = value;

        [ClientObsolete("Bind Foreground instead.")]
        public static Func<Color> GetColorProvider(TextBlock block) => block.ColorProvider;

        [ClientObsolete("Bind Foreground instead.")]
        public static void SetColorProvider(TextBlock block, Func<Color> value) => block.ColorProvider = value;
    }
}
