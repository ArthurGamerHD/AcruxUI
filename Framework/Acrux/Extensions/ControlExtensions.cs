using Acrux.Core;

namespace Acrux.Extensions
{
    /// <summary>Control members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ControlExtensions
    {
        [ClientObsolete("Use Classes (Add, Remove, Set).")]
        public static string GetStyleClass(Control control) => control.StyleClass;

        [ClientObsolete("Use Classes (Add, Remove, Set).")]
        public static void SetStyleClass(Control control, string value) => control.StyleClass = value;

        [ClientObsolete("Call Classes.Set.")]
        public static void SetStyleClass(this Control control, string name, bool enabled) => control.SetStyleClass(name, enabled);

        [ClientObsolete("Call Classes.Contains(\":name\").")]
        public static bool HasPseudoClass(this Control control, string pseudoClass) => control.HasPseudoClass(pseudoClass);
    }

    /// <summary>Visual members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class VisualExtensions
    {
        [ClientObsolete("Use IsVisible.")]
        public static bool GetVisible(Visual visual) => visual.Visible;

        [ClientObsolete("Set IsVisible.")]
        public static void SetVisible(Visual visual, bool value) => visual.Visible = value;

        [ClientObsolete("Use IsEnabled.")]
        public static bool GetEnabled(Visual visual) => visual.Enabled;

        [ClientObsolete("Set IsEnabled.")]
        public static void SetEnabled(Visual visual, bool value) => visual.Enabled = value;
    }
}
