namespace Acrux.Addons
{
    /// <summary>ColorModel (Avalonia.Controls): the components a <see cref="ColorView"/> edits.</summary>
    public enum ColorModel
    {
        /// <summary>Hue (0-360), saturation (0-100), value (0-100).</summary>
        Hsva,
        /// <summary>Red, green, blue (0-255).</summary>
        Rgba
    }

    /// <summary>ColorComponent (Avalonia.Controls): which component of the model a ColorSlider edits.</summary>
    public enum ColorComponent
    {
        Alpha = 0,
        /// <summary>Hue or red.</summary>
        Component1 = 1,
        /// <summary>Saturation or green.</summary>
        Component2 = 2,
        /// <summary>Value or blue.</summary>
        Component3 = 3
    }
}
