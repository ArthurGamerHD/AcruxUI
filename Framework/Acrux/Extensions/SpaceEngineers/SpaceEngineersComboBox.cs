using Acrux.Controls;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>Space Engineers' combo box geometry (Keen's header and option rows) and its placement on game screens.</summary>
    public static class SpaceEngineersComboBox
    {
        public static readonly StyledProperty<float> HeaderHeightProperty = ComboBox.HeaderHeightProperty;
        public static readonly StyledProperty<float> OptionHeightProperty = ComboBox.OptionHeightProperty;
        public static readonly StyledProperty<float> SpacingProperty = ComboBox.SpacingProperty;
        public static readonly StyledProperty<Vector4> PopupPaddingProperty = ComboBox.PopupPaddingProperty;
        public static readonly StyledProperty<float> TextScaleProperty = ComboBox.TextScaleProperty;
        public static readonly StyledProperty<float> IndicatorSizeProperty = ComboBox.IndicatorSizeProperty;

        public static float GetHeaderHeight(ComboBox comboBox) => comboBox.HeaderHeight;
        public static void SetHeaderHeight(ComboBox comboBox, float value) => comboBox.HeaderHeight = value;

        /// <summary>Height of each option in the drop-down.</summary>
        public static float GetOptionHeight(ComboBox comboBox) => comboBox.OptionHeight;
        public static void SetOptionHeight(ComboBox comboBox, float value) => comboBox.OptionHeight = value;

        /// <summary>Gap between options.</summary>
        public static float GetSpacing(ComboBox comboBox) => comboBox.Spacing;
        public static void SetSpacing(ComboBox comboBox, float value) => comboBox.Spacing = value;
        public static Vector4 GetPopupPadding(ComboBox comboBox) => comboBox.PopupPadding;
        public static void SetPopupPadding(ComboBox comboBox, Vector4 value) => comboBox.PopupPadding = value;

        /// <summary>Text scale in Space Engineers' font units.</summary>
        public static float GetTextScale(ComboBox comboBox) => comboBox.TextScale;
        public static void SetTextScale(ComboBox comboBox, float value) => comboBox.TextScale = value;

        /// <summary>Size of the drop-down arrow.</summary>
        public static float GetIndicatorSize(ComboBox comboBox) => comboBox.IndicatorSize;
        public static void SetIndicatorSize(ComboBox comboBox, float value) => comboBox.IndicatorSize = value;

        /// <summary>
        /// The preferred side for the drop-down. It opens on the other side when it does not fit and that side has more
        /// room, and is shortened to the room on the side it opens.
        /// </summary>
        public static ComboBoxOpenDirection GetOpenDirection(ComboBox comboBox) => comboBox.OpenDirection;
        public static void SetOpenDirection(ComboBox comboBox, ComboBoxOpenDirection value) => comboBox.OpenDirection = value;

        /// <summary>Places the combo box at bounds, at a screen's scale, outside a layout panel.</summary>
        public static void Configure(this ComboBox comboBox, RectangleF bounds, float scale) => comboBox.Configure(bounds, scale);
    }
}
