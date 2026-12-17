using Acrux.Controls;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>How a ListBox draws its rows, set once on the list for all of them (Keen's lists).</summary>
    public static class SpaceEngineersListBox
    {
        public static readonly StyledProperty<BackgroundBrush> ItemBackgroundProperty = ListBox.ItemBackgroundProperty;
        public static readonly StyledProperty<BackgroundBrush> SelectedItemBackgroundProperty = ListBox.SelectedItemBackgroundProperty;
        public static readonly StyledProperty<Color> ItemBorderProperty = ListBox.ItemBorderProperty;
        public static readonly StyledProperty<Vector4> ItemBorderThicknessProperty = ListBox.ItemBorderThicknessProperty;
        public static readonly StyledProperty<Vector4> ItemPaddingProperty = ListBox.ItemPaddingProperty;

        public static BackgroundBrush GetItemBackground(ListBox listBox) => listBox.ItemBackground;
        public static void SetItemBackground(ListBox listBox, BackgroundBrush value) => listBox.ItemBackground = value;
        public static BackgroundBrush GetSelectedItemBackground(ListBox listBox) => listBox.SelectedItemBackground;
        public static void SetSelectedItemBackground(ListBox listBox, BackgroundBrush value) => listBox.SelectedItemBackground = value;
        public static Color GetItemBorder(ListBox listBox) => listBox.ItemBorder;
        public static void SetItemBorder(ListBox listBox, Color value) => listBox.ItemBorder = value;
        public static Vector4 GetItemBorderThickness(ListBox listBox) => listBox.ItemBorderThickness;
        public static void SetItemBorderThickness(ListBox listBox, Vector4 value) => listBox.ItemBorderThickness = value;
        public static Vector4 GetItemPadding(ListBox listBox) => listBox.ItemPadding;
        public static void SetItemPadding(ListBox listBox, Vector4 value) => listBox.ItemPadding = value;
    }

    /// <summary>A ListBox row's background while selected.</summary>
    public static class SpaceEngineersListBoxItem
    {
        public static readonly StyledProperty<BackgroundBrush> SelectedBackgroundProperty = ListBoxItem.SelectedBackgroundProperty;

        public static BackgroundBrush GetSelectedBackground(ListBoxItem item) => item.SelectedBackground;
        public static void SetSelectedBackground(ListBoxItem item, BackgroundBrush value) => item.SelectedBackground = value;
    }
}
