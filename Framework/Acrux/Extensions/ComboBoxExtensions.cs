using System;
using Acrux.Controls;
using Acrux.Core;

namespace Acrux.Extensions
{
    /// <summary>ComboBox members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ComboBoxExtensions
    {
        [ClientObsolete("Use IsDropDownOpen.")]
        public static bool GetIsOpen(ComboBox comboBox) => comboBox.IsOpen;

        [ClientObsolete("Set IsDropDownOpen to true.")]
        public static void Open(this ComboBox comboBox) => comboBox.Open();

        [ClientObsolete("Set IsDropDownOpen to false.")]
        public static void Close(this ComboBox comboBox) => comboBox.Close();

        [ClientObsolete("Set ItemTemplate.")]
        public static Func<object, string> GetItemLabel(ComboBox comboBox) => comboBox.ItemLabel;

        [ClientObsolete("Set ItemTemplate.")]
        public static void SetItemLabel(ComboBox comboBox, Func<object, string> value) => comboBox.ItemLabel = value;

        [ClientObsolete("Bind IsDropDownOpen and SelectedIndex instead.")]
        public static Action GetStateChanged(ComboBox comboBox) => comboBox.StateChanged;

        [ClientObsolete("Bind IsDropDownOpen and SelectedIndex instead.")]
        public static void SetStateChanged(ComboBox comboBox, Action value) => comboBox.StateChanged = value;
    }
}
