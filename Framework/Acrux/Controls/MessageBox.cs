using System;
using System.Collections.Generic;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using Acrux.Core.Input;
using Acrux.Controls.Chrome;
using VRageMath;

namespace Acrux.Controls
{
    public enum MessageBoxResult
    {
        None,
        Ok,
        Cancel,
        Close
    }

    public struct MessageBoxButton
    {
        public MessageBoxButton(string text, MessageBoxResult result)
        {
            Text = text;
            Result = result;
        }

        public string Text { get; private set; }
        public MessageBoxResult Result { get; private set; }

        public static MessageBoxButton Ok => new MessageBoxButton("OK", MessageBoxResult.Ok);

        public static MessageBoxButton Cancel => new MessageBoxButton("Cancel", MessageBoxResult.Cancel);

        public static MessageBoxButton Close => new MessageBoxButton("Close", MessageBoxResult.Close);
    }

    /// <summary>
    /// Retained modal dialog rendered through VisualTree's overlay pass. Add one
    /// instance to a screen root and reuse it for every message shown by that screen.
    /// </summary>
    public sealed class MessageBox : VisualElement, IOverlayProvider, IModalOverlayProvider
    {
        static readonly IReadOnlyList<VisualElement> NoVisualChildren =
            new VisualElement[0];

        public static readonly StyledProperty<Color> OverlayColorProperty =
            StyledProperty.Register<MessageBox, Color>(
                nameof(OverlayColor), new Color(0, 0, 0, 150));
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<MessageBox, BackgroundBrush>(
                nameof(Background),
                new SolidColorBrush(new Color(40, 47, 52, 252)));
        public static readonly StyledProperty<Color> BorderColorProperty =
            StyledProperty.Register<MessageBox, Color>(
                nameof(BorderColor), new Color(82, 98, 107));
        public static readonly StyledProperty<Color> TitleColorProperty =
            StyledProperty.Register<MessageBox, Color>(
                nameof(TitleColor), Color.White);
        public static readonly StyledProperty<Color> DescriptionColorProperty =
            StyledProperty.Register<MessageBox, Color>(
                nameof(DescriptionColor), new Color(225, 230, 233));
        public static readonly StyledProperty<float> DialogWidthProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(DialogWidth), 520f, UiInvalidation.Measure);
        public static readonly StyledProperty<float> DialogHeightProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(DialogHeight), float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<float> MaximumDescriptionHeightProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(MaximumDescriptionHeight), 300f, UiInvalidation.Measure);
        public static readonly StyledProperty<float> MinimumDescriptionHeightProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(MinimumDescriptionHeight), 36f, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<MessageBox, Vector4>(
                nameof(CornerRadius), new Vector4(7f), UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<MessageBox, Vector4>(nameof(BorderThickness), new Vector4(1f), UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<MessageBox, Vector4>(
                nameof(Padding), new Vector4(18f), UiInvalidation.Measure);
        public static readonly StyledProperty<float> ContentSpacingProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(ContentSpacing), 12f, UiInvalidation.Measure);
        public static readonly StyledProperty<float> ButtonSpacingProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(ButtonSpacing), 12f, UiInvalidation.Measure);
        public static readonly StyledProperty<float> TitleScaleProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(TitleScale), 0.78f, UiInvalidation.Measure);
        public static readonly StyledProperty<float> DescriptionScaleProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(DescriptionScale), 0.62f, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> TitleHorizontalTextAlignmentProperty =
            StyledProperty.Register<MessageBox, HorizontalAlignment>(
                nameof(TitleHorizontalTextAlignment), HorizontalAlignment.Left, UiInvalidation.Render);
        public static readonly StyledProperty<VerticalAlignment> TitleVerticalTextAlignmentProperty =
            StyledProperty.Register<MessageBox, VerticalAlignment>(
                nameof(TitleVerticalTextAlignment), VerticalAlignment.Center, UiInvalidation.Render);
        public static readonly StyledProperty<HorizontalAlignment> DescriptionHorizontalTextAlignmentProperty =
            StyledProperty.Register<MessageBox, HorizontalAlignment>(
                nameof(DescriptionHorizontalTextAlignment), HorizontalAlignment.Left, UiInvalidation.Render);
        public static readonly StyledProperty<VerticalAlignment> DescriptionVerticalTextAlignmentProperty =
            StyledProperty.Register<MessageBox, VerticalAlignment>(
                nameof(DescriptionVerticalTextAlignment), VerticalAlignment.Top, UiInvalidation.Render);
        public static readonly StyledProperty<Color> SeparatorColorProperty =
            StyledProperty.Register<MessageBox, Color>(
                nameof(SeparatorColor), new Color(82, 98, 107), UiInvalidation.Render);
        public static readonly StyledProperty<float> SeparatorWidthFractionProperty =
            StyledProperty.Register<MessageBox, float>(
                nameof(SeparatorWidthFraction), 1f, UiInvalidation.Measure);

        readonly Border _overlay;
        readonly Border _dialog;
        readonly StackPanel _content;
        readonly Grid _titleBar;
        readonly TextBlock _title;
        readonly CaptionButton _maximize;
        readonly CaptionButton _close;
        readonly Border _separator;
        readonly ScrollViewer _descriptionScroller;
        readonly WrappingTextBlock _description;
        readonly StackPanel _buttonsPanel;
        readonly Button[] _buttons = new Button[3];
        readonly MessageBoxButton[] _buttonDefinitions = new MessageBoxButton[3];

        Action<MessageBoxResult> _showClosed;
        MessageBoxResult _escapeResult = MessageBoxResult.Close;
        bool _expanded;

        public MessageBox()
        {
            // The title bar's and caption buttons' sizes come from the theme (message-box-title-bar, message-box-title,
            // message-box-caption-button), so a theme can lay its caption out as its platform does.
            _title = new TextBlock
            {
                StyleClass = "message-box-title",
                TextAlignment = HorizontalAlignment.Left,
                VerticalTextAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _titleBar = new Grid(2, 1) { StyleClass = "message-box-title-bar" };
            _titleBar.SetColumnDefinitions(GridLength.Star, new GridLength(56f));
            _titleBar.Set(_title, 0, 0);
            var captionButtons = _titleBar.Set(new StackPanel
            {
                Orientation = StackOrientation.Horizontal,
                Spacing = 6f,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            }, 1, 0);
            _maximize = captionButtons.Add(new CaptionButton(CaptionGlyph.Maximize, "message-box-caption-button maximize"));
            _maximize.Clicked = () =>
            {
                _expanded = !_expanded;
                UpdateOverlayLayout();
            };
            _close = captionButtons.Add(new CaptionButton(CaptionGlyph.Close, "message-box-caption-button close"));
            _close.Clicked = () => Close(_escapeResult);
            _separator = new Border
            {
                StyleClass = "message-box-separator",
                Height = 1f,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _description = new WrappingTextBlock
            {
                StyleClass = "message-box-description"
            };
            _descriptionScroller = new ScrollViewer
            {
                StyleClass = "message-box-scroll-viewer",
                Child = _description,
                VerticalScrollEnabled = true,
                HorizontalScrollEnabled = false
            };

            _buttonsPanel = new StackPanel
            {
                StyleClass = "message-box-buttons",
                Orientation = StackOrientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            for (int i = 0; i < _buttons.Length; i++)
            {
                int buttonIndex = i;
                _buttons[i] = _buttonsPanel.Add(new Button
                {
                    StyleClass = "message-box-button",
                    Visible = false
                });
                _buttons[i].Clicked = () => ActivateButton(buttonIndex);
            }

            _content = new StackPanel
            {
                StyleClass = "message-box-content"
            };
            _content.Add(_titleBar);
            _content.Add(_separator);
            _content.Add(_descriptionScroller);
            _content.Add(_buttonsPanel);

            _dialog = new Border
            {
                StyleClass = "message-box-dialog",
                Child = _content,
                Interactive = true,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _overlay = new Border
            {
                StyleClass = "message-box-overlay",
                Child = _dialog,
                Interactive = true,
                BorderThickness = Vector4.Zero,
                Visible = false
            };

            // The overlay is a logical child so it inherits styles and text metrics,
            // but it is drawn only by VisualTree's overlay pass.
            AddChild(_overlay);
        }

        public override IReadOnlyList<VisualElement> VisualChildren => NoVisualChildren;

        bool _isOpen;

        public bool IsOpen
        {
            get { return _isOpen; }
            private set
            {
                if (_isOpen == value)
                    return;
                _isOpen = value;
                VisualTree.OverlayOpenChanged(value);
            }
        }
        public event Action<MessageBoxResult> Closed;

        public Color OverlayColor
        {
            get { return GetValue(OverlayColorProperty); }
            set { SetValue(OverlayColorProperty, value); }
        }

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public Color BorderColor
        {
            get { return GetValue(BorderColorProperty); }
            set { SetValue(BorderColorProperty, value); }
        }

        public Color TitleColor
        {
            get { return GetValue(TitleColorProperty); }
            set { SetValue(TitleColorProperty, value); }
        }

        public Color DescriptionColor
        {
            get { return GetValue(DescriptionColorProperty); }
            set { SetValue(DescriptionColorProperty, value); }
        }

        public float DialogWidth
        {
            get { return GetValue(DialogWidthProperty); }
            set { SetValue(DialogWidthProperty, Math.Max(1f, value)); }
        }

        public float DialogHeight
        {
            get { return GetValue(DialogHeightProperty); }
            set { SetValue(DialogHeightProperty, value); }
        }

        public float MaximumDescriptionHeight
        {
            get { return GetValue(MaximumDescriptionHeightProperty); }
            set { SetValue(MaximumDescriptionHeightProperty, Math.Max(1f, value)); }
        }

        public float MinimumDescriptionHeight
        {
            get { return GetValue(MinimumDescriptionHeightProperty); }
            set { SetValue(MinimumDescriptionHeightProperty, Math.Max(0f, value)); }
        }

        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        public float ContentSpacing
        {
            get { return GetValue(ContentSpacingProperty); }
            set { SetValue(ContentSpacingProperty, Math.Max(0f, value)); }
        }

        public float ButtonSpacing
        {
            get { return GetValue(ButtonSpacingProperty); }
            set { SetValue(ButtonSpacingProperty, Math.Max(0f, value)); }
        }

        public float TitleScale
        {
            get { return GetValue(TitleScaleProperty); }
            set { SetValue(TitleScaleProperty, Math.Max(0f, value)); }
        }

        public float DescriptionScale
        {
            get { return GetValue(DescriptionScaleProperty); }
            set { SetValue(DescriptionScaleProperty, Math.Max(0f, value)); }
        }

        public HorizontalAlignment TitleHorizontalTextAlignment
        {
            get { return GetValue(TitleHorizontalTextAlignmentProperty); }
            set { SetValue(TitleHorizontalTextAlignmentProperty, value); }
        }

        public VerticalAlignment TitleVerticalTextAlignment
        {
            get { return GetValue(TitleVerticalTextAlignmentProperty); }
            set { SetValue(TitleVerticalTextAlignmentProperty, value); }
        }

        public HorizontalAlignment DescriptionHorizontalTextAlignment
        {
            get { return GetValue(DescriptionHorizontalTextAlignmentProperty); }
            set { SetValue(DescriptionHorizontalTextAlignmentProperty, value); }
        }

        public VerticalAlignment DescriptionVerticalTextAlignment
        {
            get { return GetValue(DescriptionVerticalTextAlignmentProperty); }
            set { SetValue(DescriptionVerticalTextAlignmentProperty, value); }
        }

        public Color SeparatorColor
        {
            get { return GetValue(SeparatorColorProperty); }
            set { SetValue(SeparatorColorProperty, value); }
        }

        public float SeparatorWidthFraction
        {
            get { return GetValue(SeparatorWidthFractionProperty); }
            set { SetValue(SeparatorWidthFractionProperty, Math.Max(0f, Math.Min(1f, value))); }
        }

        public void Show(
            string title,
            string description,
            Action<MessageBoxResult> closed = null)
        {
            Show(title, description, MessageBoxButton.Ok, null, null, closed);
        }

        /// <summary>One button with its own text and result (a form client mods can call: <see cref="MessageBoxButton"/> does not cross the toolkit bridge).</summary>
        public void Show(
            string title,
            string description,
            string buttonText,
            MessageBoxResult buttonResult,
            Action<MessageBoxResult> closed = null)
        {
            Show(title, description, new MessageBoxButton(buttonText, buttonResult), null, null, closed);
        }

        /// <summary>Two buttons with their own texts and results, e.g. a confirmation and Cancel (the bridge-safe form, as above).</summary>
        public void Show(
            string title,
            string description,
            string firstButtonText,
            MessageBoxResult firstButtonResult,
            string secondButtonText,
            MessageBoxResult secondButtonResult,
            Action<MessageBoxResult> closed = null)
        {
            Show(title, description, new MessageBoxButton(firstButtonText, firstButtonResult),
                new MessageBoxButton(secondButtonText, secondButtonResult), null, closed);
        }

        public void Show(
            string title,
            string description,
            MessageBoxButton button1,
            MessageBoxButton? button2 = null,
            MessageBoxButton? button3 = null,
            Action<MessageBoxResult> closed = null)
        {
            if (IsOpen)
                Close(MessageBoxResult.Close);

            _title.Text = title ?? string.Empty;
            _description.Text = description ?? string.Empty;
            _expanded = false;
            ConfigureButton(0, button1);
            ConfigureButton(1, button2);
            ConfigureButton(2, button3);
            _descriptionScroller.Offset = Vector2.Zero;
            _showClosed = closed;
            _escapeResult = FindEscapeResult();
            IsOpen = true;
            _overlay.Visible = true;
            Invalidate(UiInvalidation.Measure);
            UpdateOverlayLayout();
        }

        public void Close()
        {
            Close(MessageBoxResult.Close);
        }

        public void Close(MessageBoxResult result)
        {
            if (!IsOpen)
                return;

            IsOpen = false;
            _overlay.Visible = false;
            Action<MessageBoxResult> showClosed = _showClosed;
            _showClosed = null;
            Invalidate(UiInvalidation.Render);
            if (showClosed != null)
                showClosed(result);
            Action<MessageBoxResult> closed = Closed;
            if (closed != null)
                closed(result);
        }

        void ConfigureButton(int index, MessageBoxButton? definition)
        {
            Button button = _buttons[index];
            if (!definition.HasValue)
            {
                button.Visible = false;
                _buttonDefinitions[index] = default(MessageBoxButton);
                return;
            }

            MessageBoxButton value = definition.Value;
            _buttonDefinitions[index] = value;
            button.Text = string.IsNullOrWhiteSpace(value.Text)
                ? value.Result.ToString()
                : value.Text;
            button.Visible = true;
        }

        void ActivateButton(int index)
        {
            if (index < 0 || index >= _buttons.Length || !_buttons[index].Visible)
                return;
            Close(_buttonDefinitions[index].Result);
        }

        MessageBoxResult FindEscapeResult()
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i].Visible &&
                    _buttonDefinitions[i].Result == MessageBoxResult.Cancel)
                {
                    return MessageBoxResult.Cancel;
                }
            }
            return MessageBoxResult.Close;
        }

        bool IOverlayProvider.IsOverlayOpen => IsOpen;

        VisualElement IOverlayProvider.OverlayElement => _overlay;

        void IOverlayProvider.UpdateOverlayLayout() { UpdateOverlayLayout(); }
        void IOverlayProvider.CloseOverlay() { Close(_escapeResult); }

        void IModalOverlayProvider.HandleOverlayInput(IInputSource input)
        {
            if (input != null && input.IsNewKeyPressed(Key.Enter))
                ActivateButton(0);
        }

        void UpdateOverlayLayout()
        {
            if (!IsOpen)
                return;

            _overlay.BackgroundColor = OverlayColor;
            _dialog.Background = Background;
            _dialog.BorderBrush = BorderColor;
            _dialog.BorderThickness = BorderThickness;
            _dialog.CornerRadius = CornerRadius;
            _dialog.UseGeneratedTexture = CornerRadius != Vector4.Zero;
            _dialog.Padding = Padding;
            _dialog.Width = _expanded ? Math.Max(1f, Bounds.Width - 32f) : DialogWidth;
            _dialog.Height = _expanded ? Math.Max(1f, Bounds.Height - 32f) :
                float.IsNaN(DialogHeight) ? (float?)null : DialogHeight;
            _dialog.MaxWidth = Math.Max(1f, Bounds.Width - 32f);
            _dialog.MaxHeight = Math.Max(1f, Bounds.Height - 32f);
            _maximize.Glyph = _expanded ? CaptionGlyph.Restore : CaptionGlyph.Maximize;
            _content.Spacing = ContentSpacing;
            _buttonsPanel.Spacing = ButtonSpacing;
            _descriptionScroller.MinHeight = MinimumDescriptionHeight;
            _descriptionScroller.MaxHeight = Math.Min(
                _expanded ? Bounds.Height : MaximumDescriptionHeight,
                Math.Max(36f, Bounds.Height - 180f));
            _descriptionScroller.Height = _expanded
                ? Math.Max(36f, Bounds.Height - 180f) : (float?)null;
            _title.Foreground = TitleColor;
            _title.FontSize = TitleScale;
            _title.TextAlignment = TitleHorizontalTextAlignment;
            _title.VerticalTextAlignment = TitleVerticalTextAlignment;
            _description.Color = DescriptionColor;
            _description.Scale = DescriptionScale;
            _description.HorizontalTextAlignment = DescriptionHorizontalTextAlignment;
            _description.VerticalTextAlignment = DescriptionVerticalTextAlignment;
            _separator.BackgroundColor = SeparatorColor;
            _separator.Width = Math.Max(
                1f,
                (Math.Min(_dialog.Width ?? DialogWidth, _dialog.MaxWidth) - Padding.X - Padding.Z) *
                SeparatorWidthFraction);
            _overlay.Arrange(Bounds);
        }

        sealed class WrappingTextBlock : VisualElement
        {
            string _text;
            string _wrappedText = string.Empty;
            float _scale = 0.62f;
            float _wrappedWidth = -1f;

            public string Text
            {
                get { return _text; }
                set
                {
                    string next = value ?? string.Empty;
                    if (string.Equals(_text, next, StringComparison.Ordinal))
                        return;
                    _text = next;
                    _wrappedWidth = -1f;
                    Invalidate(UiInvalidation.Measure);
                }
            }

            public float Scale
            {
                get { return _scale; }
                set
                {
                    float next = Math.Max(0f, value);
                    if (Math.Abs(_scale - next) < 0.0001f)
                        return;
                    _scale = next;
                    _wrappedWidth = -1f;
                    Invalidate(UiInvalidation.Measure);
                }
            }

            public Color Color { get; set; } = Color.White;
            public HorizontalAlignment HorizontalTextAlignment { get; set; } = HorizontalAlignment.Left;
            public VerticalAlignment VerticalTextAlignment { get; set; } = VerticalAlignment.Top;

            protected override Vector2 MeasureOverride(Vector2 availableSize)
            {
                float width = float.IsPositiveInfinity(availableSize.X)
                    ? float.MaxValue
                    : Math.Max(1f, availableSize.X);
                EnsureWrapped(width);
                if (TextMetrics == null || string.IsNullOrEmpty(_wrappedText))
                    return Vector2.Zero;
                Vector2 measured = TextMetrics.Measure("White", _wrappedText, Scale);
                return new Vector2(
                    Math.Min(availableSize.X, measured.X),
                    Math.Min(availableSize.Y, measured.Y));
            }

            protected override void DrawSelf(RenderContext context)
            {
                EnsureWrapped(Math.Max(1f, Bounds.Width));
                float x = Bounds.X;
                HorizontalAlignment horizontal = HorizontalTextAlignment == HorizontalAlignment.Stretch
                    ? HorizontalAlignment.Left
                    : HorizontalTextAlignment;
                if (horizontal == HorizontalAlignment.Center)
                {
                    x = Bounds.X + Bounds.Width * 0.5f;
                }
                else if (horizontal == HorizontalAlignment.Right)
                {
                    x = Bounds.Right;
                }
                VerticalAlignment vertical = VerticalTextAlignment == VerticalAlignment.Stretch
                    ? VerticalAlignment.Top
                    : VerticalTextAlignment;
                float y = vertical == VerticalAlignment.Center
                    ? Bounds.Center.Y
                    : vertical == VerticalAlignment.Bottom
                        ? Bounds.Bottom
                        : Bounds.Y;
                context.Text(
                    _wrappedText,
                    new Vector2(x, y),
                    Scale,
                    Color,
                    horizontal,
                    vertical,
                    TextOptions.GetDropShadow(this));
            }

            void EnsureWrapped(float maximumWidth)
            {
                if (Math.Abs(_wrappedWidth - maximumWidth) < 0.5f)
                    return;
                _wrappedWidth = maximumWidth;
                _wrappedText = Wrap(Text ?? string.Empty, maximumWidth);
            }

            string Wrap(string value, float maximumWidth)
            {
                if (TextMetrics == null || maximumWidth >= float.MaxValue * 0.5f)
                    return value;

                string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] paragraphs = normalized.Split('\n');
                var lines = new List<string>();
                for (int paragraphIndex = 0;
                     paragraphIndex < paragraphs.Length;
                     paragraphIndex++)
                {
                    string remaining = paragraphs[paragraphIndex];
                    if (remaining.Length == 0)
                    {
                        lines.Add(string.Empty);
                        continue;
                    }

                    while (remaining.Length > 0)
                    {
                        if (MeasureWidth(remaining) <= maximumWidth)
                        {
                            lines.Add(remaining);
                            break;
                        }

                        int fit = FindFittingLength(remaining, maximumWidth);
                        int split = FindWordBoundary(remaining, fit);
                        string line = remaining.Substring(0, split).TrimEnd();
                        if (line.Length == 0)
                        {
                            split = Math.Max(1, fit);
                            line = remaining.Substring(0, split);
                        }
                        lines.Add(line);
                        remaining = remaining.Substring(split).TrimStart();
                    }
                }
                return string.Join("\n", lines.ToArray());
            }

            int FindFittingLength(string value, float maximumWidth)
            {
                int low = 1;
                int high = value.Length;
                while (low < high)
                {
                    int middle = low + (high - low + 1) / 2;
                    if (MeasureWidth(value.Substring(0, middle)) <= maximumWidth)
                        low = middle;
                    else
                        high = middle - 1;
                }
                return Math.Max(1, low);
            }

            static int FindWordBoundary(string value, int fit)
            {
                int maximum = Math.Min(value.Length, Math.Max(1, fit));
                for (int i = maximum; i > 0; i--)
                {
                    if (char.IsWhiteSpace(value[i - 1]))
                        return i;
                }
                return maximum;
            }

            float MeasureWidth(string value)
            {
                return TextMetrics.Measure("White", value, Scale).X;
            }
        }
    }
}
