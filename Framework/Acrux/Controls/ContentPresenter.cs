using System;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// Avalonia's ContentPresenter: shows a Content in a template, as <see cref="ContentControl"/> does (a visual as is,
    /// a value through ContentTemplate or a matching DataTemplates entry, else as text).
    /// </summary>
    public sealed class ContentPresenter : Decorator
    {
        // Bound to its templated parent's Content ({TemplateBinding Content}) where that parent hosts its content itself.
        internal bool HostsTemplatedContent { get; set; }

        public static readonly StyledProperty<object> ContentProperty =
            StyledProperty.Register<ContentPresenter, object>(nameof(Content), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<ContentPresenter, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);

        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<ContentPresenter, HorizontalAlignment>(
                nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<ContentPresenter, VerticalAlignment>(
                nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

        public static readonly StyledProperty<HorizontalAlignment> TextAlignmentProperty =
            StyledProperty.Register<ContentPresenter, HorizontalAlignment>(nameof(TextAlignment), HorizontalAlignment.Left, UiInvalidation.Measure);
        public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
            StyledProperty.Register<ContentPresenter, TextWrapping>(nameof(TextWrapping), TextWrapping.NoWrap, UiInvalidation.Measure);
        public static readonly StyledProperty<TextTrimming> TextTrimmingProperty =
            StyledProperty.Register<ContentPresenter, TextTrimming>(nameof(TextTrimming), TextTrimming.None, UiInvalidation.Measure);
        public static readonly StyledProperty<float> LineHeightProperty =
            StyledProperty.Register<ContentPresenter, float>(nameof(LineHeight), float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<int> MaxLinesProperty =
            StyledProperty.Register<ContentPresenter, int>(nameof(MaxLines), 0, UiInvalidation.Measure);

        public static readonly StyledProperty<bool> RecognizesAccessKeyProperty =
            StyledProperty.Register<ContentPresenter, bool>(nameof(RecognizesAccessKey), false, UiInvalidation.Measure);

        /// <summary>ContentPresenter.RecognizesAccessKey: text content's access-key marker (the first single '_') is
        /// dropped and the character after it underlined; "__" shows one '_'. (Acrux does not yet move focus on the
        /// key itself.)</summary>
        public bool RecognizesAccessKey
        {
            get { return GetValue(RecognizesAccessKeyProperty); }
            set { SetValue(RecognizesAccessKeyProperty, value); }
        }

        TextBlock _accessKeyHost;
        string _accessKeyText;

        // Shows text content without its access-key marker, the key underlined.
        void ApplyAccessKey(TextBlock text)
        {
            string content = RecognizesAccessKey ? Content as string : null;
            if (content == null || content.IndexOf('_') < 0)
            {
                if (_accessKeyHost != null && ReferenceEquals(_accessKeyHost, text))
                    text.Inlines = null;
                _accessKeyHost = null;
                _accessKeyText = null;
                return;
            }
            if (ReferenceEquals(_accessKeyHost, text) && content == _accessKeyText)
                return;
            _accessKeyHost = text;
            _accessKeyText = content;
            var before = new System.Text.StringBuilder();
            var after = new System.Text.StringBuilder();
            char key = '\0';
            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];
                System.Text.StringBuilder into = key == '\0' ? before : after;
                if (c == '_' && i + 1 < content.Length)
                {
                    char next = content[i + 1];
                    i++;
                    if (next == '_' || key != '\0')
                        into.Append(next);
                    else
                        key = next;
                    continue;
                }
                into.Append(c);
            }
            var inlines = new Acrux.Controls.Documents.InlineCollection();
            if (before.Length > 0)
                inlines.Add(new Acrux.Controls.Documents.Run(before.ToString()));
            if (key != '\0')
            {
                var underline = new Acrux.Controls.Documents.Underline();
                underline.Inlines.Add(new Acrux.Controls.Documents.Run(key.ToString()));
                inlines.Add(underline);
            }
            if (after.Length > 0)
                inlines.Add(new Acrux.Controls.Documents.Run(after.ToString()));
            text.Inlines = inlines;
        }

        /// <summary>The text's alignment when the content is shown as text.</summary>
        public HorizontalAlignment TextAlignment
        {
            get { return GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        /// <summary>Whether text content wraps.</summary>
        public TextWrapping TextWrapping
        {
            get { return GetValue(TextWrappingProperty); }
            set { SetValue(TextWrappingProperty, value); }
        }

        /// <summary>How text content that does not fit is cut.</summary>
        public TextTrimming TextTrimming
        {
            get { return GetValue(TextTrimmingProperty); }
            set { SetValue(TextTrimmingProperty, value); }
        }

        /// <summary>The line height of text content (NaN: the font's).</summary>
        public float LineHeight
        {
            get { return GetValue(LineHeightProperty); }
            set { SetValue(LineHeightProperty, value); }
        }

        /// <summary>The most lines text content shows (0: no limit).</summary>
        public int MaxLines
        {
            get { return GetValue(MaxLinesProperty); }
            set { SetValue(MaxLinesProperty, value); }
        }

        // Gives the TextBlock built for text content the presenter's text settings (those set away from the defaults,
        // so styles on that TextBlock keep working otherwise).
        void ApplyTextSettings()
        {
            TextBlock text = _slot.TextHost;
            if (text == null)
                return;
            if (TextAlignment != HorizontalAlignment.Left)
                text.TextAlignment = TextAlignment;
            if (TextWrapping != TextWrapping.NoWrap)
                text.TextWrapping = TextWrapping;
            if (TextTrimming != TextTrimming.None)
                text.TextTrimming = TextTrimming;
            if (!float.IsNaN(LineHeight))
                text.LineHeight = LineHeight;
            if (MaxLines != 0)
                text.MaxLines = MaxLines;
            ApplyAccessKey(text);
        }

        readonly ContentSlot _slot;

        public ContentPresenter()
        {
            _slot = new ContentSlot(this, visual => Child = visual, () => Child);
        }

        public object Content
        {
            get { return GetValue(ContentProperty); }
            set { SetValue(ContentProperty, value); }
        }

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ContentProperty || property == ContentTemplateProperty)
                _slot.Changed(Content);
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

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            _slot.Ensure(Content, ContentTemplate);
            ApplyTextSettings();
            Vector2 size = base.MeasureOverride(availableSize);
            var button = TemplatedParent as Button;
            if (button == null || Child != null)
                return size;
            Vector4 padding = Padding;
            return Vector2.Max(size, button.MeasureDrawnContent() +
                new Vector2(Math.Max(0f, padding.X) + Math.Max(0f, padding.Z), Math.Max(0f, padding.Y) + Math.Max(0f, padding.W)));
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            Acrux.Core.VisualElement child = Child;
            if (child == null || !child.Visible)
            {
                base.ArrangeChildren(bounds);
                return;
            }
            Vector4 padding = Padding;
            float left = bounds.X + Math.Max(0f, padding.X);
            float top = bounds.Y + Math.Max(0f, padding.Y);
            float width = Math.Max(0f, bounds.Right - Math.Max(0f, padding.Z) - left);
            float height = Math.Max(0f, bounds.Bottom - Math.Max(0f, padding.W) - top);
            float childWidth = HorizontalContentAlignment == HorizontalAlignment.Stretch
                ? width
                : Math.Min(width, child.DesiredSize.X);
            float childHeight = VerticalContentAlignment == VerticalAlignment.Stretch
                ? height
                : Math.Min(height, child.DesiredSize.Y);
            float x = HorizontalContentAlignment == HorizontalAlignment.Center ? left + (width - childWidth) * 0.5f
                : HorizontalContentAlignment == HorizontalAlignment.Right ? left + width - childWidth
                : left;
            float y = VerticalContentAlignment == VerticalAlignment.Center ? top + (height - childHeight) * 0.5f
                : VerticalContentAlignment == VerticalAlignment.Bottom ? top + height - childHeight
                : top;
            child.ArrangeInSlot(new RectangleF(x, y, childWidth, childHeight));
            ArrangeTemplate(bounds);
        }

        protected override void DrawSelf(RenderContext context)
        {
            var button = TemplatedParent as Button;
            if (button != null)
                button.DrawPresenterContent(context, Bounds);
        }
    }
}
