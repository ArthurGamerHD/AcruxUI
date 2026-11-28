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
    public sealed class ColorView : TemplatedControl
    {
        static ColorView() { }

        /// <summary>The default samples: the sign palette basics (white, black, the primaries, hazard yellow...).</summary>
        public static readonly IList<Color> DefaultPalette = new[]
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

        /// <summary>The sample colors shown above the components (8 fit a row); a click picks one.</summary>
        public IList<Color> PaletteColors
        {
            get { return GetValue(PaletteColorsProperty); }
            set { SetValue(PaletteColorsProperty, value); }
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
        public string HexText
        {
            get { return ToHex(Color, IsAlphaVisible); }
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
            if (property == ColorProperty)
            {
                // Set from outside: its HSV, keeping the hue where the color has none.
                _hsv = HsvColor.FromColor(Color, _hsv);
                SyncParts(true);
            }
            else if (property == ColorModelProperty || property == IsAlphaVisibleProperty ||
                     property == PaletteColorsProperty || property == IsColorPaletteVisibleProperty ||
                     property == IsColorModelVisibleProperty || property == IsHexInputVisibleProperty ||
                     property == IsComponentTextInputVisibleProperty)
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
                if (index == 0)
                    h = Math.Max(0d, Math.Min(359.999d, value));
                else if (index == 1)
                    s = Math.Max(0d, Math.Min(100d, value)) / 100d;
                else
                    v = Math.Max(0d, Math.Min(100d, value)) / 100d;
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
            if (!TryParseHex(text, Color.A, out color))
                return;
            Commit(color, HsvColor.FromColor(color, _hsv));
        }

        void OnSwatchClicked(Color color)
        {
            Commit(color, HsvColor.FromColor(color, _hsv));
        }

        void Commit(Color color, HsvColor hsv)
        {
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
                    if (slider != null && (full || slider.Color != color))
                    {
                        slider.ColorModel = i == 3 ? ColorModel.Rgba : model;
                        slider.HsvColor = _hsv;
                        slider.Color = color;
                    }
                    TextBox box = _boxes[i];
                    if (box != null)
                    {
                        box.IsVisible = IsComponentTextInputVisible;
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
                    _alphaRow.IsVisible = alpha;
                if (_hexTextBox != null)
                {
                    _hexTextBox.IsVisible = IsHexInputVisible;
                    string hex = ToHex(color, alpha);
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
                    _preview.Background = new SolidColorBrush(color);
                if (_palette != null)
                {
                    _palette.IsVisible = IsColorPaletteVisible && PaletteColors != null && PaletteColors.Count > 0;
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

        static byte ToByte(double value)
        {
            return (byte)Math.Max(0d, Math.Min(255d, Math.Round(value)));
        }

        // ------------------------------------------------------------------ hex

        /// <summary>#RRGGBB, or #RRGGBBAA with <paramref name="alpha"/> (the alpha trailing, as Avalonia's default).</summary>
        public static string ToHex(Color color, bool alpha)
        {
            string hex = "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
            return alpha ? hex + color.A.ToString("X2") : hex;
        }

        /// <summary>
        /// Reads #RGB, #RRGGBB or #RRGGBBAA (the # optional); a color without alpha keeps <paramref name="alpha"/>.
        /// </summary>
        public static bool TryParseHex(string text, byte alpha, out Color color)
        {
            color = default(Color);
            if (text == null)
                return false;
            text = text.Trim();
            if (text.StartsWith("#", StringComparison.Ordinal))
                text = text.Substring(1);
            if (text.Length == 3)
                text = new string(new[] { text[0], text[0], text[1], text[1], text[2], text[2] });
            if (text.Length != 6 && text.Length != 8)
                return false;
            uint value;
            if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
                return false;
            if (text.Length == 6)
                color = new Color((byte)(value >> 16), (byte)(value >> 8), (byte)value, alpha);
            else
                color = new Color((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }
    }
}
