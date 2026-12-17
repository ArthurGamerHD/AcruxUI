using System;
using Acrux.Controls;
using Acrux.Core.PropertySystem;
using VRageMath;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>
    /// Space Engineers' button look and behaviour: a texture icon beside or instead of the content, the separator lines
    /// of Keen's lists, drop shadows, shapes, text scale in the game's units, selection and right-click.
    /// </summary>
    public static class SpaceEngineersButton
    {
        public static readonly StyledProperty<ButtonShape> ShapeProperty = Button.ShapeProperty;
        public static readonly StyledProperty<float> ScaleProperty = Button.ScaleProperty;
        public static readonly StyledProperty<float> IconScaleProperty = Button.IconScaleProperty;
        public static readonly StyledProperty<float> TextScaleProperty = Button.TextScaleProperty;
        public static readonly StyledProperty<bool> UseMissingIconFallbackProperty = Button.UseMissingIconFallbackProperty;
        public static readonly StyledProperty<Color> SeparatorProperty = Button.SeparatorProperty;
        public static readonly StyledProperty<float> SeparatorInsetProperty = Button.SeparatorInsetProperty;
        public static readonly StyledProperty<float> SeparatorThicknessProperty = Button.SeparatorThicknessProperty;
        public static readonly StyledProperty<Color> ShadowProperty = Button.ShadowProperty;
        public static readonly StyledProperty<Vector2> ShadowOffsetProperty = Button.ShadowOffsetProperty;

        public static ButtonShape GetShape(Button button) => button.Shape;
        public static void SetShape(Button button, ButtonShape value) => button.Shape = value;

        /// <summary>Scale of the whole button's drawing.</summary>
        public static float GetScale(Button button) => button.Scale;
        public static void SetScale(Button button, float value) => button.Scale = value;

        /// <summary>Text scale in Space Engineers' font units.</summary>
        public static float GetTextScale(Button button) => button.TextScale;
        public static void SetTextScale(Button button, float value) => button.TextScale = value;

        /// <summary>Texture (subtype or path) drawn as the button's icon.</summary>
        public static string GetIcon(Button button) => button.Icon;
        public static void SetIcon(Button button, string value) => button.Icon = value;
        public static float GetIconScale(Button button) => button.IconScale;
        public static void SetIconScale(Button button, float value) => button.IconScale = value;
        public static float GetIconRotation(Button button) => button.IconRotation;
        public static void SetIconRotation(Button button, float value) => button.IconRotation = value;

        /// <summary>Whether a missing icon texture draws the game's placeholder rather than nothing.</summary>
        public static bool GetUseMissingIconFallback(Button button) => button.UseMissingIconFallback;
        public static void SetUseMissingIconFallback(Button button, bool value) => button.UseMissingIconFallback = value;

        /// <summary>Colour of the separator line under the button (Keen's list rows).</summary>
        public static Color GetSeparator(Button button) => button.Separator;
        public static void SetSeparator(Button button, Color value) => button.Separator = value;
        public static float GetSeparatorInset(Button button) => button.SeparatorInset;
        public static void SetSeparatorInset(Button button, float value) => button.SeparatorInset = value;
        public static float GetSeparatorThickness(Button button) => button.SeparatorThickness;
        public static void SetSeparatorThickness(Button button, float value) => button.SeparatorThickness = value;
        public static bool GetShowTopSeparator(Button button) => button.ShowTopSeparator;
        public static void SetShowTopSeparator(Button button, bool value) => button.ShowTopSeparator = value;

        public static Color GetShadowColor(Button button) => button.ShadowColor;
        public static void SetShadowColor(Button button, Color value) => button.ShadowColor = value;
        public static Vector2 GetShadowOffset(Button button) => button.ShadowOffset;
        public static void SetShadowOffset(Button button, Vector2 value) => button.ShadowOffset = value;

        /// <summary>Marks the button selected (the :selected pseudo-class), as the current entry of a Keen list.</summary>
        public static bool GetSelected(Button button) => button.Selected;
        public static void SetSelected(Button button, bool value) => button.Selected = value;

        /// <summary>Called on a right click; a button with one takes secondary clicks.</summary>
        public static Action GetSecondaryClicked(Button button) => button.SecondaryClicked;
        public static void SetSecondaryClicked(Button button, Action value) => button.SecondaryClicked = value;
    }
}
