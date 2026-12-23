using System;
using System.Collections.Generic;
using Acrux.Controls.Chrome;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using Acrux.Core.Input;
using Acrux.Controls.Primitives;
using Acrux.Interactivity;
using Acrux.Animation;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// Renderer-neutral single-line text editor. Input arrives through IInputSource,
    /// so the control has no dependency on a particular screen or render backend.
    /// </summary>
    public sealed class TextBox : TemplatedControl
    {
        static TextBox() { }

        const float CaretRevealMargin = 4f;
        const int KeyRepeatDelayFrames = 18;
        const int KeyRepeatIntervalFrames = 2;

        Border _border;
        ScrollViewer _scroller;
        TextPresenter _presenter;
        ContentPresenter _innerLeft;
        ContentPresenter _innerRight;
        Border _clearButtonHost;
        CaptionButton _clearButton;
        int _caretIndex;
        // The selection: _selectionStart is where it was begun (the anchor), _selectionEnd where the caret is; equal (and
        // at the caret) when nothing is selected, as in Avalonia.
        int _selectionStart;
        int _selectionEnd;
        bool _selectingWithPointer;
        readonly List<KeyValuePair<string, int>> _undo = new List<KeyValuePair<string, int>>();
        readonly List<KeyValuePair<string, int>> _redo = new List<KeyValuePair<string, int>>();
        int _leftHeldFrames;
        int _rightHeldFrames;
        int _backspaceHeldFrames;
        int _deleteHeldFrames;
        int _upHeldFrames;
        int _downHeldFrames;
        int _enterHeldFrames;

        public static readonly StyledProperty<string> TextProperty =
            StyledProperty.Register<TextBox, string>(nameof(Text), string.Empty, UiInvalidation.Measure);
        public static readonly StyledProperty<string> PlaceholderTextProperty =
            StyledProperty.Register<TextBox, string>(nameof(PlaceholderText), string.Empty);
        public static readonly StyledProperty<int> MaxLengthProperty =
            StyledProperty.Register<TextBox, int>(nameof(MaxLength), 128);
        public new static readonly StyledProperty<Vector4> PaddingProperty =

            TemplatedControl.PaddingProperty.AddOwner<TextBox>(new Vector4(10f, 0f, 10f, 0f), UiInvalidation.Measure);
        public new static readonly StyledProperty<Vector4> CornerRadiusProperty =

            TemplatedControl.CornerRadiusProperty.AddOwner<TextBox>(new Vector4(6f), UiInvalidation.Render);
        public new static readonly StyledProperty<Vector4> BorderThicknessProperty =

            TemplatedControl.BorderThicknessProperty.AddOwner<TextBox>(new Vector4(1f), UiInvalidation.Render);
        /// <summary>The text's size (Avalonia's TemplatedControl.FontSize), in Acrux text scale units.</summary>
        public new static readonly StyledProperty<float> FontSizeProperty =

            TemplatedControl.FontSizeProperty.AddOwner<TextBox>(0.72f, UiInvalidation.Measure);
        /// <summary>
        /// Where the text sits when it is narrower than the box (Avalonia's TextBox.TextAlignment); longer text
        /// scrolls as before.
        /// </summary>
        public static readonly StyledProperty<HorizontalAlignment> TextAlignmentProperty =
            StyledProperty.Register<TextBox, HorizontalAlignment>(
                nameof(TextAlignment), HorizontalAlignment.Left, UiInvalidation.Measure);
        /// <summary>The former name of <see cref="FontSizeProperty"/>, kept for existing callers; not styleable.</summary>
        internal static readonly StyledProperty<float> TextScaleProperty =
            StyledProperty.RegisterInternal<TextBox, float>(nameof(TextScale), 0.72f, UiInvalidation.Measure);
        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =

            TemplatedControl.BackgroundProperty.AddOwner<TextBox>(new SolidColorBrush(new Color(32, 38, 42, 245)), UiInvalidation.Render);
        public new static readonly StyledProperty<Color> BorderBrushProperty =

            TemplatedControl.BorderBrushProperty.AddOwner<TextBox>(new Color(82, 98, 107), UiInvalidation.Render);
        public new static readonly StyledProperty<Color> ForegroundProperty =

            TemplatedControl.ForegroundProperty.AddOwner<TextBox>(Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<Color> PlaceholderForegroundProperty =
            StyledProperty.Register<TextBox, Color>(
                nameof(PlaceholderForeground), new Color(105, 113, 118));
        public static readonly StyledProperty<object> InnerLeftContentProperty =
            StyledProperty.Register<TextBox, object>(nameof(InnerLeftContent), null, UiInvalidation.Measure);
        public static readonly StyledProperty<object> InnerRightContentProperty =
            StyledProperty.Register<TextBox, object>(nameof(InnerRightContent), null, UiInvalidation.Measure);
        /// <summary>TextBox.Watermark: Avalonia's former name of <see cref="PlaceholderTextProperty"/>, the same property.</summary>
        public static readonly StyledProperty<string> WatermarkProperty = StyledProperty.Alias(PlaceholderTextProperty, "Watermark");
        /// <summary>TextBox.WatermarkForeground: the same property as <see cref="PlaceholderForegroundProperty"/>.</summary>
        public static readonly StyledProperty<Color> WatermarkForegroundProperty =
            StyledProperty.Alias(PlaceholderForegroundProperty, "WatermarkForeground");
        /// <summary>TextBox.UseFloatingPlaceholder: while there is text, the placeholder shows small above it.</summary>
        public static readonly StyledProperty<bool> UseFloatingPlaceholderProperty =
            StyledProperty.Register<TextBox, bool>(nameof(UseFloatingPlaceholder), false, UiInvalidation.Measure);
        /// <summary>TextBox.UseFloatingWatermark: Avalonia's former name of <see cref="UseFloatingPlaceholderProperty"/>.</summary>
        public static readonly StyledProperty<bool> UseFloatingWatermarkProperty =
            StyledProperty.Alias(UseFloatingPlaceholderProperty, "UseFloatingWatermark");

        public bool UseFloatingPlaceholder
        {
            get { return GetValue(UseFloatingPlaceholderProperty); }
            set { SetValue(UseFloatingPlaceholderProperty, value); }
        }

        /// <summary>TextBox.UseFloatingWatermark: the same as <see cref="UseFloatingPlaceholder"/>.</summary>
        public bool UseFloatingWatermark
        {
            get { return UseFloatingPlaceholder; }
            set { UseFloatingPlaceholder = value; }
        }

        // The floating placeholder's scale and the strip it takes above the box (none while it is off).
        float FloatingScale => FontSize * 0.75f;

        float FloatingHeight
        {
            get
            {
                if (!UseFloatingPlaceholder || TextMetrics == null)
                    return 0f;
                return TextMetrics.Measure("White", "X", FloatingScale).Y;
            }
        }

        public static readonly StyledProperty<bool> IsReadOnlyProperty =
            StyledProperty.Register<TextBox, bool>(nameof(IsReadOnly), false, UiInvalidation.Render);
        public static readonly StyledProperty<bool> AcceptsTabProperty =
            StyledProperty.Register<TextBox, bool>(nameof(AcceptsTab), false, UiInvalidation.None);
        public static readonly StyledProperty<Color> CaretBrushProperty =
            StyledProperty.Register<TextBox, Color>(nameof(CaretBrush), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<Color> SelectionBrushProperty =
            StyledProperty.Register<TextBox, Color>(nameof(SelectionBrush), new Color(0, 120, 215, 160), UiInvalidation.Render);
        public static readonly StyledProperty<Color> SelectionForegroundBrushProperty =
            StyledProperty.Register<TextBox, Color>(nameof(SelectionForegroundBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<bool> ClearSelectionOnLostFocusProperty =
            StyledProperty.Register<TextBox, bool>(nameof(ClearSelectionOnLostFocus), true, UiInvalidation.Render);
        public static readonly StyledProperty<bool> IsInactiveSelectionHighlightEnabledProperty =
            StyledProperty.Register<TextBox, bool>(nameof(IsInactiveSelectionHighlightEnabled), true, UiInvalidation.Render);
        public static readonly StyledProperty<bool> IsUndoEnabledProperty =
            StyledProperty.Register<TextBox, bool>(nameof(IsUndoEnabled), true, UiInvalidation.None);
        public static readonly StyledProperty<int> UndoLimitProperty =
            StyledProperty.Register<TextBox, int>(nameof(UndoLimit), 10, UiInvalidation.None);

        /// <summary>TextBox.AcceptsReturn: Enter types <see cref="NewLine"/> (a multi-line box).</summary>
        public static readonly StyledProperty<bool> AcceptsReturnProperty =
            StyledProperty.Register<TextBox, bool>(nameof(AcceptsReturn), false, UiInvalidation.Measure);
        /// <summary>TextBox.TextWrapping: Wrap breaks lines at words to fit the box's width.</summary>
        public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
            StyledProperty.Register<TextBox, TextWrapping>(nameof(TextWrapping), TextWrapping.NoWrap, UiInvalidation.Measure);
        /// <summary>TextBox.MinLines: the fewest lines a multi-line box is tall enough for (0: one).</summary>
        public static readonly StyledProperty<int> MinLinesProperty =
            StyledProperty.Register<TextBox, int>(nameof(MinLines), 0, UiInvalidation.Measure);
        /// <summary>TextBox.MaxLines: the most lines a multi-line box grows to before it scrolls (0: no limit).</summary>
        public static readonly StyledProperty<int> MaxLinesProperty =
            StyledProperty.Register<TextBox, int>(nameof(MaxLines), 0, UiInvalidation.Measure);
        /// <summary>TextBox.LineHeight: the distance between lines (layout units); NaN uses the font's.</summary>
        public static readonly StyledProperty<float> LineHeightProperty =
            StyledProperty.Register<TextBox, float>(nameof(LineHeight), float.NaN, UiInvalidation.Measure);
        /// <summary>TextBox.NewLine: what Enter types when <see cref="AcceptsReturn"/> (\n; \r\n is also read as one break).</summary>
        public static readonly StyledProperty<string> NewLineProperty =
            StyledProperty.Register<TextBox, string>(nameof(NewLine), "\n", UiInvalidation.None);

        public bool AcceptsReturn
        {
            get { return GetValue(AcceptsReturnProperty); }
            set { SetValue(AcceptsReturnProperty, value); }
        }

        public TextWrapping TextWrapping
        {
            get { return GetValue(TextWrappingProperty); }
            set { SetValue(TextWrappingProperty, value); }
        }

        public int MinLines
        {
            get { return GetValue(MinLinesProperty); }
            set { SetValue(MinLinesProperty, Math.Max(0, value)); }
        }

        public int MaxLines
        {
            get { return GetValue(MaxLinesProperty); }
            set { SetValue(MaxLinesProperty, Math.Max(0, value)); }
        }

        public float LineHeight
        {
            get { return GetValue(LineHeightProperty); }
            set { SetValue(LineHeightProperty, value); }
        }

        public string NewLine
        {
            get { return GetValue(NewLineProperty); }
            set { SetValue(NewLineProperty, value ?? "\n"); }
        }

        /// <summary>TextBox.CaretBlinkInterval: how long the caret shows, then hides (zero or less: it does not blink).</summary>
        public static readonly StyledProperty<TimeSpan> CaretBlinkIntervalProperty =
            StyledProperty.Register<TextBox, TimeSpan>(nameof(CaretBlinkInterval), TimeSpan.FromMilliseconds(500), UiInvalidation.None);
        /// <summary>TextBox.HorizontalContentAlignment: where the text sits in the box (Stretch: as TextAlignment says).</summary>
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<TextBox, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Render);
        /// <summary>TextBox.VerticalContentAlignment: where the lines sit when shorter than the box (Stretch: one line
        /// centered, several from the top).</summary>
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<TextBox, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Render);
        public static readonly RoutedEvent<TextChangingEventArgs> TextChangingEvent =
            RoutedEvent.Register<TextBox, TextChangingEventArgs>(nameof(TextChanging), RoutingStrategies.Bubble);

        public TimeSpan CaretBlinkInterval
        {
            get { return GetValue(CaretBlinkIntervalProperty); }
            set { SetValue(CaretBlinkIntervalProperty, value); }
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

        /// <summary>Raised when Text changes (typed or set), before TextChanged and before the box is laid out again.</summary>
        public event Action<object, TextChangingEventArgs> TextChanging;

        // The caret's blink: shown, then hidden, every CaretBlinkInterval while focused; solid again after each edit or move.
        bool _caretShown = true;
        AnimationHandle _blink;

        void RestartCaretBlink()
        {
            _caretShown = true;
            AnimationController clock = AnimationController;
            int frames = (int)Math.Round(CaretBlinkInterval.TotalSeconds * 60d);
            if (clock == null || clock.IsDisposed || frames <= 0 || !IsFocused)
            {
                if (_blink != null && clock != null && !clock.IsDisposed)
                    clock.Cancel(this, "caret-blink", false);
                _blink = null;
                return;
            }
            _blink = clock.Run(this, () => Invalidate(UiInvalidation.Render), "caret-blink", AnimationConflict.Replace, new CaretBlink(this, frames));
        }

        sealed class CaretBlink : IAnimationStep, IFrameClockedStep
        {
            readonly TextBox _box;
            readonly int _frames;

            public CaretBlink(TextBox box, int frames)
            {
                _box = box;
                _frames = frames;
            }

            public int DurationFrames => int.MaxValue;
            public bool RequiresRedraw => false;
            public void Begin() { }
            public void Apply(float progress) { }

            public bool Advance(long elapsedFrames, out bool changed)
            {
                bool shown = !_box.IsFocused || elapsedFrames / _frames % 2 == 0;
                changed = shown != _box._caretShown;
                _box._caretShown = shown;
                return !_box.IsFocused;
            }
        }

        public static readonly RoutedEvent<RoutedEventArgs> CopyingToClipboardEvent =
            RoutedEvent.Register<TextBox, RoutedEventArgs>(nameof(CopyingToClipboard), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> CuttingToClipboardEvent =
            RoutedEvent.Register<TextBox, RoutedEventArgs>(nameof(CuttingToClipboard), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> PastingFromClipboardEvent =
            RoutedEvent.Register<TextBox, RoutedEventArgs>(nameof(PastingFromClipboard), RoutingStrategies.Bubble);

        /// <summary>Raised before Copy puts the selection on the clipboard; handling it cancels the copy.</summary>
        public event Action<object, RoutedEventArgs> CopyingToClipboard;
        /// <summary>Raised before Cut; handling it cancels the cut.</summary>
        public event Action<object, RoutedEventArgs> CuttingToClipboard;
        /// <summary>Raised before Paste; handling it cancels the paste.</summary>
        public event Action<object, RoutedEventArgs> PastingFromClipboard;

        // Acrux's own clipboard, shared by every mod the toolkit serves: the game's mod API cannot reach the system's.
        static string _clipboard;

        /// <summary>Whether Copy has something to copy (a selection).</summary>
        public bool CanCopy => HasSelection;
        /// <summary>Whether Cut can take the selection (a selection in an editable box).</summary>
        public bool CanCut => HasSelection && !IsReadOnly;
        /// <summary>Whether Paste can type into the box (editable, and the clipboard holds text).</summary>
        public bool CanPaste => !IsReadOnly && !string.IsNullOrEmpty(_clipboard);

        bool RaiseClipboardEvent(RoutedEvent<RoutedEventArgs> routed, Action<object, RoutedEventArgs> handler)
        {
            var e = new RoutedEventArgs(routed, this);
            if (handler != null)
                handler(this, e);
            routed.RaiseClassHandlers(this, e);
            return e.Handled;
        }

        /// <summary>Copies the selected text to Acrux's clipboard (shared between mods, not the system's).</summary>
        public void Copy()
        {
            if (!CanCopy || RaiseClipboardEvent(CopyingToClipboardEvent, CopyingToClipboard))
                return;
            _clipboard = SelectedText;
        }

        /// <summary>Moves the selected text to Acrux's clipboard.</summary>
        public void Cut()
        {
            if (!CanCut || RaiseClipboardEvent(CuttingToClipboardEvent, CuttingToClipboard))
                return;
            _clipboard = SelectedText;
            string before = Text;
            int caret = _caretIndex;
            string value = DeleteSelection(before);
            CommitEdit(before, caret, value);
        }

        /// <summary>Types Acrux's clipboard text at the caret, over the selection (its first line, unless AcceptsReturn).</summary>
        public void Paste()
        {
            if (!CanPaste || RaiseClipboardEvent(PastingFromClipboardEvent, PastingFromClipboard))
                return;
            string text = _clipboard;
            if (!AcceptsReturn)
            {
                int lineBreak = text.IndexOfAny(new[] { '\r', '\n' });
                if (lineBreak >= 0)
                    text = text.Substring(0, lineBreak);
            }
            string before = Text;
            int caret = _caretIndex;
            string value = HasSelection ? DeleteSelection(before) : before;
            if (MaxLength > 0)
                text = text.Substring(0, Math.Max(0, Math.Min(text.Length, MaxLength - value.Length)));
            value = value.Insert(_caretIndex, text);
            _caretIndex += text.Length;
            _selectionStart = _selectionEnd = _caretIndex;
            CommitEdit(before, caret, value);
        }

        void CommitEdit(string before, int caretBefore, string value)
        {
            if (string.Equals(before, value, StringComparison.Ordinal))
            {
                Invalidate(UiInvalidation.Render);
                return;
            }
            RecordUndo(before, caretBefore);
            Text = value;
            if (TextChanged != null)
                TextChanged(Text);
        }

        // Several lines: Enter types line breaks, or long lines wrap. Lines start at the top and the box scrolls vertically.
        bool IsMultiline => AcceptsReturn || TextWrapping == TextWrapping.Wrap;

        void UpdateScrolling()
        {
            if (_scroller == null)
                return;
            _scroller.VerticalScrollBarVisibility = IsMultiline ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
            _scroller.HorizontalScrollBarVisibility = TextWrapping == TextWrapping.Wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
            if (!IsMultiline)
                _scroller.VerticalOffset = 0f;
        }

        // The presenter laid out as it is drawn (text, font, wrapping width), for measuring and hit-testing.
        void PreparePresenter(string text)
        {
            _presenter.Text = text;
            _presenter.Scale = FontSize;
            HorizontalAlignment content = HorizontalContentAlignment;
            _presenter.TextAlignment = TextAlignment == HorizontalAlignment.Left &&
                (content == HorizontalAlignment.Center || content == HorizontalAlignment.Right) ? content : TextAlignment;
            _presenter.VerticalContentAlignment = VerticalContentAlignment;
            _presenter.TextWrapping = TextWrapping;
            _presenter.LineHeight = LineHeight;
            _presenter.IsMultiline = IsMultiline;
            if (_scroller.ViewportBounds.Width > 0f)
                _presenter.AlignmentWidth = _scroller.ViewportBounds.Width;
        }

        public TextBox()
        {
            _caretIndex = Text.Length;

        }

        public string Text
        {
            get { return GetValue(TextProperty) ?? string.Empty; }
            set
            {
                string next = Limit(value ?? string.Empty);
                SetValue(TextProperty, next);
                _caretIndex = Math.Min(_caretIndex, next.Length);
                _selectionStart = Math.Min(_selectionStart, next.Length);
                _selectionEnd = Math.Min(_selectionEnd, next.Length);
            }
        }

        /// <summary>TextBox.Watermark: the same as <see cref="PlaceholderText"/>.</summary>
        public string Watermark
        {
            get { return PlaceholderText; }
            set { PlaceholderText = value; }
        }

        /// <summary>TextBox.WatermarkForeground: the same as <see cref="PlaceholderForeground"/>.</summary>
        public Color WatermarkForeground
        {
            get { return PlaceholderForeground; }
            set { PlaceholderForeground = value; }
        }

        /// <summary>Whether typing is refused: the caret still moves and text can still be selected.</summary>
        public bool IsReadOnly
        {
            get { return GetValue(IsReadOnlyProperty); }
            set { SetValue(IsReadOnlyProperty, value); }
        }

        /// <summary>Whether Tab types a tab character instead of moving focus to the next control.</summary>
        public bool AcceptsTab
        {
            get { return GetValue(AcceptsTabProperty); }
            set { SetValue(AcceptsTabProperty, value); }
        }

        /// <summary>The caret's color. Until set, the text's <see cref="Foreground"/>.</summary>
        public Color CaretBrush
        {
            get { return IsSet(CaretBrushProperty) ? GetValue(CaretBrushProperty) : Foreground; }
            set { SetValue(CaretBrushProperty, value); }
        }

        /// <summary>The color behind selected text.</summary>
        public Color SelectionBrush
        {
            get { return GetValue(SelectionBrushProperty); }
            set { SetValue(SelectionBrushProperty, value); }
        }

        /// <summary>The color of selected text; transparent (the default) keeps <see cref="Foreground"/>.</summary>
        public Color SelectionForegroundBrush
        {
            get { return GetValue(SelectionForegroundBrushProperty); }
            set { SetValue(SelectionForegroundBrushProperty, value); }
        }

        /// <summary>Whether losing focus clears the selection.</summary>
        public bool ClearSelectionOnLostFocus
        {
            get { return GetValue(ClearSelectionOnLostFocusProperty); }
            set { SetValue(ClearSelectionOnLostFocusProperty, value); }
        }

        /// <summary>Whether the selection stays highlighted while the box does not have focus.</summary>
        public bool IsInactiveSelectionHighlightEnabled
        {
            get { return GetValue(IsInactiveSelectionHighlightEnabledProperty); }
            set { SetValue(IsInactiveSelectionHighlightEnabledProperty, value); }
        }

        /// <summary>Whether edits are recorded for <see cref="Undo"/> (Ctrl+Z) and <see cref="Redo"/> (Ctrl+Y).</summary>
        public bool IsUndoEnabled
        {
            get { return GetValue(IsUndoEnabledProperty); }
            set
            {
                SetValue(IsUndoEnabledProperty, value);
                if (!value)
                {
                    _undo.Clear();
                    _redo.Clear();
                }
            }
        }

        /// <summary>The most edits <see cref="Undo"/> can take back.</summary>
        public int UndoLimit
        {
            get { return GetValue(UndoLimitProperty); }
            set { SetValue(UndoLimitProperty, Math.Max(0, value)); }
        }

        public bool CanUndo => IsUndoEnabled && _undo.Count > 0;
        public bool CanRedo => IsUndoEnabled && _redo.Count > 0;

        /// <summary>Where the caret is, from 0 (before the first character) to the text's length.</summary>
        public int CaretIndex
        {
            get { return _caretIndex; }
            set
            {
                int index = Math.Max(0, Math.Min(value, Text.Length));
                _caretIndex = _selectionStart = _selectionEnd = index;
                Invalidate(UiInvalidation.Render);
            }
        }

        /// <summary>Where the selection begins (the anchor; it may be after <see cref="SelectionEnd"/>).</summary>
        public int SelectionStart
        {
            get { return _selectionStart; }
            set
            {
                _selectionStart = Math.Max(0, Math.Min(value, Text.Length));
                Invalidate(UiInvalidation.Render);
            }
        }

        /// <summary>Where the selection ends; the caret follows it.</summary>
        public int SelectionEnd
        {
            get { return _selectionEnd; }
            set
            {
                _selectionEnd = _caretIndex = Math.Max(0, Math.Min(value, Text.Length));
                Invalidate(UiInvalidation.Render);
            }
        }

        /// <summary>The selected text (empty when nothing is selected).</summary>
        public string SelectedText
        {
            get
            {
                string text = Text;
                int start = Math.Min(Math.Min(_selectionStart, _selectionEnd), text.Length);
                int end = Math.Min(Math.Max(_selectionStart, _selectionEnd), text.Length);
                return text.Substring(start, end - start);
            }
        }

        bool HasSelection => _selectionStart != _selectionEnd;

        /// <summary>Selects the whole text.</summary>
        public void SelectAll()
        {
            _selectionStart = 0;
            _selectionEnd = _caretIndex = Text.Length;
            Invalidate(UiInvalidation.Render);
        }

        /// <summary>Selects nothing, leaving the caret where it is.</summary>
        public void ClearSelection()
        {
            _selectionStart = _selectionEnd = _caretIndex;
            Invalidate(UiInvalidation.Render);
        }

        /// <summary>Takes back the last edit.</summary>
        public void Undo()
        {
            if (!CanUndo)
                return;
            _redo.Add(new KeyValuePair<string, int>(Text, _caretIndex));
            KeyValuePair<string, int> state = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            Restore(state);
        }

        /// <summary>Does again the last edit <see cref="Undo"/> took back.</summary>
        public void Redo()
        {
            if (!CanRedo)
                return;
            _undo.Add(new KeyValuePair<string, int>(Text, _caretIndex));
            KeyValuePair<string, int> state = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            Restore(state);
        }

        void Restore(KeyValuePair<string, int> state)
        {
            Text = state.Key;
            CaretIndex = state.Value;
            if (TextChanged != null)
                TextChanged(Text);
        }

        // Records the text before an edit for Undo (one entry per keyboard pass), dropping what Redo held.
        void RecordUndo(string before, int caret)
        {
            if (!IsUndoEnabled || UndoLimit <= 0)
                return;
            _undo.Add(new KeyValuePair<string, int>(before, caret));
            while (_undo.Count > UndoLimit)
                _undo.RemoveAt(0);
            _redo.Clear();
        }

        internal string Value
        {
            get { return Text; }
            set { Text = value; }
        }

        public string PlaceholderText
        {
            get { return GetValue(PlaceholderTextProperty) ?? string.Empty; }
            set
            {
                string next = value ?? string.Empty;
                SetValue(PlaceholderTextProperty, next);
            }
        }

        public int MaxLength
        {
            get { return GetValue(MaxLengthProperty); }
            set { SetValue(MaxLengthProperty, Math.Max(0, value)); Text = Text; }
        }





        public HorizontalAlignment TextAlignment
        {
            get { return GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        /// <summary>The same as <see cref="FontSize"/> (its former name).</summary>
        internal float TextScale
        {
            get { return FontSize; }
            set { FontSize = value; }
        }




        public Color PlaceholderForeground
        {
            get { return GetValue(PlaceholderForegroundProperty); }
            set { SetValue(PlaceholderForegroundProperty, value); }
        }

        /// <summary>TextBox.InnerLeftContent: a visual shown inside the box, before the text.</summary>
        public object InnerLeftContent
        {
            get { return GetValue(InnerLeftContentProperty); }
            set { SetValue(InnerLeftContentProperty, value); }
        }

        /// <summary>TextBox.InnerRightContent: a visual shown inside the box, after the text.</summary>
        public object InnerRightContent
        {
            get { return GetValue(InnerRightContentProperty); }
            set { SetValue(InnerRightContentProperty, value); }
        }

        bool _capsLockShown;

        // Set by a text-entry host that implements its own caps lock; draws the indicator by the caret.
        internal bool CapsLockShown
        {
            get { return _capsLockShown; }
            set
            {
                if (_capsLockShown == value)
                    return;
                _capsLockShown = value;
                Invalidate(UiInvalidation.Measure | UiInvalidation.Render);
            }
        }

        public Action<string> TextChanged { get; set; }
        internal Action<string> ValueChanged
        {
            get { return TextChanged; }
            set { TextChanged = value; }
        }

        public float HorizontalOffset
        {
            get { return _scroller == null ? 0f : _scroller.HorizontalOffset; }
        }

        public override bool AcceptsKeyboardFocus
        {
            get { return true; }
        }

        internal override bool HandlesTabKey => AcceptsTab && !IsReadOnly;

        protected override void OnApplyTemplate()
        {
            _border = GetTemplateChild<Border>("PART_BorderElement");
            _scroller = GetTemplateChild<ScrollViewer>("PART_ScrollViewer");
            _presenter = GetTemplateChild<TextPresenter>("PART_TextPresenter");
            _innerLeft = GetTemplateChild<ContentPresenter>("PART_InnerLeftContent");
            _innerRight = GetTemplateChild<ContentPresenter>("PART_InnerRightContent");
            _clearButtonHost = GetTemplateChild<Border>("PART_ClearButtonHost");
            UpdateScrolling();
            UpdateInnerContent();
            UpdateClearButton();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == InnerLeftContentProperty || property == InnerRightContentProperty)
                UpdateInnerContent();
            else if (property == TextProperty)
            {
                var changing = new TextChangingEventArgs(TextChangingEvent, this);
                Action<object, TextChangingEventArgs> handler = TextChanging;
                if (handler != null)
                    handler(this, changing);
                TextChangingEvent.RaiseClassHandlers(this, changing);
                UpdateClearButton();
            }
            else if (property == CaretBlinkIntervalProperty)
                RestartCaretBlink();
            else if (property == IsReadOnlyProperty)
                PseudoClasses.Set(":readonly", IsReadOnly);
            else if (property == AcceptsReturnProperty || property == TextWrappingProperty)
                UpdateScrolling();
        }

        bool _wasFocused;

        void UpdateInnerContent()
        {
            if (_innerLeft != null)
                _innerLeft.Content = InnerLeftContent as VisualElement;
            if (_innerRight != null)
                _innerRight.Content = InnerRightContent as VisualElement;
        }

        // Fluent's "clearButton" class: a button that empties the box while it has text.
        void UpdateClearButton()
        {
            if (_clearButtonHost == null)
                return;
            if (!HasClass("clearButton"))
            {
                _clearButtonHost.Child = null;
                return;
            }
            if (_clearButton == null)
            {
                _clearButton = new CaptionButton(CaptionGlyph.Close, "text-box-clear");
                _clearButton.Clicked = Clear;
            }
            if (!ReferenceEquals(_clearButtonHost.Child, _clearButton))
                _clearButtonHost.Child = _clearButton;
            _clearButton.Visible = Text.Length > 0;
        }

        bool HasClass(string name)
        {
            foreach (string part in StyleClass.Split(' '))
                if (string.Equals(part, name, StringComparison.Ordinal))
                    return true;
            return false;
        }

        public void Clear()
        {
            if (Text.Length == 0)
                return;
            RecordUndo(Text, _caretIndex);
            _caretIndex = _selectionStart = _selectionEnd = 0;
            Text = string.Empty;
            if (TextChanged != null)
                TextChanged(Text);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureStyleApplied();
            float height = 34f;
            if (IsMultiline && _presenter != null && _scroller != null)
            {
                // One line's box, taller by a line for each further line, between MinLines and MaxLines.
                if (_scroller.ViewportBounds.Width <= 0f)
                    _presenter.AlignmentWidth = Math.Max(1f, Math.Min(availableSize.X, 260f) - Padding.X - Padding.Z - BorderThickness.X - BorderThickness.Z);
                PreparePresenter(Text);
                int lines = Math.Max(_presenter.LineCount, Math.Max(1, MinLines));
                if (MaxLines > 0)
                    lines = Math.Min(lines, Math.Max(MaxLines, Math.Max(1, MinLines)));
                height += (lines - 1) * _presenter.ActualLineHeight;
            }
            height += FloatingHeight;
            return new Vector2(
                Math.Min(availableSize.X, 260f),
                Math.Min(availableSize.Y, height));
        }

        protected override bool HitTestSelf(Vector2 point) { return true; }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            float floating = FloatingHeight;
            ArrangeTemplate(floating <= 0f ? bounds
                : new RectangleF(bounds.X, bounds.Y + floating, bounds.Width, Math.Max(0f, bounds.Height - floating)));
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (_presenter == null || _scroller == null)
                return;
            if (UseFloatingPlaceholder && Text.Length > 0 && !string.IsNullOrEmpty(PlaceholderText))
                context.Text(PlaceholderText, new Vector2(Bounds.X + Math.Max(0f, Padding.X), Bounds.Y), FloatingScale,
                    PlaceholderForeground);
            bool showPlaceholder = Text.Length == 0 && !IsFocused;
            PreparePresenter(showPlaceholder ? PlaceholderText : Text);
            _presenter.AlignmentWidth = _scroller.ViewportBounds.Width;
            _presenter.Color = showPlaceholder ? PlaceholderForeground : Foreground;
            if (IsFocused && !_wasFocused)
                RestartCaretBlink();
            _presenter.ShowCaret = IsFocused && _caretShown;
            _presenter.ShowCapsLock = IsFocused && _capsLockShown;
            _presenter.CaretIndex = showPlaceholder ? 0 : Math.Max(0, Math.Min(_caretIndex, Text.Length));
            if (_wasFocused && !IsFocused && ClearSelectionOnLostFocus)
                _selectionStart = _selectionEnd = _caretIndex;
            _wasFocused = IsFocused;
            _presenter.SelectionStart = showPlaceholder ? 0 : _selectionStart;
            _presenter.SelectionEnd = showPlaceholder ? 0 : _selectionEnd;
            _presenter.ShowSelectionHighlight = IsFocused || IsInactiveSelectionHighlightEnabled;
            _presenter.SelectionBrush = SelectionBrush;
            _presenter.SelectionForegroundBrush = SelectionForegroundBrush;
            _presenter.CaretBrush = CaretBrush;
            _presenter.CaretBlinkInterval = CaretBlinkInterval;

            _scroller.RefreshContentLayout();
            if (IsFocused)
                RevealCaret();
            else if (showPlaceholder)
            {
                _scroller.HorizontalOffset = 0f;
                _scroller.VerticalOffset = 0f;
            }
        }

        // A press puts the caret under the pointer; dragging selects from there.
        internal override void PointerPressedCore(Vector2 point)
        {
            int index = IndexAt(point);
            if (index < 0)
                return;
            _caretIndex = _selectionStart = _selectionEnd = index;
            _selectingWithPointer = true;
            RestartCaretBlink();
            RevealCaret();
            Invalidate(UiInvalidation.Render);
        }

        internal override void PointerMovedCore(Vector2 point, Vector2 delta)
        {
            if (!_selectingWithPointer)
                return;
            int index = IndexAt(point);
            if (index < 0 || index == _selectionEnd)
                return;
            _selectionEnd = _caretIndex = index;
            RevealCaret();
            Invalidate(UiInvalidation.Render);
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            _selectingWithPointer = false;
        }

        internal override void PointerCaptureLostCore()
        {
            _selectingWithPointer = false;
        }

        // The caret index under a point, or -1 before the template is applied.
        int IndexAt(Vector2 point)
        {
            if (_presenter == null || _scroller == null)
                return -1;
            PreparePresenter(Text);
            _presenter.CaretIndex = _caretIndex;
            _scroller.RefreshContentLayout();
            return _presenter.GetCaretIndexAt(new Vector2(
                point.X - _scroller.ViewportBounds.X + _scroller.HorizontalOffset,
                point.Y - _scroller.ViewportBounds.Y + _scroller.VerticalOffset));
        }

        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null)
                return;
            string text = Text;
            int caret = _caretIndex, start = _selectionStart, end = _selectionEnd;
            KeyboardEdit(input);
            // The caret shows solid after each edit or move, then blinks again.
            if (caret != _caretIndex || start != _selectionStart || end != _selectionEnd ||
                !string.Equals(text, Text, StringComparison.Ordinal))
                RestartCaretBlink();
        }

        void KeyboardEdit(IInputSource input)
        {
            string before = Text;
            int caretBefore = _caretIndex;
            string value = before;
            bool changed = false;
            bool control = input.IsKeyPressed(Key.Control) || input.IsKeyPressed(Key.LeftControl) || input.IsKeyPressed(Key.RightControl);
            bool shift = input.IsKeyPressed(Key.Shift) || input.IsKeyPressed(Key.LeftShift) || input.IsKeyPressed(Key.RightShift);
            bool readOnly = IsReadOnly;

            if (control && input.IsNewKeyPressed(Key.A))
            {
                SelectAll();
                return;
            }
            if (control && (input.IsNewKeyPressed(Key.C) || input.IsNewKeyPressed(Key.Insert)))
            {
                Copy();
                return;
            }
            if (control && input.IsNewKeyPressed(Key.X) || shift && input.IsNewKeyPressed(Key.Delete))
            {
                Cut();
                return;
            }
            if (control && input.IsNewKeyPressed(Key.V) || shift && input.IsNewKeyPressed(Key.Insert))
            {
                Paste();
                return;
            }
            if (control && (input.IsNewKeyPressed(Key.Y) || shift && input.IsNewKeyPressed(Key.Z)))
            {
                if (!readOnly)
                    Redo();
                return;
            }
            if (control && input.IsNewKeyPressed(Key.Z))
            {
                if (!readOnly)
                    Undo();
                return;
            }

            if (!readOnly)
            {
                foreach (char character in input.TextInput)
                {
                    if (character == '\b' || char.IsControl(character))
                        continue;
                    if (HasSelection)
                    {
                        value = DeleteSelection(value);
                        changed = true;
                    }
                    if (MaxLength > 0 && value.Length >= MaxLength)
                        continue;
                    value = value.Insert(_caretIndex, character.ToString());
                    _caretIndex++;
                    _selectionStart = _selectionEnd = _caretIndex;
                    changed = true;
                }
                string newLine = NewLine;
                if (AcceptsReturn && ShouldRepeatKey(input, Key.Enter, ref _enterHeldFrames) && newLine.Length > 0)
                {
                    if (HasSelection)
                        value = DeleteSelection(value);
                    if (MaxLength <= 0 || value.Length + newLine.Length <= MaxLength)
                    {
                        value = value.Insert(_caretIndex, newLine);
                        _caretIndex += newLine.Length;
                        _selectionStart = _selectionEnd = _caretIndex;
                    }
                    changed = true;
                }
                if (AcceptsTab && input.IsNewKeyPressed(Key.Tab) && (MaxLength <= 0 || value.Length < MaxLength || HasSelection))
                {
                    if (HasSelection)
                        value = DeleteSelection(value);
                    value = value.Insert(_caretIndex, "\t");
                    _caretIndex++;
                    _selectionStart = _selectionEnd = _caretIndex;
                    changed = true;
                }
            }

            bool back = ShouldRepeatKey(input, Key.Back, ref _backspaceHeldFrames);
            bool delete = ShouldRepeatKey(input, Key.Delete, ref _deleteHeldFrames);
            if (!readOnly && (back || delete) && HasSelection)
            {
                value = DeleteSelection(value);
                changed = true;
            }
            else if (!readOnly && back && _caretIndex > 0)
            {
                int before1 = Previous(value, _caretIndex);
                value = value.Remove(before1, _caretIndex - before1);
                _caretIndex = before1;
                _selectionStart = _selectionEnd = _caretIndex;
                changed = true;
            }
            else if (!readOnly && delete && _caretIndex < value.Length)
            {
                value = value.Remove(_caretIndex, Next(value, _caretIndex) - _caretIndex);
                changed = true;
            }
            if (ShouldRepeatKey(input, Key.Left, ref _leftHeldFrames))
                MoveCaret(HasSelection && !shift ? Math.Min(_selectionStart, _selectionEnd) : Previous(value, _caretIndex), shift);
            if (ShouldRepeatKey(input, Key.Right, ref _rightHeldFrames))
                MoveCaret(HasSelection && !shift ? Math.Max(_selectionStart, _selectionEnd) : Next(value, _caretIndex), shift);
            bool up = ShouldRepeatKey(input, Key.Up, ref _upHeldFrames);
            bool down = ShouldRepeatKey(input, Key.Down, ref _downHeldFrames);
            if ((up || down) && _presenter != null && _scroller != null)
            {
                // The index under the caret one line up or down (the first or last line goes to the text's start or end).
                PreparePresenter(value);
                _presenter.CaretIndex = _caretIndex;
                int line = _presenter.LineOf(_caretIndex);
                int lines = _presenter.LineCount;
                RectangleF caret = _presenter.GetCaretBounds();
                if (up)
                    MoveCaret(line == 0 ? 0 : _presenter.GetCaretIndexAt(new Vector2(caret.X, caret.Center.Y - _presenter.ActualLineHeight)), shift);
                else
                    MoveCaret(line >= lines - 1 ? value.Length : _presenter.GetCaretIndexAt(new Vector2(caret.X, caret.Center.Y + _presenter.ActualLineHeight)), shift);
            }
            bool home = input.IsNewKeyPressed(Key.Home), end = input.IsNewKeyPressed(Key.End);
            if ((home || end) && !control && IsMultiline && _presenter != null && _scroller != null)
            {
                // Home and End keep to the caret's line; Ctrl+Home and Ctrl+End go to the text's ends.
                PreparePresenter(value);
                MoveCaret(home ? _presenter.GetLineStart(_caretIndex) : _presenter.GetLineEnd(_caretIndex), shift);
            }
            else if (home)
                MoveCaret(0, shift);
            else if (end)
                MoveCaret(value.Length, shift);

            if (changed)
            {
                RecordUndo(before, caretBefore);
                Text = value;
                if (TextChanged != null)
                    TextChanged(Text);
            }
        }

        // The caret index one character back or forward; a \r\n line break counts as one.
        static int Previous(string value, int index)
        {
            if (index <= 0)
                return 0;
            return index >= 2 && value[index - 1] == '\n' && value[index - 2] == '\r' ? index - 2 : index - 1;
        }

        static int Next(string value, int index)
        {
            if (index >= value.Length)
                return value.Length;
            return index + 1 < value.Length && value[index] == '\r' && value[index + 1] == '\n' ? index + 2 : index + 1;
        }

        // Removes the selected text and puts the caret where it was.
        string DeleteSelection(string value)
        {
            int start = Math.Min(Math.Min(_selectionStart, _selectionEnd), value.Length);
            int end = Math.Min(Math.Max(_selectionStart, _selectionEnd), value.Length);
            _caretIndex = _selectionStart = _selectionEnd = start;
            return value.Remove(start, end - start);
        }

        // Moves the caret, extending the selection from its anchor or collapsing it.
        void MoveCaret(int index, bool extend)
        {
            _caretIndex = index;
            if (!extend)
                _selectionStart = index;
            _selectionEnd = index;
            Invalidate(UiInvalidation.Render);
        }

        string Limit(string value)
        {
            return MaxLength > 0 && value.Length > MaxLength
                ? value.Substring(0, MaxLength)
                : value;
        }

        static bool ShouldRepeatKey(IInputSource input, Key key, ref int heldFrames)
        {
            if (!input.IsKeyPressed(key))
            {
                heldFrames = 0;
                return false;
            }
            if (input.IsNewKeyPressed(key))
            {
                heldFrames = 1;
                return true;
            }
            heldFrames++;
            return heldFrames >= KeyRepeatDelayFrames &&
                   (heldFrames - KeyRepeatDelayFrames) % KeyRepeatIntervalFrames == 0;
        }

        void RevealCaret()
        {
            if (_presenter == null || _scroller == null)
                return;
            PreparePresenter(Text);
            _presenter.CaretIndex = Math.Max(0, Math.Min(_caretIndex, Text.Length));
            _presenter.ShowCaret = true;
            _scroller.RefreshContentLayout();
            RectangleF caret = _presenter.GetCaretBounds();
            if (!IsMultiline)
                caret = new RectangleF(caret.X, 0f, caret.Width, Math.Max(1f, _scroller.ViewportHeight));
            _scroller.BringIntoView(caret, CaretRevealMargin);
        }
    }

    /// <summary>TextChangingEventArgs (Avalonia): TextBox.TextChanging's arguments.</summary>
    public sealed class TextChangingEventArgs : RoutedEventArgs
    {
        public TextChangingEventArgs(RoutedEvent routedEvent, object source)
            : base(routedEvent, source)
        {
        }
    }
}
