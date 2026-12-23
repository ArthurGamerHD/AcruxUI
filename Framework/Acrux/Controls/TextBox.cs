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

        public static readonly StyledProperty<string> TextProperty =
            StyledProperty.Register<TextBox, string>(nameof(Text), string.Empty, UiInvalidation.Measure);
        public static readonly StyledProperty<string> PlaceholderTextProperty =
            StyledProperty.Register<TextBox, string>(nameof(PlaceholderText), string.Empty);
        public static readonly StyledProperty<int> MaxLengthProperty =
            StyledProperty.Register<TextBox, int>(nameof(MaxLength), 128);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<TextBox, Vector4>(
                nameof(Padding), new Vector4(10f, 0f, 10f, 0f), UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<TextBox, Vector4>(nameof(CornerRadius), new Vector4(6f));
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<TextBox, Vector4>(nameof(BorderThickness), new Vector4(1f));
        /// <summary>The text's size (Avalonia's TemplatedControl.FontSize), in Acrux text scale units.</summary>
        public static readonly StyledProperty<float> FontSizeProperty =
            StyledProperty.Register<TextBox, float>(nameof(FontSize), 0.72f, UiInvalidation.Measure);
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
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<TextBox, BackgroundBrush>(
                "Background", new SolidColorBrush(new Color(32, 38, 42, 245)));
        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<TextBox, Color>(nameof(BorderBrush), new Color(82, 98, 107));
        public static readonly StyledProperty<Color> ForegroundProperty =
            StyledProperty.Register<TextBox, Color>(nameof(Foreground), Color.White);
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

        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }

        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, value); }
        }

        public float FontSize
        {
            get { return GetValue(FontSizeProperty); }
            set { SetValue(FontSizeProperty, value); }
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

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        public Color Foreground
        {
            get { return GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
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
            UpdateInnerContent();
            UpdateClearButton();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == InnerLeftContentProperty || property == InnerRightContentProperty)
                UpdateInnerContent();
            else if (property == TextProperty)
                UpdateClearButton();
            else if (property == IsReadOnlyProperty)
                PseudoClasses.Set(":readonly", IsReadOnly);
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
            return new Vector2(
                Math.Min(availableSize.X, 260f),
                Math.Min(availableSize.Y, 34f));
        }

        protected override bool HitTestSelf(Vector2 point) { return true; }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ArrangeTemplate(bounds);
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (_presenter == null || _scroller == null)
                return;
            bool showPlaceholder = Text.Length == 0 && !IsFocused;
            _presenter.Text = showPlaceholder ? PlaceholderText : Text;
            _presenter.Scale = FontSize;
            _presenter.TextAlignment = TextAlignment;
            _presenter.AlignmentWidth = _scroller.ViewportBounds.Width;
            _presenter.Color = showPlaceholder ? PlaceholderForeground : Foreground;
            _presenter.ShowCaret = IsFocused;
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

            _scroller.RefreshContentLayout();
            if (IsFocused)
                RevealCaret();
            else if (showPlaceholder)
                _scroller.HorizontalOffset = 0f;
        }

        // A press puts the caret under the pointer; dragging selects from there.
        internal override void PointerPressedCore(Vector2 point)
        {
            int index = IndexAt(point);
            if (index < 0)
                return;
            _caretIndex = _selectionStart = _selectionEnd = index;
            _selectingWithPointer = true;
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
            _presenter.Text = Text;
            _presenter.CaretIndex = _caretIndex;
            _presenter.TextAlignment = TextAlignment;
            _presenter.AlignmentWidth = _scroller.ViewportBounds.Width;
            _scroller.RefreshContentLayout();
            float contentX = point.X - _scroller.ViewportBounds.X + _scroller.HorizontalOffset;
            return _presenter.GetCaretIndexAt(contentX);
        }

        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null)
                return;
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
                value = value.Remove(_caretIndex - 1, 1);
                _caretIndex--;
                _selectionStart = _selectionEnd = _caretIndex;
                changed = true;
            }
            else if (!readOnly && delete && _caretIndex < value.Length)
            {
                value = value.Remove(_caretIndex, 1);
                changed = true;
            }
            if (ShouldRepeatKey(input, Key.Left, ref _leftHeldFrames))
                MoveCaret(HasSelection && !shift ? Math.Min(_selectionStart, _selectionEnd) : Math.Max(0, _caretIndex - 1), shift);
            if (ShouldRepeatKey(input, Key.Right, ref _rightHeldFrames))
                MoveCaret(HasSelection && !shift ? Math.Max(_selectionStart, _selectionEnd) : Math.Min(value.Length, _caretIndex + 1), shift);
            if (input.IsNewKeyPressed(Key.Home))
                MoveCaret(0, shift);
            if (input.IsNewKeyPressed(Key.End))
                MoveCaret(value.Length, shift);

            if (changed)
            {
                RecordUndo(before, caretBefore);
                Text = value;
                if (TextChanged != null)
                    TextChanged(Text);
            }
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
            _presenter.Text = Text;
            _presenter.CaretIndex = Math.Max(0, Math.Min(_caretIndex, Text.Length));
            _presenter.ShowCaret = true;
            _scroller.RefreshContentLayout();
            float caretX = _presenter.GetCaretOffset();
            _scroller.BringIntoView(
                new RectangleF(caretX, 0f, Math.Max(1f, _presenter.CaretWidth),
                    Math.Max(1f, _scroller.ViewportHeight)),
                CaretRevealMargin);
        }
    }
}
