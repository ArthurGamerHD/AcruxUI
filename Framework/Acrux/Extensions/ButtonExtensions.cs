using System;
using Acrux.Controls;
using Acrux.Core;

namespace Acrux.Extensions
{
    /// <summary>Button members Acrux had before matching Avalonia, for clients built against them.</summary>
    public static class ButtonExtensions
    {
        [ClientObsolete("Handle Click (or set Command).")]
        public static Action GetClicked(Button button) => button.Clicked;

        [ClientObsolete("Handle Click (or set Command).")]
        public static void SetClicked(Button button, Action value) => button.Clicked = value;

        [ClientObsolete("Set Content.")]
        public static string GetText(Button button) => button.Text;

        [ClientObsolete("Set Content.")]
        public static void SetText(Button button, string value) => button.Text = value;

        [ClientObsolete("Set SpaceEngineersButton.Selected from a binding instead.")]
        public static Func<bool> GetSelectedProvider(Button button) => button.SelectedProvider;

        [ClientObsolete("Set SpaceEngineersButton.Selected from a binding instead.")]
        public static void SetSelectedProvider(Button button, Func<bool> value) => button.SelectedProvider = value;
    }
}
