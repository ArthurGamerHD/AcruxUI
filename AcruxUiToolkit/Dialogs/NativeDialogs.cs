using System;

namespace Acrux.Dialogs
{
    /// <summary>Dialogs drawn by the game itself rather than by Acrux.</summary>
    public static class NativeDialogs
    {
        /// <summary>
        /// True from <see cref="OpenNativeTextBox"/> until the text box has closed, so a mod screen under it can ignore
        /// keys meant for the text box.
        /// </summary>
        public static bool IsNativeTextBoxOpen
        {
            get { return NativeTextBoxSession.IsOpen; }
        }

        /// <summary>
        /// Opens the game's text editor window (the one LCD panels edit their text in) for the local player, without a
        /// block in the world. <paramref name="result"/> gets the text when the player closes the window. Opening another
        /// text box closes this one without calling its <paramref name="result"/>.
        /// </summary>
        /// <param name="title">Window title; empty shows a default.</param>
        /// <param name="subtitle">Line under the title.</param>
        /// <param name="existingText">Text the window starts with.</param>
        /// <param name="result">Receives the text on close; may be null.</param>
        /// <param name="readOnly">Shows the text without letting the player edit it.</param>
        public static void OpenNativeTextBox(string title, string subtitle, string existingText, Action<string> result,
            bool readOnly = false)
        {
            NativeTextBoxSession.Open(title, subtitle, existingText, result, readOnly);
        }
    }
}
