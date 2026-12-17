using Acrux.Controls;
using Acrux.Core.PropertySystem;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>A window as a Space Engineers screen: whether the screen is up, and whether Escape closes it.</summary>
    public static class SpaceEngineersWindow
    {
        /// <summary>Whether the window's screen is open (or the window is shown over its owner).</summary>
        public static bool GetIsOpen(Window window) => window.IsOpen;

        /// <summary>Whether the game's Escape key closes the window (true by default).</summary>
        public static bool GetCloseOnEscape(Window window) => window.CloseOnEscape;
        public static void SetCloseOnEscape(Window window, bool value) => window.CloseOnEscape = value;
    }

    /// <summary>A progress bar filling from its far end, as some of Keen's meters.</summary>
    public static class SpaceEngineersProgressBar
    {
        public static readonly StyledProperty<bool> IsReversedProperty = ProgressBar.IsReversedProperty;

        public static bool GetIsReversed(ProgressBar bar) => bar.IsReversed;
        public static void SetIsReversed(ProgressBar bar, bool value) => bar.IsReversed = value;
    }
}
