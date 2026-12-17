using Acrux.Controls;
using Acrux.Core;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Extensions
{
    /// <summary>ListBox members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ListBoxExtensions
    {
        [ClientObsolete("Use BorderBrushProperty.")]
        public static readonly StyledProperty<Color> BorderProperty = ListBox.BorderBrushProperty;

        [ClientObsolete("Use BorderBrush.")]
        public static Color GetBorderColor(ListBox listBox) => listBox.BorderBrush;

        [ClientObsolete("Set BorderBrush.")]
        public static void SetBorderColor(ListBox listBox, Color value) => listBox.BorderBrush = value;

        [ClientObsolete("Set SelectedItem.")]
        public static void Select(this ListBox listBox, object item, bool notify = false) => listBox.Select(item, notify);

        [ClientObsolete("Set SelectedIndex.")]
        public static void SelectIndex(this ListBox listBox, int index, bool notify = false) => listBox.SelectIndex(index, notify);
    }

    /// <summary>ListBoxItem members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ListBoxItemExtensions
    {
        [ClientObsolete("Use BorderBrushProperty.")]
        public static readonly StyledProperty<Color> BorderProperty = ListBoxItem.BorderBrushProperty;

        [ClientObsolete("Use BorderBrush.")]
        public static Color GetBorderColor(ListBoxItem item) => item.BorderBrush;

        [ClientObsolete("Set BorderBrush.")]
        public static void SetBorderColor(ListBoxItem item, Color value) => item.BorderBrush = value;
    }
}
