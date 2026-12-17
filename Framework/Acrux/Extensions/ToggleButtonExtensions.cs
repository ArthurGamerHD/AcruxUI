using System;
using Acrux.Controls;
using Acrux.Controls.Primitives;
using Acrux.Core;

namespace Acrux.Extensions
{
    /// <summary>ToggleButton members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ToggleButtonExtensions
    {
        [ClientObsolete("Bind IsChecked.")]
        public static Func<bool?> GetIsCheckedProvider(ToggleButton button) => button.IsCheckedProvider;

        [ClientObsolete("Bind IsChecked.")]
        public static void SetIsCheckedProvider(ToggleButton button, Func<bool?> value) => button.IsCheckedProvider = value;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static Action<bool?> GetCheckedChanged(ToggleButton button) => button.CheckedChanged;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static void SetCheckedChanged(ToggleButton button, Action<bool?> value) => button.CheckedChanged = value;
    }

    /// <summary>ToggleSwitch members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ToggleSwitchExtensions
    {
        [ClientObsolete("Bind IsChecked.")]
        public static Func<bool> GetIsOnProvider(ToggleSwitch toggle) => toggle.IsOnProvider;

        [ClientObsolete("Bind IsChecked.")]
        public static void SetIsOnProvider(ToggleSwitch toggle, Func<bool> value) => toggle.IsOnProvider = value;

        [ClientObsolete("Bind IsChecked.")]
        public static Func<bool> GetGetState(ToggleSwitch toggle) => toggle.GetState;

        [ClientObsolete("Bind IsChecked.")]
        public static void SetGetState(ToggleSwitch toggle, Func<bool> value) => toggle.GetState = value;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static Action<bool> GetValueChanged(ToggleSwitch toggle) => toggle.ValueChanged;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static void SetValueChanged(ToggleSwitch toggle, Action<bool> value) => toggle.ValueChanged = value;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static Action<bool> GetChanged(ToggleSwitch toggle) => toggle.Changed;

        [ClientObsolete("Handle IsCheckedChanged.")]
        public static void SetChanged(ToggleSwitch toggle, Action<bool> value) => toggle.Changed = value;
    }
}
