using System;
using System.Globalization;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Controls
{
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

        public Action<double> ValueChanged { get; set; }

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
                _decreaseButton.Clicked = delegate { Spin(-Increment); };
            }
            if (_increaseButton != null)
            {
                _increaseButton.Text = FormatStep(Increment);
                _increaseButton.Clicked = delegate { Spin(Increment); };
            }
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
            if (delta == 0 || !IsEffectivelyEnabled)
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

        // The step buttons and the wheel: a user's change, so ValueChanged follows.
        void Spin(double delta)
        {
            SetNumericValue(Value + delta, true);
        }

        bool ParseValue(string text, bool notify)
        {
            double parsed;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentUICulture, out parsed) &&
                !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return false;
            SetNumericValue(parsed, notify);
            return true;
        }

        void SetNumericValue(double value, bool notify)
        {
            double next = Clamp(value);
            if (Math.Abs(next - GetValue(ValueProperty)) <= 0.0000001d)
                return;
            SetValue(ValueProperty, next);
            SynchronizeParts(true);
            if (notify && ValueChanged != null)
                ValueChanged(next);
        }

        void CoerceValue()
        {
            double current = GetValue(ValueProperty);
            double next = Clamp(current);
            if (Math.Abs(next - current) > 0.0000001d)
                SetValue(ValueProperty, next);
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
        }

        void SynchronizeParts(bool forceText)
        {
            if (_layoutRoot != null &&
                (!_hasAppliedCompact || _appliedCompact != HidesSpinner))
            {
                _layoutRoot.SetColumns(HidesSpinner
                    ? new[] { 0f, 1f, 0f }
                    : new[] { 0.2f, 0.6f, 0.2f });
                _appliedCompact = HidesSpinner;
                _hasAppliedCompact = true;
            }
            if (_decreaseButton != null)
            {
                _decreaseButton.Visible = !HidesSpinner;
                _decreaseButton.Text = FormatStep(-Increment);
                _decreaseButton.Enabled = Enabled;
            }
            if (_increaseButton != null)
            {
                _increaseButton.Visible = !HidesSpinner;
                _increaseButton.Text = FormatStep(Increment);
                _increaseButton.Enabled = Enabled;
            }
            if (_textBox == null)
                return;

            _textBox.Enabled = Enabled;
            if (!forceText && _textBox.IsFocused)
                return;
            string text = Value.ToString(FormatString, CultureInfo.CurrentUICulture);
            if (string.Equals(_textBox.Text, text, StringComparison.Ordinal))
                return;
            _synchronizingText = true;
            try
            {
                _textBox.Text = text;
            }
            finally
            {
                _synchronizingText = false;
            }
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
