using System;
using System.Collections.Generic;
using System.Globalization;
using Acrux.Controls;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Layout;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Addons
{
    /// <summary>
    /// ColorView (Avalonia.Controls.ColorPicker package), its Components tab: a row of sample colors, an RGB / HSV switch with the hex
    /// value, and one gradient slider and value box per component (hue or red, saturation or green, value or blue,
    /// optionally alpha). Every slider's track shows the colors its component runs through with the other components
    /// where they are, so they follow each other as any one moves.
    /// <para>
    /// Template parts (all optional): PART_Palette (a Panel the swatches are added to), PART_RgbButton and
    /// PART_HsvButton (ToggleButtons), PART_HexTextBox, PART_Component{1,2,3}Slider / PART_AlphaSlider (ColorSliders),
    /// PART_Component{1,2,3}TextBox / PART_AlphaTextBox, PART_Component{1,2,3}Label (TextBlocks named "R" / "H" ...),
    /// PART_AlphaRow (shown with <see cref="IsAlphaVisible"/>), PART_Preview (a Border filled with the color).
    /// </para>
    /// </summary>
    /// <summary>AlphaComponentPosition (Avalonia): where the alpha goes in hex text.</summary>
    public enum AlphaComponentPosition
    {
        Leading,
        Trailing
    }

    /// <summary>IColorPalette (Avalonia): colors in columns, each with shades in rows.</summary>
    public interface IColorPalette
    {
        int ColorCount { get; }
        int ShadeCount { get; }
        Color GetColor(int colorIndex, int shadeIndex);
    }

    public sealed class ColorView : TemplatedControl
    {
        static ColorView() { }

        /// <summary>The default samples: the sign palette basics (white, black, the primaries, hazard yellow...).</summary>
        internal static readonly IList<Color> DefaultPalette = new[]
        {
            new Color(255, 255, 255), new Color(0, 0, 0), new Color(128, 128, 128), new Color(220, 40, 40),
            new Color(246, 190, 14), new Color(40, 170, 70), new Color(40, 110, 220), new Color(150, 60, 200)
        };

        static readonly string[] RgbLabels = { "R", "G", "B" };
        static readonly string[] HsvLabels = { "H", "S", "V" };

        public static readonly StyledProperty<Color> ColorProperty =
            StyledProperty.Register<ColorView, Color>(nameof(Color), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<ColorModel> ColorModelProperty =
            StyledProperty.Register<ColorView, ColorModel>(nameof(ColorModel), ColorModel.Rgba, UiInvalidation.Render);
        public static readonly StyledProperty<IList<Color>> PaletteColorsProperty =
            StyledProperty.Register<ColorView, IList<Color>>(nameof(PaletteColors), DefaultPalette, UiInvalidation.Measure);
        public static readonly StyledProperty<int> PaletteColumnCountProperty =
            StyledProperty.Register<ColorView, int>(nameof(PaletteColumnCount), 8, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsAlphaVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsAlphaVisible), false, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsColorPaletteVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsColorPaletteVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsColorModelVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsColorModelVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsHexInputVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsHexInputVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsComponentTextInputVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsComponentTextInputVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsAlphaEnabledProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsAlphaEnabled), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsColorComponentsVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsColorComponentsVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsComponentSliderVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsComponentSliderVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsColorPreviewVisibleProperty =
            StyledProperty.Register<ColorView, bool>(nameof(IsColorPreviewVisible), true, UiInvalidation.Measure);
        public static readonly StyledProperty<AlphaComponentPosition> HexInputAlphaPositionProperty =
            StyledProperty.Register<ColorView, AlphaComponentPosition>(nameof(HexInputAlphaPosition), AlphaComponentPosition.Trailing, UiInvalidation.Render);
        public static readonly StyledProperty<int> MinHueProperty =
            StyledProperty.Register<ColorView, int>(nameof(MinHue), 0, UiInvalidation.Render);
        public static readonly StyledProperty<int> MaxHueProperty =
            StyledProperty.Register<ColorView, int>(nameof(MaxHue), 359, UiInvalidation.Render);
        public static readonly StyledProperty<int> MinSaturationProperty =
            StyledProperty.Register<ColorView, int>(nameof(MinSaturation), 0, UiInvalidation.Render);
        public static readonly StyledProperty<int> MaxSaturationProperty =
            StyledProperty.Register<ColorView, int>(nameof(MaxSaturation), 100, UiInvalidation.Render);
        public static readonly StyledProperty<int> MinValueProperty =
            StyledProperty.Register<ColorView, int>(nameof(MinValue), 0, UiInvalidation.Render);
        public static readonly StyledProperty<int> MaxValueProperty =
            StyledProperty.Register<ColorView, int>(nameof(MaxValue), 100, UiInvalidation.Render);
        public static readonly StyledProperty<IColorPalette> PaletteProperty =
            StyledProperty.Register<ColorView, IColorPalette>(nameof(Palette), null, UiInvalidation.Measure);

        Panel _palette;
        ToggleButton _rgbButton;
        ToggleButton _hsvButton;
        TextBox _hexTextBox;
        Border _preview;
        Control _alphaRow;
        readonly ColorSlider[] _sliders = new ColorSlider[4];
        readonly TextBox[] _boxes = new TextBox[4];
        readonly TextBlock[] _labels = new TextBlock[3];
        IList<Color> _builtPalette;
        HsvColor _hsv = new HsvColor(0d, 0d, 1d);
        bool _syncing;

        public ColorView()
        {
        }

        /// <summary>The color, RGB with alpha.</summary>
        public Color Color
        {
            get { return GetValue(ColorProperty); }
            set { SetValue(ColorProperty, value); }
        }

        /// <summary>Whether the components are red, green and blue or hue, saturation and value.</summary>
        public ColorModel ColorModel
        {
            get { return GetValue(ColorModelProperty); }
            set { SetValue(ColorModelProperty, value); }
        }

        /// <summary>
        /// The sample colors shown above the components, <see cref="PaletteColumnCount"/> a row; a click picks one.
        /// </summary>
        public IList<Color> PaletteColors
        {
            get { return GetValue(PaletteColorsProperty); }
            set { SetValue(PaletteColorsProperty, value); }
        }

        /// <summary>
        /// PaletteColumnCount (Avalonia): the samples in a row, when PART_Palette is a UniformGrid. 8 by default, which
        /// fits the default samples.
        /// </summary>
        public int PaletteColumnCount
        {
            get { return GetValue(PaletteColumnCountProperty); }
            set { SetValue(PaletteColumnCountProperty, value); }
        }

        public bool IsAlphaVisible
        {
            get { return GetValue(IsAlphaVisibleProperty); }
            set { SetValue(IsAlphaVisibleProperty, value); }
        }

        public bool IsColorPaletteVisible
        {
            get { return GetValue(IsColorPaletteVisibleProperty); }
            set { SetValue(IsColorPaletteVisibleProperty, value); }
        }

        public bool IsColorModelVisible
        {
            get { return GetValue(IsColorModelVisibleProperty); }
            set { SetValue(IsColorModelVisibleProperty, value); }
        }

        public bool IsHexInputVisible
        {
            get { return GetValue(IsHexInputVisibleProperty); }
            set { SetValue(IsHexInputVisibleProperty, value); }
        }

        public bool IsComponentTextInputVisible
        {
            get { return GetValue(IsComponentTextInputVisibleProperty); }
            set { SetValue(IsComponentTextInputVisibleProperty, value); }
        }

        /// <summary>Whether alpha can be edited; when false the color stays opaque and the alpha row is disabled.</summary>
        public bool IsAlphaEnabled
        {
            get { return GetValue(IsAlphaEnabledProperty); }
            set { SetValue(IsAlphaEnabledProperty, value); }
        }

        /// <summary>Whether the component rows (labels, sliders, boxes) are shown.</summary>
        public bool IsColorComponentsVisible
        {
            get { return GetValue(IsColorComponentsVisibleProperty); }
            set { SetValue(IsColorComponentsVisibleProperty, value); }
        }

        public bool IsComponentSliderVisible
        {
            get { return GetValue(IsComponentSliderVisibleProperty); }
            set { SetValue(IsComponentSliderVisibleProperty, value); }
        }

        /// <summary>Whether PART_Preview (when the template has one) is shown.</summary>
        public bool IsColorPreviewVisible
        {
            get { return GetValue(IsColorPreviewVisibleProperty); }
            set { SetValue(IsColorPreviewVisibleProperty, value); }
        }

        /// <summary>Where the alpha goes in the hex text when alpha is shown: #AARRGGBB (Leading) or #RRGGBBAA
        /// (Trailing, the default here; Avalonia defaults to Leading).</summary>
        public AlphaComponentPosition HexInputAlphaPosition
        {
            get { return GetValue(HexInputAlphaPositionProperty); }
            set { SetValue(HexInputAlphaPositionProperty, value); }
        }

        /// <summary>The lowest hue (degrees) the HSV hue slider and box allow.</summary>
        public int MinHue
        {
            get { return GetValue(MinHueProperty); }
            set { SetValue(MinHueProperty, value); }
        }

        public int MaxHue
        {
            get { return GetValue(MaxHueProperty); }
            set { SetValue(MaxHueProperty, value); }
        }

        /// <summary>The lowest saturation (percent) the HSV saturation slider and box allow.</summary>
        public int MinSaturation
        {
            get { return GetValue(MinSaturationProperty); }
            set { SetValue(MinSaturationProperty, value); }
        }

        public int MaxSaturation
        {
            get { return GetValue(MaxSaturationProperty); }
            set { SetValue(MaxSaturationProperty, value); }
        }

        /// <summary>The lowest value (percent) the HSV value slider and box allow.</summary>
        public int MinValue
        {
            get { return GetValue(MinValueProperty); }
            set { SetValue(MinValueProperty, value); }
        }

        public int MaxValue
        {
            get { return GetValue(MaxValueProperty); }
            set { SetValue(MaxValueProperty, value); }
        }

        /// <summary>A palette for the samples: sets <see cref="PaletteColors"/> to its colors, shade by shade, and
        /// <see cref="PaletteColumnCount"/> to its color count.</summary>
        public IColorPalette Palette
        {
            get { return GetValue(PaletteProperty); }
            set { SetValue(PaletteProperty, value); }
        }

        /// <summary>The color as hue (degrees), saturation, value and alpha (0-1); keeps the hue of grays.</summary>
        public HsvColor HsvColor
        {
            get { return _hsv; }
            set
            {
                _hsv = value;
                SetColor(value.ToColor(), value, true);
            }
        }

        /// <summary>ColorChanged (Avalonia): the user changed the color (a slider, a box, the hex value, a sample).</summary>
        public Action<Color> ColorChanged { get; set; }

        /// <summary>The color as #RRGGBB, or #RRGGBBAA when alpha is shown.</summary>
        internal string HexText
        {
            get { return FormatHex(Color); }
        }

        protected override void OnApplyTemplate()
        {
            DetachParts();
            _palette = GetTemplateChild<Panel>("PART_Palette");
            _rgbButton = GetTemplateChild<ToggleButton>("PART_RgbButton");
            _hsvButton = GetTemplateChild<ToggleButton>("PART_HsvButton");
            _hexTextBox = GetTemplateChild<TextBox>("PART_HexTextBox");
            _preview = GetTemplateChild<Border>("PART_Preview");
            _alphaRow = GetTemplateChild<Control>("PART_AlphaRow");
            for (int i = 0; i < 3; i++)
            {
                _sliders[i] = GetTemplateChild<ColorSlider>("PART_Component" + (i + 1) + "Slider");
                _boxes[i] = GetTemplateChild<TextBox>("PART_Component" + (i + 1) + "TextBox");
                _labels[i] = GetTemplateChild<TextBlock>("PART_Component" + (i + 1) + "Label");
            }
            _sliders[3] = GetTemplateChild<ColorSlider>("PART_AlphaSlider");
            _boxes[3] = GetTemplateChild<TextBox>("PART_AlphaTextBox");

            if (_rgbButton != null)
                _rgbButton.Clicked = delegate { PickModel(ColorModel.Rgba); };
            if (_hsvButton != null)
                _hsvButton.Clicked = delegate { PickModel(ColorModel.Hsva); };
            if (_hexTextBox != null)
                _hexTextBox.TextChanged = OnHexChanged;
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                if (_sliders[i] != null)
                {
                    _sliders[i].ColorComponent = i == 3 ? ColorComponent.Alpha : (ColorComponent)(i + 1);
                    _sliders[i].ColorChanged = color => OnSliderChanged(index);
                }
                if (_boxes[i] != null)
                    _boxes[i].TextChanged = text => OnBoxChanged(index, text);
            }
            _builtPalette = null;
            SyncParts(true);
        }

        protected override void OnTemplateChanging()
        {
            DetachParts();
            base.OnTemplateChanging();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (_syncing)
                return;
            if (property == PaletteProperty)
            {
                ApplyPalette();
                return;
            }
            if (property == ColorProperty)
            {
                // Set from outside: its HSV, keeping the hue where the color has none.
                _hsv = HsvColor.FromColor(Color, _hsv);
                SyncParts(true);
            }
            else if (property == ColorModelProperty || property == IsAlphaVisibleProperty ||
                     property == PaletteColorsProperty || property == PaletteColumnCountProperty ||
                     property == IsColorPaletteVisibleProperty ||
                     property == IsColorModelVisibleProperty || property == IsHexInputVisibleProperty ||
                     property == IsComponentTextInputVisibleProperty || property == IsAlphaEnabledProperty ||
                     property == IsColorComponentsVisibleProperty || property == IsComponentSliderVisibleProperty ||
                     property == IsColorPreviewVisibleProperty || property == HexInputAlphaPositionProperty ||
                     property == MinHueProperty || property == MaxHueProperty || property == MinSaturationProperty ||
                     property == MaxSaturationProperty || property == MinValueProperty || property == MaxValueProperty)
            {
                SyncParts(true);
            }
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureStyleApplied();
            if (TemplateRoot != null)
                return TemplateRoot.Measure(availableSize);
            return new Vector2(Math.Min(availableSize.X, 320f), Math.Min(availableSize.Y, 200f));
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            SyncParts(false);
            ArrangeTemplate(bounds);
        }

        protected override void DrawSelf(RenderContext context)
        {
            SyncParts(false);
        }

        // ------------------------------------------------------------------ edits

        // A model button: the model, and the buttons back in step (a click on the checked one would uncheck it).
        void PickModel(ColorModel model)
        {
            ColorModel = model;
            SyncParts(true);
        }

        void OnSliderChanged(int index)
        {
            ColorSlider slider = _sliders[index];
            if (slider == null || _syncing)
                return;
            // The slider computed the color in its own model: hue sliders through HSV (keeping the hue), RGB exactly.
            Commit(slider.Color, slider.HsvColor);
        }

        void OnBoxChanged(int index, string text)
        {
            if (_syncing)
                return;
            double value;
            if (!double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out value) || double.IsNaN(value) || double.IsInfinity(value))
                return;
            Color color = Color;
            if (index == 3)
            {
                color.A = ToByte(value);
                Commit(color, new HsvColor(_hsv.H, _hsv.S, _hsv.V, color.A / 255d));
                return;
            }
            if (ColorModel == ColorModel.Hsva)
            {
                double h = _hsv.H, s = _hsv.S, v = _hsv.V;
                float low, high;
                HsvRange(index, out low, out high);
                value = Math.Max(low, Math.Min(high, value));
                if (index == 0)
                    h = Math.Min(359.999d, value);
                else if (index == 1)
                    s = value / 100d;
                else
                    v = value / 100d;
                var hsv = new HsvColor(h, s, v, _hsv.A);
                Commit(hsv.ToColor(), hsv);
                return;
            }
            byte b = ToByte(value);
            if (index == 0)
                color.R = b;
            else if (index == 1)
                color.G = b;
            else
                color.B = b;
            Commit(color, HsvColor.FromColor(color, _hsv));
        }

        void OnHexChanged(string text)
        {
            if (_syncing)
                return;
            Color color;
            if (!ParseHex(text, Color.A, out color))
                return;
            Commit(color, HsvColor.FromColor(color, _hsv));
        }

        void OnSwatchClicked(Color color)
        {
            Commit(color, HsvColor.FromColor(color, _hsv));
        }

        void Commit(Color color, HsvColor hsv)
        {
            if (!IsAlphaEnabled && color.A != 255)
            {
                color.A = 255;
                hsv = new HsvColor(hsv.H, hsv.S, hsv.V, 1d);
            }
            bool changed = color != Color;
            _hsv = hsv;
            SetColor(color, hsv, false);
            if (changed)
            {
                Action<Color> handler = ColorChanged;
                if (handler != null)
                    handler(color);
            }
        }

        void SetColor(Color color, HsvColor hsv, bool force)
        {
            _syncing = true;
            try
            {
                SetValue(ColorProperty, color);
            }
            finally
            {
                _syncing = false;
            }
            _hsv = hsv;
            SyncParts(true);
            if (force)
                Invalidate(UiInvalidation.Render);
        }

        // ------------------------------------------------------------------ parts

        /// <summary>
        /// Pushes the color into every part: the sliders (so each track redraws from the others), the boxes and the
        /// hex text (except one being typed in), the model buttons, the component labels and the swatches.
        /// </summary>
        void SyncParts(bool full)
        {
            if (_syncing)
                return;
            _syncing = true;
            try
            {
                Color color = Color;
                ColorModel model = ColorModel;
                bool alpha = IsAlphaVisible;
                for (int i = 0; i < 4; i++)
                {
                    ColorSlider slider = _sliders[i];
                    bool components = IsColorComponentsVisible;
                    if (slider != null && (full || slider.Color != color))
                    {
                        slider.ColorModel = i == 3 ? ColorModel.Rgba : model;
                        slider.HsvColor = _hsv;
                        slider.Color = color;
                        if (i < 3 && model == ColorModel.Hsva)
                        {
                            float low, high;
                            HsvRange(i, out low, out high);
                            slider.Minimum = low;
                            slider.Maximum = high;
                        }
                    }
                    if (slider != null)
                    {
                        slider.IsVisible = components && IsComponentSliderVisible;
                        if (i == 3)
                            slider.IsEnabled = IsAlphaEnabled;
                    }
                    if (i < 3 && _labels[i] != null)
                        _labels[i].IsVisible = components;
                    TextBox box = _boxes[i];
                    if (box != null)
                    {
                        box.IsVisible = components && IsComponentTextInputVisible;
                        if (i == 3)
                            box.IsEnabled = IsAlphaEnabled;
                        if (!box.IsFocused)
                        {
                            string text = FormatComponent(i, color, model);
                            if (box.Text != text)
                                box.Text = text;
                        }
                    }
                }
                string[] names = model == ColorModel.Hsva ? HsvLabels : RgbLabels;
                for (int i = 0; i < 3; i++)
                    if (_labels[i] != null && _labels[i].Text != names[i])
                        _labels[i].Text = names[i];
                if (_alphaRow != null)
                    _alphaRow.IsVisible = alpha && IsColorComponentsVisible;
                if (_hexTextBox != null)
                {
                    _hexTextBox.IsVisible = IsHexInputVisible;
                    string hex = FormatHex(color);
                    if (!_hexTextBox.IsFocused && _hexTextBox.Text != hex)
                        _hexTextBox.Text = hex;
                }
                if (_rgbButton != null)
                {
                    _rgbButton.IsVisible = IsColorModelVisible;
                    _rgbButton.IsChecked = model == ColorModel.Rgba;
                }
                if (_hsvButton != null)
                {
                    _hsvButton.IsVisible = IsColorModelVisible;
                    _hsvButton.IsChecked = model == ColorModel.Hsva;
                }
                if (_preview != null)
                {
                    _preview.IsVisible = IsColorPreviewVisible;
                    _preview.Background = new SolidColorBrush(color);
                }
                if (_palette != null)
                {
                    _palette.IsVisible = IsColorPaletteVisible && PaletteColors != null && PaletteColors.Count > 0;
                    var grid = _palette as UniformGrid;
                    if (grid != null)
                        grid.Columns = Math.Max(1, PaletteColumnCount);
                    if (!ReferenceEquals(_builtPalette, PaletteColors))
                        BuildPalette();
                }
            }
            finally
            {
                _syncing = false;
            }
        }

        void BuildPalette()
        {
            _builtPalette = PaletteColors;
            _palette.ClearChildren();
            if (_builtPalette == null)
                return;
            foreach (Color sample in _builtPalette)
            {
                Color picked = sample;
                var swatch = new Button { StyleClass = "color-swatch" };
                swatch.Background = new SolidColorBrush(picked);
                swatch.Clicked = delegate { OnSwatchClicked(picked); };
                _palette.AddChild(swatch);
            }
        }

        void DetachParts()
        {
            if (_rgbButton != null)
                _rgbButton.Clicked = null;
            if (_hsvButton != null)
                _hsvButton.Clicked = null;
            if (_hexTextBox != null)
                _hexTextBox.TextChanged = null;
            for (int i = 0; i < 4; i++)
            {
                if (_sliders[i] != null)
                    _sliders[i].ColorChanged = null;
                if (_boxes[i] != null)
                    _boxes[i].TextChanged = null;
                _sliders[i] = null;
                _boxes[i] = null;
            }
            _palette = null;
            _rgbButton = _hsvButton = null;
            _hexTextBox = null;
            _preview = null;
            _alphaRow = null;
            _builtPalette = null;
        }

        string FormatComponent(int index, Color color, ColorModel model)
        {
            if (index == 3)
                return color.A.ToString(CultureInfo.InvariantCulture);
            if (model == ColorModel.Hsva)
            {
                double value = index == 0 ? _hsv.H : (index == 1 ? _hsv.S : _hsv.V) * 100d;
                return Math.Round(value).ToString(CultureInfo.InvariantCulture);
            }
            byte b = index == 0 ? color.R : index == 1 ? color.G : color.B;
            return b.ToString(CultureInfo.InvariantCulture);
        }

        // The HSV slider and box range of component index (0 hue, 1 saturation, 2 value), from Min/Max.
        void HsvRange(int index, out float low, out float high)
        {
            int min, max, limit;
            if (index == 0)
            {
                min = MinHue;
                max = MaxHue;
                limit = 360;
            }
            else
            {
                min = index == 1 ? MinSaturation : MinValue;
                max = index == 1 ? MaxSaturation : MaxValue;
                limit = 100;
            }
            low = Math.Max(0, Math.Min(limit, min));
            high = Math.Max(low, Math.Min(limit, max));
        }

        void ApplyPalette()
        {
            IColorPalette palette = Palette;
            if (palette == null)
                return;
            var colors = new List<Color>();
            for (int shade = 0; shade < palette.ShadeCount; shade++)
                for (int column = 0; column < palette.ColorCount; column++)
                    colors.Add(palette.GetColor(column, shade));
            PaletteColumnCount = Math.Max(1, palette.ColorCount);
            PaletteColors = colors;
        }

        string FormatHex(Color color)
        {
            if (!IsAlphaVisible || HexInputAlphaPosition == AlphaComponentPosition.Trailing)
                return Acrux.Extensions.ColorHexExtensions.ToHex(color, IsAlphaVisible);
            return "#" + color.A.ToString("X2") + Acrux.Extensions.ColorHexExtensions.ToHex(color, false).Substring(1);
        }

        bool ParseHex(string text, byte alpha, out Color color)
        {
            if (!Acrux.Extensions.ColorHexExtensions.TryParseHex(text, alpha, out color))
                return false;
            string digits = text.Trim().TrimStart('#');
            if (digits.Length == 8 && HexInputAlphaPosition == AlphaComponentPosition.Leading)
                color = new Color(color.G, color.B, color.A, color.R);
            return true;
        }

        static byte ToByte(double value)
        {
            return (byte)Math.Max(0d, Math.Min(255d, Math.Round(value)));
        }

        // ------------------------------------------------------------------ hex

        [ClientObsolete("Use Acrux.Extensions.ColorHexExtensions.ToHex, for any color.")]
        public static string ToHex(Color color, bool alpha) => Acrux.Extensions.ColorHexExtensions.ToHex(color, alpha);

        [ClientObsolete("Use Acrux.Extensions.ColorHexExtensions.TryParseHex, for any color.")]
        public static bool TryParseHex(string text, byte alpha, out Color color) =>
            Acrux.Extensions.ColorHexExtensions.TryParseHex(text, alpha, out color);
    }
}
