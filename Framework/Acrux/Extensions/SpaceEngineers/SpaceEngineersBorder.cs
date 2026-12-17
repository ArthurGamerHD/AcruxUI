using System;
using Acrux.Controls;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>
    /// Border features of Space Engineers' screens: a texture generated at runtime (rounded boxes, or painted by the
    /// mod pixel by pixel), a drop shadow, and clicks on a plain border.
    /// </summary>
    public static class SpaceEngineersBorder
    {
        /// <summary>Draws the background and border from a generated texture instead of sprites.</summary>
        public static bool GetUseGeneratedTexture(Border border) => border.UseGeneratedTexture;
        public static void SetUseGeneratedTexture(Border border, bool value) => border.UseGeneratedTexture = value;

        /// <summary>Name of the generated texture, to share one between borders.</summary>
        public static string GetGeneratedTextureName(Border border) => border.GeneratedTextureName;
        public static void SetGeneratedTextureName(Border border, string value) => border.GeneratedTextureName = value;

        /// <summary>Paints the generated texture; the border owns the texture while one is set.</summary>
        public static Action<PixelCanvas> GetCustomTexturePainter(Border border) => border.CustomTexturePainter;
        public static void SetCustomTexturePainter(Border border, Action<PixelCanvas> value) => border.CustomTexturePainter = value;

        public static Color GetShadowColor(Border border) => border.ShadowColor;
        public static void SetShadowColor(Border border, Color value) => border.ShadowColor = value;
        public static Vector2 GetShadowOffset(Border border) => border.ShadowOffset;
        public static void SetShadowOffset(Border border, Vector2 value) => border.ShadowOffset = value;

        /// <summary>Whether the border takes clicks (Clicked, SecondaryClicked).</summary>
        public static bool GetInteractive(Border border) => border.Interactive;
        public static void SetInteractive(Border border, bool value) => border.Interactive = value;
        public static Action GetClicked(Border border) => border.Clicked;
        public static void SetClicked(Border border, Action value) => border.Clicked = value;
        public static Action GetSecondaryClicked(Border border) => border.SecondaryClicked;
        public static void SetSecondaryClicked(Border border, Action value) => border.SecondaryClicked = value;
    }
}
