using Acrux.Controls;
using Acrux.Core.PropertySystem;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>Space Engineers' toggle switch: the sliding thumb's look and animation, and the dimmed off state.</summary>
    public static class SpaceEngineersToggleSwitch
    {
        public static readonly StyledProperty<int> TransitionFramesProperty = ToggleSwitch.TransitionFramesProperty;
        public static readonly StyledProperty<float> DarkenProperty = ToggleSwitch.DarkenProperty;
        public static readonly StyledProperty<BackgroundBrush> ThumbBackgroundProperty = ToggleSwitch.ThumbBackgroundProperty;
        public static readonly StyledProperty<Color> ThumbShadowProperty = ToggleSwitch.ThumbShadowProperty;
        public static readonly StyledProperty<Vector2> ThumbShadowOffsetProperty = ToggleSwitch.ThumbShadowOffsetProperty;

        /// <summary>Frames the thumb takes to slide across.</summary>
        public static int GetTransitionFrames(ToggleSwitch toggle) => toggle.TransitionFrames;
        public static void SetTransitionFrames(ToggleSwitch toggle, int value) => toggle.TransitionFrames = value;

        /// <summary>How much the switch is darkened, 0 to 1.</summary>
        public static float GetDarken(ToggleSwitch toggle) => toggle.Darken;
        public static void SetDarken(ToggleSwitch toggle, float value) => toggle.Darken = value;
        public static BackgroundBrush GetThumbBackground(ToggleSwitch toggle) => toggle.ThumbBackground;
        public static void SetThumbBackground(ToggleSwitch toggle, BackgroundBrush value) => toggle.ThumbBackground = value;
        public static Color GetThumbShadow(ToggleSwitch toggle) => toggle.ThumbShadow;
        public static void SetThumbShadow(ToggleSwitch toggle, Color value) => toggle.ThumbShadow = value;
        public static Vector2 GetThumbShadowOffset(ToggleSwitch toggle) => toggle.ThumbShadowOffset;
        public static void SetThumbShadowOffset(ToggleSwitch toggle, Vector2 value) => toggle.ThumbShadowOffset = value;
    }
}
