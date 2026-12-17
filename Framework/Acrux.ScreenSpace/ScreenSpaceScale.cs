using System;
using VRageMath;

namespace Acrux.ScreenSpace
{
    /// <summary>
    /// The game's GUI scale: its screens are drawn for 1080 lines and scaled with the screen's height, as are the
    /// Space Engineers theme's sizes (1080p pixels). A host passes <see cref="For"/> to
    /// <see cref="Acrux.Core.VisualTree.ArrangeViewport"/> so a view written in 1080p pixels fills any screen as the
    /// game's own do.
    /// </summary>
    public static class ScreenSpaceScale
    {
        public const float ReferenceHeight = 1080f;

        /// <summary>Pixels per 1080p pixel on a viewport of this size.</summary>
        public static float For(Vector2 viewportSize)
        {
            return viewportSize.Y > 0f ? Math.Max(0.01f, viewportSize.Y / ReferenceHeight) : 1f;
        }
    }
}
