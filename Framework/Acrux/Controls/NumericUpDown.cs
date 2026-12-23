using System;
using System.Globalization;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Data.Converters;
using Acrux.Interactivity;
using Acrux.Layout;
using Acrux.Styling;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Avalonia's Location: which side something sits on.</summary>
    public enum Location
    {
        Left,
        Right
    }

    /// <summary>Avalonia's NumericUpDownValueChangedEventArgs: the value before and after a change.</summary>
    public class NumericUpDownValueChangedEventArgs : RoutedEventArgs
    {
        public NumericUpDownValueChangedEventArgs(RoutedEvent routedEvent, double oldValue, double newValue)
            : base(routedEvent)
        {
            OldValue = oldValue;
            NewValue = newValue;
        }

        public double OldValue { get; }
        public double NewValue { get; }
    }

    /// <summary>
    /// Numeric editor composed from a TextBox and two Buttons supplied by its
    /// control template. The control itself has no dependency on a host input API.
    /// </summary>
    public sealed class NumericUpDown : TemplatedControl
    {
        static NumericUpDown() { }

        Button _decreaseButton;
        TextBox _textBox;
        Button _increaseButton;
        Grid _layoutRoot;
        bool _synchronizingText;
        // The arrangement the parts were last put in (-1: none yet).
        int _appliedLocation = -1;
        bool _hasAppliedCompact;
        bool _appliedCompact;

        public static readonly StyledProperty<double> MinimumProperty =
            StyledProperty.Register<NumericUpDown, double>(
                nameof(Minimum), double.MinValue, UiInvalidation.Render);
        public static readonly StyledProperty<double> MaximumProperty =
            StyledProperty.Register<NumericUpDown, double>(
                nameof(Maximum), double.MaxValue, UiInvalidation.Render);
        public static readonly StyledProperty<double> ValueProperty =
            StyledProperty.Register<NumericUpDown, double>(
                nameof(Value), 0d, UiInvalidation.Render);
        public static readonly StyledProperty<double> IncrementProperty =
            StyledProperty.Register<NumericUpDown, double>(nameof(Increment), 1d);
        public static readonly StyledProperty<string> FormatStringProperty =
            StyledProperty.Register<NumericUpDown, string>(nameof(FormatString), DEFAULT_FORMAT);
        public static readonly StyledProperty<bool> ShowButtonSpinnerProperty =
            StyledProperty.Register<NumericUpDown, bool>(
                nameof(ShowButtonSpinner), true, UiInvalidation.Measure);

        public static readonly StyledProperty<string> TextProperty =
            StyledProperty.Register<NumericUpDown, string>(nameof(Text), string.Empty);
        public static readonly StyledProperty<HorizontalAlignment> TextAlignmentProperty =
            StyledProperty.Register<NumericUpDown, HorizontalAlignment>(nameof(TextAlignment), HorizontalAlignment.Left);
        public static readonly StyledProperty<bool> IsReadOnlyProperty =
            StyledProperty.Register<NumericUpDown, bool>(nameof(IsReadOnly), false);
        public static readonly StyledProperty<bool> AllowSpinProperty =
            StyledProperty.Register<NumericUpDown, bool>(nameof(AllowSpin), true);
        public static readonly StyledProperty<Location> ButtonSpinnerLocationProperty =
            StyledProperty.Register<NumericUpDown, Location>(nameof(ButtonSpinnerLocation), Location.Right, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> ClipValueToMinMaxProperty =
            StyledProperty.Register<NumericUpDown, bool>(nameof(ClipValueToMinMax), false);
        public static readonly StyledProperty<NumberFormatInfo> NumberFormatProperty =
            StyledProperty.Register<NumericUpDown, NumberFormatInfo>(nameof(NumberFormat), null);
        public static readonly StyledProperty<NumberStyles> ParsingNumberStyleProperty =
            StyledProperty.Register<NumericUpDown, NumberStyles>(nameof(ParsingNumberStyle), NumberStyles.Any);
        public static readonly StyledProperty<IValueConverter> TextConverterProperty =
            StyledProperty.Register<NumericUpDown, IValueConverter>(nameof(TextConverter), null);
        public static readonly StyledProperty<string> PlaceholderTextProperty =
            StyledProperty.Register<NumericUpDown, string>(nameof(PlaceholderText), string.Empty);
        public static readonly StyledProperty<string> WatermarkProperty = StyledProperty.Alias(PlaceholderTextProperty, "Watermark");
        public static readonly StyledProperty<Color> PlaceholderForegroundProperty =
            StyledProperty.Register<NumericUpDown, Color>(nameof(PlaceholderForeground), new Color(105, 113, 118));
        public static readonly StyledProperty<Color> WatermarkForegroundProperty =
            StyledProperty.Alias(PlaceholderForegroundProperty, "WatermarkForeground");
        public static readonly StyledProperty<object> InnerLeftContentProperty =
            StyledProperty.Register<NumericUpDown, object>(nameof(InnerLeftContent), null, UiInvalidation.Measure);
        public static readonly StyledProperty<object> InnerRightContentProperty =
            StyledProperty.Register<NumericUpDown, object>(nameof(InnerRightContent), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<NumericUpDown, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<NumericUpDown, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch);
        public static readonly RoutedEvent<NumericUpDownValueChangedEventArgs> ValueChangedEvent =
            RoutedEvent.Register<NumericUpDown, NumericUpDownValueChangedEventArgs>(nameof(ValueChanged), RoutingStrategies.Bubble);

        [ClientObsolete("Use IncrementProperty.")]
        public static readonly StyledProperty<double> StepProperty =
            StyledProperty.Alias(IncrementProperty, "Step");
        [ClientObsolete("Use FormatStringProperty.")]
        public static readonly StyledProperty<string> FormatProperty =
            StyledProperty.Alias(FormatStringProperty, "Format");
        // Still honoured for styles written against it; ShowButtonSpinner is the property.
        [ClientObsolete("Use ShowButtonSpinnerProperty, inverted.")]
        public static readonly StyledProperty<bool> CompactProperty =
            StyledProperty.Register<NumericUpDown, bool>("Compact", false, UiInvalidation.Measure);

        const string DEFAULT_FORMAT = "0.###";

        public double Minimum
        {
            get { return GetValue(MinimumProperty); }
            set { SetValue(MinimumProperty, value); CoerceValue(); }
        }

        public double Maximum
        {
            get { return GetValue(MaximumProperty); }
            set { SetValue(MaximumProperty, value); CoerceValue(); }
        }

        public double Value
        {
            get { return Clamp(GetValue(ValueProperty)); }
            set { SetNumericValue(value, false); }
        }

        /// <summary>The +/- button and wheel step.</summary>
        public double Increment
        {
            get { return GetValue(IncrementProperty); }
            set { SetValue(IncrementProperty, Math.Max(0d, value)); }
        }

        /// <summary>The .NET format of the shown value.</summary>
        public string FormatString
        {
            get { return GetValue(FormatStringProperty) ?? DEFAULT_FORMAT; }
            set { SetValue(FormatStringProperty, string.IsNullOrWhiteSpace(value) ? DEFAULT_FORMAT : value); }
        }

        /// <summary>Whether the step buttons show; without them the text box takes the whole width.</summary>
        public bool ShowButtonSpinner
        {
            get { return GetValue(ShowButtonSpinnerProperty); }
            set { SetValue(ShowButtonSpinnerProperty, value); }
        }

        [ClientObsolete("Use Increment.")]
        public double Step
        {
            get { return Increment; }
            set { Increment = value; }
        }

        [ClientObsolete("Use FormatString.")]
        public string Format
        {
            get { return FormatString; }
            set { FormatString = value; }
        }

        [ClientObsolete("Use ShowButtonSpinner, inverted.")]
        public bool Compact
        {
            get { return !ShowButtonSpinner; }
            set { ShowButtonSpinner = !value; }
        }

        bool HidesSpinner => !ShowButtonSpinner || GetValue(CompactProperty);

        /// <summary>The shown text; setting it parses a new value (refused text is replaced by the value's).</summary>
        public string Text
        {
            get { return GetValue(TextProperty); }
            set { SetValue(TextProperty, value ?? string.Empty); }
        }

        public HorizontalAlignment TextAlignment
        {
            get { return GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        /// <summary>Whether the user can only read the value: no typing, spinning or wheel.</summary>
        public bool IsReadOnly
        {
            get { return GetValue(IsReadOnlyProperty); }
            set { SetValue(IsReadOnlyProperty, value); }
        }

        /// <summary>Whether the step buttons and the wheel change the value.</summary>
        public bool AllowSpin
        {
            get { return GetValue(AllowSpinProperty); }
            set { SetValue(AllowSpinProperty, value); }
        }

        /// <summary>The side of the text both step buttons sit on. Left unset, the theme's arrangement stays (one
        /// button on each side).</summary>
        public Location ButtonSpinnerLocation
        {
            get { return GetValue(ButtonSpinnerLocationProperty); }
            set { SetValue(ButtonSpinnerLocationProperty, value); }
        }

        /// <summary>Whether a step or typed value past Minimum/Maximum is clipped to it (else it is refused).</summary>
        public bool ClipValueToMinMax
        {
            get { return GetValue(ClipValueToMinMaxProperty); }
            set { SetValue(ClipValueToMinMaxProperty, value); }
        }

        /// <summary>The number format for showing and parsing (null: the current culture's).</summary>
        public NumberFormatInfo NumberFormat
        {
            get { return GetValue(NumberFormatProperty); }
            set { SetValue(NumberFormatProperty, value); }
        }

        public NumberStyles ParsingNumberStyle
        {
            get { return GetValue(ParsingNumberStyleProperty); }
            set { SetValue(ParsingNumberStyleProperty, value); }
        }

        /// <summary>Turns the value into text (Convert) and text back into the value (ConvertBack), in place of the
        /// format.</summary>
        public IValueConverter TextConverter
        {
            get { return GetValue(TextConverterProperty); }
            set { SetValue(TextConverterProperty, value); }
        }

        public string PlaceholderText
        {
            get { return GetValue(PlaceholderTextProperty); }
            set { SetValue(PlaceholderTextProperty, value); }
        }

        public string Watermark
        {
            get { return PlaceholderText; }
            set { PlaceholderText = value; }
        }

        public Color PlaceholderForeground
        {
            get { return GetValue(PlaceholderForegroundProperty); }
            set { SetValue(PlaceholderForegroundProperty, value); }
        }

        public Color WatermarkForeground
        {
            get { return PlaceholderForeground; }
            set { PlaceholderForeground = value; }
        }

        public object InnerLeftContent
        {
            get { return GetValue(InnerLeftContentProperty); }
            set { SetValue(InnerLeftContentProperty, value); }
        }

        public object InnerRightContent
        {
            get { return GetValue(InnerRightContentProperty); }
            set { SetValue(InnerRightContentProperty, value); }
        }

        public HorizontalAlignment HorizontalContentAlignment
        {
            get { return GetValue(HorizontalContentAlignmentProperty); }
            set { SetValue(HorizontalContentAlignmentProperty, value); }
        }

        public VerticalAlignment VerticalContentAlignment
        {
            get { return GetValue(VerticalContentAlignmentProperty); }
            set { SetValue(VerticalContentAlignmentProperty, value); }
        }

        /// <summary>The value changed (by the user or by code).</summary>
        public event Action<object, NumericUpDownValueChangedEventArgs> ValueChanged;

        /// <summary>The callback released as ValueChanged: the user changed the value (not raised for code).</summary>
        [LegacyBridge("ValueChanged")]
        internal Action<double> ValueChangedCallback { get; set; }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (ReferenceEquals(property, TextProperty))
            {
                if (!_synchronizingText && !ParseValue(Text, false))
                    SynchronizeParts(true);
            }
            else if (ReferenceEquals(property, NumberFormatProperty) || ReferenceEquals(property, TextConverterProperty))
                SynchronizeParts(true);
            else if (ReferenceEquals(property, ButtonSpinnerLocationProperty) || ReferenceEquals(property, IsReadOnlyProperty) ||
                     ReferenceEquals(property, AllowSpinProperty) || ReferenceEquals(property, TextAlignmentProperty) ||
                     ReferenceEquals(property, PlaceholderTextProperty) || ReferenceEquals(property, PlaceholderForegroundProperty) ||
                     ReferenceEquals(property, InnerLeftContentProperty) || ReferenceEquals(property, InnerRightContentProperty) ||
                     ReferenceEquals(property, HorizontalContentAlignmentProperty) ||
                     ReferenceEquals(property, VerticalContentAlignmentProperty) || ReferenceEquals(property, ClipValueToMinMaxProperty))
                SynchronizeParts(false);
        }

        CultureInfo Culture => CultureInfo.CurrentUICulture;

        string FormatValue(double value)
        {
            IValueConverter converter = TextConverter;
            if (converter != null)
            {
                object converted = converter.Convert(value, typeof(string), null, Culture);
                return converted == null ? string.Empty : converted.ToString();
            }
            NumberFormatInfo format = NumberFormat;
            return format != null ? value.ToString(FormatString, format) : value.ToString(FormatString, Culture);
        }

        bool CanSpin => AllowSpin && !IsReadOnly && IsEffectivelyEnabled;

        protected override void OnApplyTemplate()
        {
            DetachParts();
            _layoutRoot = GetTemplateChild<Grid>("PART_LayoutRoot");
            _decreaseButton = GetTemplateChild<Button>("PART_DecreaseButton");
            _textBox = GetTemplateChild<TextBox>("PART_TextBox");
            _increaseButton = GetTemplateChild<Button>("PART_IncreaseButton");

            if (_decreaseButton != null)
            {
                _decreaseButton.Text = FormatStep(-Increment);
                _decreaseButton.Clicked = delegate { if (CanSpin) Spin(-Increment); };
            }
            if (_increaseButton != null)
            {
                _increaseButton.Text = FormatStep(Increment);
                _increaseButton.Clicked = delegate { if (CanSpin) Spin(Increment); };
            }
            _appliedLocation = -1;
            if (_textBox != null)
                _textBox.TextChanged = OnTextChanged;
            SynchronizeParts(true);
        }

        protected override void OnTemplateChanging()
        {
            DetachParts();
            base.OnTemplateChanging();
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureStyleApplied();
            if (TemplateRoot != null)
                return TemplateRoot.Measure(availableSize);
            return new Vector2(
                Math.Min(availableSize.X, 160f),
                Math.Min(availableSize.Y, 34f));
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            SynchronizeParts(false);
            ArrangeTemplate(bounds);
        }

        protected override void DrawSelf(RenderContext context)
        {
            SynchronizeParts(false);
        }

        internal override bool PointerScrolled(Vector2 point, int delta)
        {
            if (delta == 0 || !CanSpin)
                return false;
            Spin(delta > 0 ? Increment : -Increment);
            return true;
        }

        [ClientObsolete("Avalonia has no Add: set Value (which does not raise ValueChanged).")]
        public void Add(double delta, bool notify = false)
        {
            SetNumericValue(Value + delta, notify);
        }

        [ClientObsolete("Avalonia has no TrySetValue: parse the text and set Value (which does not raise ValueChanged).")]
        public bool TrySetValue(string text, bool notify = false)
        {
            return ParseValue(text, notify);
        }

        // The step buttons and the wheel: a user's change. Past a limit, the step is clipped to it with
        // ClipValueToMinMax and refused without.
        void Spin(double delta)
        {
            double next = Value + delta;
            if (!InRange(next))
            {
                if (!ClipValueToMinMax)
                    return;
                next = Clamp(next);
            }
            SetNumericValue(next, true);
        }

        bool InRange(double value)
        {
            return value >= Minimum && value <= Math.Max(Minimum, Maximum);
        }

        bool ParseValue(string text, bool notify)
        {
            double parsed;
            IValueConverter converter = TextConverter;
            if (converter != null)
            {
                object back;
                try
                {
                    back = converter.ConvertBack(text, typeof(double), null, Culture);
                }
                catch (FormatException)
                {
                    return false;
                }
                if (back == null || back == Acrux.Data.BindingOperations.DoNothing)
                    return false;
                try
                {
                    parsed = Convert.ToDouble(back, CultureInfo.InvariantCulture);
                }
                catch (Exception error) when (error is FormatException || error is InvalidCastException)
                {
                    return false;
                }
            }
            else
            {
                NumberStyles style = ParsingNumberStyle;
                NumberFormatInfo format = NumberFormat;
                if (!(format != null
                        ? double.TryParse(text, style, format, out parsed)
                        : double.TryParse(text, style, Culture, out parsed) ||
                          double.TryParse(text, style, CultureInfo.InvariantCulture, out parsed)))
                    return false;
            }
            if (!InRange(parsed))
            {
                if (!ClipValueToMinMax)
                    return false;
                parsed = Clamp(parsed);
            }
            SetNumericValue(parsed, notify);
            return true;
        }

        void SetNumericValue(double value, bool notify)
        {
            double next = Clamp(value);
            double previous = GetValue(ValueProperty);
            if (Math.Abs(next - previous) <= 0.0000001d)
            {
                SynchronizeParts(true);
                return;
            }
            SetValue(ValueProperty, next);
            SynchronizeParts(true);
            RaiseValueChanged(previous, next);
            if (notify && ValueChangedCallback != null)
                ValueChangedCallback(next);
        }

        void RaiseValueChanged(double previous, double next)
        {
            var e = new NumericUpDownValueChangedEventArgs(ValueChangedEvent, previous, next) { Source = this };
            Action<object, NumericUpDownValueChangedEventArgs> handler = ValueChanged;
            if (handler != null)
                handler(this, e);
            ValueChangedEvent.RaiseClassHandlers(this, e);
        }

        void CoerceValue()
        {
            double current = GetValue(ValueProperty);
            double next = Clamp(current);
            if (Math.Abs(next - current) > 0.0000001d)
            {
                SetValue(ValueProperty, next);
                RaiseValueChanged(current, next);
            }
            SynchronizeParts(true);
        }

        double Clamp(double value)
        {
            double maximum = Math.Max(Minimum, Maximum);
            if (value < Minimum)
                return Minimum;
            if (value > maximum)
                return maximum;
            return value;
        }

        void OnTextChanged(string text)
        {
            if (_synchronizingText)
                return;
            ParseValue(text, true);
            // Text follows what was typed, refused or not, until the value rewrites it.
            _synchronizingText = true;
            try
            {
                Text = text;
            }
            finally
            {
                _synchronizingText = false;
            }
        }

        void SynchronizeParts(bool forceText)
        {
            // 0: the theme's arrangement (a button each side); 1: both buttons left; 2: both right.
            int location = IsSet(ButtonSpinnerLocationProperty) ? (ButtonSpinnerLocation == Location.Left ? 1 : 2) : 0;
            if (_layoutRoot != null &&
                (!_hasAppliedCompact || _appliedCompact != HidesSpinner || _appliedLocation != location))
            {
                ArrangeParts(location);
                _appliedCompact = HidesSpinner;
                _appliedLocation = location;
                _hasAppliedCompact = true;
            }
            bool canSpin = AllowSpin && !IsReadOnly;
            double maximum = Math.Max(Minimum, Maximum);
            if (_decreaseButton != null)
            {
                _decreaseButton.Visible = !HidesSpinner;
                _decreaseButton.Text = FormatStep(-Increment);
                _decreaseButton.Enabled = Enabled && canSpin && (ClipValueToMinMax ? Value > Minimum : Value - Increment >= Minimum);
            }
            if (_increaseButton != null)
            {
                _increaseButton.Visible = !HidesSpinner;
                _increaseButton.Text = FormatStep(Increment);
                _increaseButton.Enabled = Enabled && canSpin && (ClipValueToMinMax ? Value < maximum : Value + Increment <= maximum);
            }
            if (_textBox == null)
                return;

            _textBox.Enabled = Enabled;
            _textBox.IsReadOnly = IsReadOnly;
            _textBox.PlaceholderText = PlaceholderText;
            _textBox.InnerLeftContent = InnerLeftContent;
            _textBox.InnerRightContent = InnerRightContent;
            // Styled looks pass on only when set here, so the text box keeps its theme's otherwise.
            if (IsSet(TextAlignmentProperty))
                _textBox.TextAlignment = TextAlignment;
            if (IsSet(PlaceholderForegroundProperty))
                _textBox.PlaceholderForeground = PlaceholderForeground;
            if (IsSet(HorizontalContentAlignmentProperty))
                _textBox.HorizontalAlignment = HorizontalContentAlignment;
            if (IsSet(VerticalContentAlignmentProperty))
                _textBox.VerticalAlignment = VerticalContentAlignment;
            if (!forceText && _textBox.IsFocused)
                return;
            string text = FormatValue(Value);
            _synchronizingText = true;
            try
            {
                Text = text;
                if (!string.Equals(_textBox.Text, text, StringComparison.Ordinal))
                    _textBox.Text = text;
            }
            finally
            {
                _synchronizingText = false;
            }
        }

        // Puts the text and the buttons in the grid's three columns.
        void ArrangeParts(int location)
        {
            if (HidesSpinner)
            {
                PlaceParts(0, 1, 2);
                _layoutRoot.SetColumns(new[] { 0f, 1f, 0f });
                return;
            }
            if (location == 0)
            {
                PlaceParts(0, 1, 2);
                _layoutRoot.SetColumns(new[] { 0.2f, 0.6f, 0.2f });
            }
            else if (location == 1)
            {
                PlaceParts(0, 2, 1);
                _layoutRoot.SetColumns(new[] { 0.2f, 0.2f, 0.6f });
            }
            else
            {
                PlaceParts(1, 0, 2);
                _layoutRoot.SetColumns(new[] { 0.6f, 0.2f, 0.2f });
            }
        }

        void PlaceParts(int decrease, int text, int increase)
        {
            if (_decreaseButton != null)
                Grid.SetColumn(_decreaseButton, decrease);
            if (_textBox != null)
                Grid.SetColumn(_textBox, text);
            if (_increaseButton != null)
                Grid.SetColumn(_increaseButton, increase);
        }

        void DetachParts()
        {
            if (_decreaseButton != null)
                _decreaseButton.Clicked = null;
            if (_increaseButton != null)
                _increaseButton.Clicked = null;
            if (_textBox != null)
                _textBox.TextChanged = null;
            _decreaseButton = null;
            _textBox = null;
            _increaseButton = null;
            _layoutRoot = null;
            _hasAppliedCompact = false;
        }

        static string FormatStep(double value)
        {
            return value > 0d
                ? "+" + value.ToString("0.###", CultureInfo.CurrentUICulture)
                : value.ToString("0.###", CultureInfo.CurrentUICulture);
        }
    }
}
