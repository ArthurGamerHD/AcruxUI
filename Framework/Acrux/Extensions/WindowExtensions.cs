using Acrux.Controls;
using Acrux.Core;
using Acrux.Core.PropertySystem;

namespace Acrux.Extensions
{
    /// <summary>Window members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class WindowExtensions
    {
        [ClientObsolete("Call Show.")]
        public static void Open(this Window window) => window.Open();
    }

    /// <summary>DropDownButton members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class DropDownButtonExtensions
    {
        [ClientObsolete("Open the button's Flyout instead.")]
        public static readonly StyledProperty<bool> IsDropDownOpenProperty = DropDownButton.IsDropDownOpenProperty;

        [ClientObsolete("Open the button's Flyout instead.")]
        public static bool GetIsDropDownOpen(DropDownButton button) => button.IsDropDownOpen;

        [ClientObsolete("Open the button's Flyout instead.")]
        public static void SetIsDropDownOpen(DropDownButton button, bool value) => button.IsDropDownOpen = value;
    }

    /// <summary>Flyout members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class FlyoutExtensions
    {
        [ClientObsolete("Set FlyoutPresenterClasses (it has no styled property).")]
        public static readonly StyledProperty<string> FlyoutPresenterClassesProperty = Flyout.FlyoutPresenterClassesProperty;
    }
}
