using System;
using System.Collections.Generic;
using Acrux.Controls.Documents;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    public enum TextWrapping
    {
        NoWrap,
        Wrap
    }

    public enum TextTrimming
    {
        None,
        CharacterEllipsis,
        WordEllipsis,
        /// <summary>
        /// Keeps up to the first 8 characters, then the ellipsis, then as much of the end of the text as fits
        /// (Avalonia's TextTrimming.PrefixCharacterEllipsis).
        /// </summary>
        PrefixCharacterEllipsis
    }

    /// <summary>
    /// Attached text-rendering options.  These are intentionally independent of
    /// individual text controls so a theme can opt controls into text effects with
    /// owner-qualified setters such as TextOptions.DropShadow.
    /// </summary>
    public static class TextOptions
    {
        public static readonly StyledProperty<bool> DropShadowProperty =
            StyledProperty.RegisterAttachedInternal<Control, bool>(
                typeof(TextOptions),
                "DropShadow",
                false,
                UiInvalidation.Render);

        public static bool GetDropShadow(Control control)
        {
            if (control == null)
                throw new ArgumentNullException(nameof(control));
            return control.GetValue(DropShadowProperty);
        }

        public static void SetDropShadow(Control control, bool value)
        {
            if (control == null)
                throw new ArgumentNullException(nameof(control));
            control.SetValue(DropShadowProperty, value);
        }

        /// <summary>Forces attached-property registration before a stylesheet is parsed.</summary>
        public static void EnsureRegistered()
        {
            // Accessing the static field is sufficient; the CLR initializes this type first.
            StyledProperty<bool> ignored = DropShadowProperty;
        }
    }

    public class TextBlock : VisualElement
    {
        static TextBlock() { }

        public static readonly StyledProperty<string> TextProperty =
            StyledProperty.Register<TextBlock, string>(
                "Text", null, UiInvalidation.Measure);
        public static readonly StyledProperty<float> FontSizeProperty =
            StyledProperty.Register<TextBlock, float>(
                nameof(FontSize), 0.8f, UiInvalidation.Measure);
        public static readonly StyledProperty<string> FontFamilyProperty =
            StyledProperty.Register<TextBlock, string>(
                nameof(FontFamily), "White", UiInvalidation.Measure);
        public static readonly StyledProperty<Color> ForegroundProperty =
            StyledProperty.Register<TextBlock, Color>(
                nameof(Foreground), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<HorizontalAlignment> TextAlignmentProperty =
            StyledProperty.Register<TextBlock, HorizontalAlignment>(
                nameof(TextAlignment), HorizontalAlignment.Left, UiInvalidation.Render);
        internal static readonly StyledProperty<VerticalAlignment> VerticalTextAlignmentProperty =
            StyledProperty.RegisterInternal<TextBlock, VerticalAlignment>(
                nameof(VerticalTextAlignment), VerticalAlignment.Center, UiInvalidation.Render);
        public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
            StyledProperty.Register<TextBlock, TextWrapping>(
                nameof(TextWrapping), TextWrapping.NoWrap, UiInvalidation.Measure);
        public static readonly StyledProperty<TextTrimming> TextTrimmingProperty =
            StyledProperty.Register<TextBlock, TextTrimming>(
                nameof(TextTrimming), TextTrimming.None, UiInvalidation.Measure);
        /// <summary>TextBlock.FontWeight: Bold uses the family's "-Bold" variant (Space Engineers has no synthetic bold).</summary>
        public static readonly StyledProperty<FontWeight> FontWeightProperty =
            StyledProperty.Register<TextBlock, FontWeight>(nameof(FontWeight), FontWeight.Normal, UiInvalidation.Measure);
        /// <summary>TextBlock.FontStyle: Italic uses the family's "-Italic" variant.</summary>
        public static readonly StyledProperty<FontStyle> FontStyleProperty =
            StyledProperty.Register<TextBlock, FontStyle>(nameof(FontStyle), FontStyle.Normal, UiInvalidation.Measure);
        public static readonly StyledProperty<TextDecorationCollection> TextDecorationsProperty =
            StyledProperty.Register<TextBlock, TextDecorationCollection>(nameof(TextDecorations), null, UiInvalidation.Measure);
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<TextBlock, BackgroundBrush>(nameof(Background), null, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<TextBlock, Vector4>(nameof(Padding), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<float> LineHeightProperty =
            StyledProperty.Register<TextBlock, float>(nameof(LineHeight), float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<float> LineSpacingProperty =
            StyledProperty.Register<TextBlock, float>(nameof(LineSpacing), 0f, UiInvalidation.Measure);
        public static readonly StyledProperty<int> MaxLinesProperty =
            StyledProperty.Register<TextBlock, int>(nameof(MaxLines), 0, UiInvalidation.Measure);
        const string Ellipsis = "\u2026";

        InlineCollection _inlines;
        readonly List<InlinePiece> _pieces = new List<InlinePiece>();
        readonly List<VisualElement> _inlineChildren = new List<VisualElement>();
        float _inlineLayoutWidth = -1f;
        Vector2 _inlineSize;

        struct InlineStyle
        {
            public string Family;
            public float Size;
            public Color Color;
            public bool ColorSet;
            public FontWeight Weight;
            public FontStyle Style;
            // The decorations in effect: the block's, then each enclosing inline's added.
            public List<TextDecoration> Decorations;
            public BackgroundBrush Background;
            public BaselineAlignment? Baseline;
        }

        sealed class InlinePiece
        {
            public string Text;
            public VisualElement Element;
            public bool Break;
            public InlineStyle Style;
            public RectangleF Rect;
        }

        string _wrappedText;
        string _wrappedSource;
        string _wrappedFont;
        int _wrappedMaxLines;
        int _trimmedMaxLines;
        float _wrappedScale = -1f;
        float _wrappedWidth = -1f;
        float _measureWrapWidth = -1f;
        float _measuredTextWidth = -1f;
        string _trimmedText;
        string _trimmedSource;
        string _trimmedFont;
        float _trimmedScale = -1f;
        float _trimmedWidth = -1f;
        TextTrimming _trimmedMode;

        public string Text
        {
            get { return GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        internal Func<string> TextProvider { get; set; }
        internal Func<Color> ColorProvider { get; set; }

        public float FontSize
        {
            get { return GetValue(FontSizeProperty); }
            set { SetValue(FontSizeProperty, value); }
        }

        public string FontFamily
        {
            get { return GetValue(FontFamilyProperty) ?? "White"; }
            set { SetValue(FontFamilyProperty, string.IsNullOrWhiteSpace(value) ? "White" : value); }
        }

        public Color Foreground
        {
            get { return GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        /// <summary>Horizontal text alignment using the same primitive as layout.</summary>
        public HorizontalAlignment TextAlignment
        {
            get { return GetValue(TextAlignmentProperty); }
            set { SetValue(TextAlignmentProperty, value); }
        }

        /// <summary>Vertical text alignment using the same primitive as layout.</summary>
        // The alignments the text is drawn with (a Label's content alignments may replace them).
        internal virtual HorizontalAlignment DrawnTextAlignment => TextAlignment;
        internal virtual VerticalAlignment DrawnVerticalAlignment => VerticalTextAlignment;

        internal VerticalAlignment VerticalTextAlignment
        {
            get { return GetValue(VerticalTextAlignmentProperty); }
            set { SetValue(VerticalTextAlignmentProperty, value); }
        }

        public TextWrapping TextWrapping
        {
            get { return GetValue(TextWrappingProperty); }
            set { SetValue(TextWrappingProperty, value); }
        }

        public TextTrimming TextTrimming
        {
            get { return GetValue(TextTrimmingProperty); }
            set { SetValue(TextTrimmingProperty, value); }
        }

        public FontWeight FontWeight
        {
            get { return GetValue(FontWeightProperty); }
            set { SetValue(FontWeightProperty, value); }
        }

        public FontStyle FontStyle
        {
            get { return GetValue(FontStyleProperty); }
            set { SetValue(FontStyleProperty, value); }
        }

        /// <summary>Lines drawn under or through the text (TextDecorations.Underline, TextDecorations.Strikethrough).</summary>
        public TextDecorationCollection TextDecorations
        {
            get { return GetValue(TextDecorationsProperty); }
            set { SetValue(TextDecorationsProperty, value); }
        }

        /// <summary>The brush filling the text block's bounds behind the text.</summary>
        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        /// <summary>Space between the bounds and the text: left, top, right, bottom.</summary>
        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        /// <summary>The height of each line, in layout units; NaN (the default) uses the font's own line height.</summary>
        public float LineHeight
        {
            get { return GetValue(LineHeightProperty); }
            set { SetValue(LineHeightProperty, value); }
        }

        /// <summary>Extra space between lines, in layout units (0 by default).</summary>
        public float LineSpacing
        {
            get { return GetValue(LineSpacingProperty); }
            set { SetValue(LineSpacingProperty, value); }
        }

        /// <summary>
        /// The most lines shown (0, the default, for no limit); with <see cref="TextTrimming"/>, the last line shown ends
        /// with an ellipsis when text was cut.
        /// </summary>
        public int MaxLines
        {
            get { return GetValue(MaxLinesProperty); }
            set { SetValue(MaxLinesProperty, value); }
        }

        // The font text is measured and drawn with: the family's variant for FontWeight and FontStyle.
        string RenderFont => FontResolver.Resolve(FontFamily, FontWeight, FontStyle);

        // The room around the text: Padding (a Label adds its border).
        internal virtual Vector4 TextInset => Padding;

        // Whether DrawSelf fills Background (a Label with a border draws it with the border instead).
        internal virtual bool DrawsTextBackground => true;

        RectangleF ContentBounds
        {
            get
            {
                Vector4 padding = TextInset;
                RectangleF bounds = Bounds;
                return new RectangleF(bounds.X + padding.X, bounds.Y + padding.Y,
                    Math.Max(0f, bounds.Width - padding.X - padding.Z), Math.Max(0f, bounds.Height - padding.Y - padding.W));
            }
        }

        // Plain text is drawn one sprite per line when lines need placing themselves (a line height, spacing, decorations).
        bool UsesLineLayout
        {
            get
            {
                TextDecorationCollection decorations = TextDecorations;
                return !float.IsNaN(LineHeight) || LineSpacing != 0f || decorations != null && decorations.Count > 0;
            }
        }

        /// <summary>TextBlock.Inlines: styled runs laid out as one wrapping text flow, replacing Text.</summary>
        public InlineCollection Inlines
        {
            get { return _inlines ?? (_inlines = new InlineCollection()); }
            set
            {
                _inlines = value;
                InvalidateInlines();
            }
        }

        /// <summary>Re-reads <see cref="Inlines"/> after it was changed in place.</summary>
        public void InvalidateInlines()
        {
            _inlineLayoutWidth = -1f;
            Invalidate(UiInvalidation.Measure);
        }

        bool HasInlines => _inlines != null && _inlines.Count > 0;

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            Vector4 padding = TextInset;
            float paddingWidth = padding.X + padding.Z;
            float paddingHeight = padding.Y + padding.W;
            var inner = new Vector2(Math.Max(0f, availableSize.X - paddingWidth), Math.Max(0f, availableSize.Y - paddingHeight));
            Vector2 content;
            if (HasInlines)
                content = MeasureInlines(inner);
            else
            {
                string text = TextProvider != null ? TextProvider() : Text;
                if (string.IsNullOrEmpty(text))
                    content = Vector2.Zero;
                else
                {
                    text = GetDisplayText(text, inner.X);
                    Vector2 measured = MeasureBlock(text);
                    content = new Vector2(
                        Math.Min(inner.X, Math.Max(0f, measured.X)),
                        Math.Min(inner.Y, Math.Max(0f, measured.Y)));
                    _measureWrapWidth = inner.X;
                    _measuredTextWidth = content.X;
                }
            }
            if (content == Vector2.Zero && paddingWidth == 0f && paddingHeight == 0f)
                return Vector2.Zero;
            return new Vector2(Math.Min(availableSize.X, content.X + paddingWidth), Math.Min(availableSize.Y, content.Y + paddingHeight));
        }

        // The size of display text: one measurement of the whole text, or line by line with LineHeight/LineSpacing.
        Vector2 MeasureBlock(string text)
        {
            if (TextMetrics == null)
                return Vector2.Zero;
            string font = RenderFont;
            if (!UsesLineLayout)
                return TextMetrics.Measure(font, text, FontSize);
            string[] lines = text.Split('\n');
            float width = 0f;
            for (int i = 0; i < lines.Length; i++)
                width = Math.Max(width, TextMetrics.Measure(font, lines[i], FontSize).X);
            return new Vector2(width, lines.Length * LineAdvance(font) - LineGap());
        }

        float FontLineHeight(string font)
        {
            return TextMetrics == null ? 0f : TextMetrics.Measure(font, "X", FontSize).Y;
        }

        // The distance from one line's top to the next one's.
        float LineAdvance(string font)
        {
            float lineHeight = LineHeight;
            return (float.IsNaN(lineHeight) || lineHeight <= 0f ? FontLineHeight(font) : lineHeight) + LineSpacing;
        }

        // The spacing after the last line, which takes no room.
        float LineGap()
        {
            return LineSpacing;
        }

        protected override void DrawSelf(RenderContext context)
        {
            BackgroundBrush background = Background;
            if (background != null && DrawsTextBackground)
                context.Fill(Bounds, background);
            if (HasInlines)
            {
                DrawInlines(context);
                return;
            }
            string text = TextProvider != null ? TextProvider() : Text;
            text = GetDisplayText(text, DrawWrapWidth());
            HorizontalAlignment horizontal = NormalizeHorizontal(DrawnTextAlignment);
            VerticalAlignment vertical = NormalizeVertical(DrawnVerticalAlignment);
            Color color = ColorProvider?.Invoke() ?? Foreground;
            if (UsesLineLayout && !string.IsNullOrEmpty(text))
            {
                DrawLines(context, text, horizontal, vertical, color);
                return;
            }
            Vector2 position = ResolveTextPosition(horizontal, vertical);
            context.Text(
                RenderFont,
                text,
                position,
                FontSize,
                color,
                horizontal,
                vertical,
                TextOptions.GetDropShadow(this));
        }

        // Draws each line at its own place (LineHeight, LineSpacing), with its decorations.
        void DrawLines(RenderContext context, string text, HorizontalAlignment horizontal, VerticalAlignment vertical, Color color)
        {
            string font = RenderFont;
            string[] lines = text.Split('\n');
            float advance = LineAdvance(font);
            float fontLine = FontLineHeight(font);
            float slot = advance - LineSpacing;
            float blockHeight = lines.Length * advance - LineGap();
            RectangleF content = ContentBounds;
            float top = vertical == VerticalAlignment.Center
                ? content.Center.Y - blockHeight * .5f
                : vertical == VerticalAlignment.Bottom ? content.Bottom - blockHeight : content.Y;
            float anchor = horizontal == HorizontalAlignment.Center
                ? content.Center.X
                : horizontal == HorizontalAlignment.Right ? content.Right : content.X;
            bool shadow = TextOptions.GetDropShadow(this);
            TextDecorationCollection decorations = TextDecorations;
            bool decorated = decorations != null && decorations.Count > 0;
            float thickness = Math.Max(1f, FontSize * 2f);
            for (int i = 0; i < lines.Length; i++)
            {
                float lineTop = top + i * advance + (slot - fontLine) * .5f;
                context.Text(font, lines[i], new Vector2(anchor, lineTop), FontSize, color, horizontal, VerticalAlignment.Top, shadow);
                if (!decorated || TextMetrics == null || lines[i].Length == 0)
                    continue;
                float width = TextMetrics.Measure(font, lines[i].TrimEnd(), FontSize).X;
                float left = horizontal == HorizontalAlignment.Center
                    ? anchor - width * .5f
                    : horizontal == HorizontalAlignment.Right ? anchor - width : anchor;
                foreach (TextDecoration decoration in decorations)
                    if (decoration != null)
                        decoration.Draw(context, left, width, lineTop, fontLine, thickness, color);
            }
        }

        // Wrapped text arranged at its own measured width (a tooltip, a left-aligned block) keeps the lines it was
        // measured with: wrapping again at that width can break one line more by a rounding of the widest line, and
        // the extra line, centred, spills over the padding.
        float DrawWrapWidth()
        {
            float width = ContentBounds.Width;
            if (TextWrapping == TextWrapping.Wrap && _measuredTextWidth >= 0f && width < _measureWrapWidth &&
                width >= _measuredTextWidth - 1f)
                return _measureWrapWidth;
            return width;
        }

        string GetDisplayText(string text, float width)
        {
            text = text ?? string.Empty;
            if (TextWrapping != TextWrapping.Wrap)
                return GetTrimmedText(text, width);
            if (TextMetrics == null ||
                float.IsPositiveInfinity(width) || width >= float.MaxValue * 0.5f)
                return LimitLines(text, width);
            width = Math.Max(1f, width);
            string font = RenderFont;
            int maxLines = MaxLines;
            if (string.Equals(_wrappedSource, text, StringComparison.Ordinal) &&
                string.Equals(_wrappedFont, font, StringComparison.Ordinal) &&
                _wrappedMaxLines == maxLines &&
                Math.Abs(_wrappedScale - FontSize) < 0.0001f &&
                Math.Abs(_wrappedWidth - width) < 0.5f)
                return _wrappedText ?? string.Empty;

            _wrappedSource = text;
            _wrappedFont = font;
            _wrappedMaxLines = maxLines;
            _wrappedScale = FontSize;
            _wrappedWidth = width;
            _wrappedText = LimitLines(Wrap(text, width), width);
            return _wrappedText;
        }

        string GetTrimmedText(string text, float width)
        {
            TextTrimming trimming = TextTrimming;
            if (trimming == TextTrimming.None || TextMetrics == null || text.Length == 0 ||
                float.IsPositiveInfinity(width) || width >= float.MaxValue * 0.5f)
                return LimitLines(text, width);
            width = Math.Max(0f, width);
            string font = RenderFont;
            int maxLines = MaxLines;
            if (string.Equals(_trimmedSource, text, StringComparison.Ordinal) &&
                string.Equals(_trimmedFont, font, StringComparison.Ordinal) &&
                _trimmedMaxLines == maxLines &&
                _trimmedMode == trimming &&
                Math.Abs(_trimmedScale - FontSize) < 0.0001f &&
                Math.Abs(_trimmedWidth - width) < 0.5f)
                return _trimmedText ?? string.Empty;

            _trimmedSource = text;
            _trimmedFont = font;
            _trimmedMaxLines = maxLines;
            _trimmedMode = trimming;
            _trimmedScale = FontSize;
            _trimmedWidth = width;
            _trimmedText = LimitLines(Trim(text, width, trimming), width);
            return _trimmedText;
        }

        // Keeps the first MaxLines lines; with trimming on, the last one kept ends with an ellipsis.
        string LimitLines(string text, float width)
        {
            int maxLines = MaxLines;
            if (maxLines <= 0 || string.IsNullOrEmpty(text))
                return text;
            string[] lines = text.Split('\n');
            if (lines.Length <= maxLines)
                return text;
            string last = lines[maxLines - 1];
            if (TextTrimming != TextTrimming.None && TextMetrics != null && !float.IsPositiveInfinity(width))
            {
                string cut = Trim(last + " " + lines[maxLines], Math.Max(0f, width), TextTrimming);
                last = cut.EndsWith(Ellipsis, StringComparison.Ordinal) ? cut : last.TrimEnd() + Ellipsis;
            }
            lines[maxLines - 1] = last;
            return string.Join("\n", lines, 0, maxLines);
        }

        const float FitTolerance = 0.05f;

        string Trim(string value, float maximumWidth, TextTrimming trimming)
        {
            if (MeasureWidth(value) <= maximumWidth + FitTolerance)
                return value;
            if (MeasureWidth(Ellipsis) > maximumWidth)
                return string.Empty;

            int low = 0;
            int high = value.Length - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (MeasureWidth(value.Substring(0, middle) + Ellipsis) <= maximumWidth) low = middle;
                else high = middle - 1;
            }

            if (trimming == TextTrimming.PrefixCharacterEllipsis)
                return TrimWithSuffix(value, low, maximumWidth);

            if (trimming == TextTrimming.WordEllipsis)
            {
                int boundary = FindWordBoundary(value, low);
                if (boundary < low && boundary > 0)
                    low = boundary;
            }
            return value.Substring(0, low).TrimEnd() + Ellipsis;
        }

        const int EllipsisPrefixLength = 8;

        // Same layout as Avalonia's TextLeadingPrefixCharacterEllipsis: the prefix is capped at 8 characters and the
        // remaining width is filled from the end; when 8 characters or fewer fit, only the prefix is kept.
        string TrimWithSuffix(string value, int fitting, float maximumWidth)
        {
            if (fitting <= EllipsisPrefixLength)
                return value.Substring(0, fitting) + Ellipsis;

            string prefix = value.Substring(0, EllipsisPrefixLength) + Ellipsis;
            int low = 0;
            int high = value.Length - EllipsisPrefixLength - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (MeasureWidth(prefix + value.Substring(value.Length - middle)) <= maximumWidth) low = middle;
                else high = middle - 1;
            }
            return prefix + value.Substring(value.Length - low);
        }

        string Wrap(string value, float maximumWidth)
        {
            string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] paragraphs = normalized.Split('\n');
            var lines = new List<string>();
            for (int paragraphIndex = 0; paragraphIndex < paragraphs.Length; paragraphIndex++)
            {
                string remaining = paragraphs[paragraphIndex];
                if (remaining.Length == 0)
                {
                    lines.Add(string.Empty);
                    continue;
                }
                while (remaining.Length > 0)
                {
                    if (MeasureWidth(remaining) <= maximumWidth + WrapTolerance)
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
                if (MeasureWidth(value.Substring(0, middle)) <= maximumWidth + WrapTolerance) low = middle;
                else high = middle - 1;
            }
            return Math.Max(1, low);
        }

        static int FindWordBoundary(string value, int fit)
        {
            int maximum = Math.Min(value.Length, Math.Max(1, fit));
            for (int i = maximum; i > 0; i--)
                if (char.IsWhiteSpace(value[i - 1])) return i;
            return maximum;
        }

        float MeasureWidth(string value)
        {
            return TextMetrics.Measure(RenderFont, value, FontSize).X;
        }

        Vector2 ResolveTextPosition(
            HorizontalAlignment horizontalAlignment,
            VerticalAlignment verticalAlignment)
        {
            RectangleF content = ContentBounds;
            float x = content.X;
            float y = content.Y;

            switch (horizontalAlignment)
            {
                case HorizontalAlignment.Center:
                    x = content.Center.X;
                    break;
                case HorizontalAlignment.Right:
                    x = content.Right;
                    break;
            }

            switch (verticalAlignment)
            {
                case VerticalAlignment.Center:
                    y = content.Center.Y;
                    break;
                case VerticalAlignment.Bottom:
                    y = content.Bottom;
                    break;
            }

            return new Vector2(x, y);
        }

        // Arranging at the measured width round-trips it through padding and margins, which can lose a float ULP; a line
        // that fit when measured must still fit then, or it wraps into a line the measured height has no room for.
        const float WrapTolerance = .01f;

        Vector2 MeasureInlines(Vector2 availableSize)
        {
            float width = TextWrapping == TextWrapping.Wrap ? availableSize.X : float.PositiveInfinity;
            BuildPieces();
            for (int i = 0; i < _inlineChildren.Count; i++)
                _inlineChildren[i].Measure(new Vector2(width, float.PositiveInfinity));
            LayoutPieces(width);
            return new Vector2(Math.Min(availableSize.X, _inlineSize.X), Math.Min(availableSize.Y, _inlineSize.Y));
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            if (!HasInlines)
            {
                base.ArrangeChildren(bounds);
                return;
            }
            bounds = ContentBounds;
            if (Math.Abs(_inlineLayoutWidth - bounds.Width) > 0.5f)
                LayoutPieces(TextWrapping == TextWrapping.Wrap ? bounds.Width : float.PositiveInfinity);
            for (int i = 0; i < _pieces.Count; i++)
            {
                InlinePiece piece = _pieces[i];
                if (piece.Element != null)
                    piece.Element.Arrange(Offset(piece.Rect, bounds.Position));
            }
        }

        void DrawInlines(RenderContext context)
        {
            bool shadow = TextOptions.GetDropShadow(this);
            Color foreground = ColorProvider?.Invoke() ?? Foreground;
            for (int i = 0; i < _pieces.Count; i++)
            {
                InlinePiece piece = _pieces[i];
                if (piece.Text == null)
                    continue;
                RectangleF rect = Offset(piece.Rect, ContentBounds.Position);
                Color color = piece.Style.ColorSet ? piece.Style.Color : foreground;
                if (piece.Style.Background != null)
                    context.Fill(rect, piece.Style.Background);
                context.Text(piece.Style.Family, piece.Text, rect.Position, piece.Style.Size, color,
                    HorizontalAlignment.Left, VerticalAlignment.Top, shadow);
                float thickness = Math.Max(1f, piece.Style.Size * 2f);
                float width = TextMetrics == null ? rect.Width : TextMetrics.Measure(piece.Style.Family, piece.Text.TrimEnd(), piece.Style.Size).X;
                if (piece.Style.Decorations != null)
                    foreach (TextDecoration decoration in piece.Style.Decorations)
                        if (decoration != null && (context.ShowAccessKeys || !ReferenceEquals(decoration, AccessKey.Line)))
                            decoration.Draw(context, rect.X, width, rect.Y, rect.Height, thickness, color);
            }
        }

        static RectangleF Offset(RectangleF rect, Vector2 origin)
        {
            return new RectangleF(rect.Position + origin, rect.Size);
        }

        void BuildPieces()
        {
            _pieces.Clear();
            var children = new List<VisualElement>();
            var root = new InlineStyle
            {
                Family = FontFamily,
                Size = FontSize,
                Color = Foreground,
                Weight = FontWeight,
                Style = FontStyle
            };
            TextDecorationCollection decorations = TextDecorations;
            if (decorations != null && decorations.Count > 0)
                root.Decorations = new List<TextDecoration>(decorations);
            Collect(_inlines, root, children, this);
            for (int i = _inlineChildren.Count - 1; i >= 0; i--)
                if (!children.Contains(_inlineChildren[i]))
                    RemoveChild(_inlineChildren[i]);
            for (int i = 0; i < children.Count; i++)
                if (!ReferenceEquals(children[i].Parent, this))
                    AddChild(children[i]);
            _inlineChildren.Clear();
            _inlineChildren.AddRange(children);
            _inlineLayoutWidth = -1f;
        }

        void Collect(IList<Inline> inlines, InlineStyle parent, List<VisualElement> children, object owner)
        {
            if (inlines == null)
                return;
            for (int i = 0; i < inlines.Count; i++)
            {
                Inline inline = inlines[i];
                if (inline == null)
                    continue;
                inline.Parent = owner;
                InlineStyle style = Apply(parent, inline);
                if (inline is LineBreak)
                {
                    _pieces.Add(new InlinePiece { Break = true, Style = style });
                    continue;
                }
                var container = inline as InlineUIContainer;
                if (container != null)
                {
                    if (container.Child != null)
                    {
                        children.Add(container.Child);
                        _pieces.Add(new InlinePiece { Element = container.Child, Style = style });
                    }
                    continue;
                }
                var span = inline as Span;
                if (span != null)
                {
                    Collect(span.Inlines, style, children, span);
                    continue;
                }
                var run = inline as Run;
                if (run != null && !string.IsNullOrEmpty(run.Text))
                    AddWords(run.Text, style);
            }
        }

        void AddWords(string text, InlineStyle style)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int start = 0;
            for (int i = 0; i <= normalized.Length; i++)
            {
                bool end = i == normalized.Length;
                char c = end ? '\0' : normalized[i];
                if (!end && c != ' ' && c != '\n')
                    continue;
                int length = end ? i - start : i - start + (c == ' ' ? 1 : 0);
                if (length > 0)
                    _pieces.Add(new InlinePiece { Text = normalized.Substring(start, length), Style = style });
                if (c == '\n')
                    _pieces.Add(new InlinePiece { Break = true, Style = style });
                start = i + 1;
            }
        }

        static InlineStyle Apply(InlineStyle parent, Inline inline)
        {
            InlineStyle style = parent;
            if (!string.IsNullOrWhiteSpace(inline.FontFamily))
                style.Family = inline.FontFamily;
            if (inline.FontSize.HasValue)
                style.Size = inline.FontSize.Value;
            if (inline.Foreground.HasValue)
            {
                style.Color = inline.Foreground.Value;
                style.ColorSet = true;
            }
            if (inline.FontWeight.HasValue)
                style.Weight = inline.FontWeight.Value;
            if (inline.FontStyle.HasValue)
                style.Style = inline.FontStyle.Value;
            if (inline.Background != null)
                style.Background = inline.Background;
            if (inline.BaselineAlignment.HasValue)
                style.Baseline = inline.BaselineAlignment;
            if (inline.TextDecorations != null && inline.TextDecorations.Count > 0)
            {
                var combined = style.Decorations == null ? new List<TextDecoration>() : new List<TextDecoration>(style.Decorations);
                foreach (TextDecoration decoration in inline.TextDecorations)
                    if (!combined.Exists(d => d.Location == decoration.Location))
                        combined.Add(decoration);
                style.Decorations = combined;
            }
            return style;
        }

        Vector2 MeasurePiece(InlinePiece piece)
        {
            if (piece.Element != null)
                return piece.Element.DesiredSize;
            if (piece.Break)
                return new Vector2(0f, MeasureText(piece.Style, "X").Y);
            return MeasureText(piece.Style, piece.Text);
        }

        Vector2 MeasureText(InlineStyle style, string text)
        {
            if (TextMetrics == null)
                return Vector2.Zero;
            return TextMetrics.Measure(FontResolver.Resolve(style.Family, style.Weight, style.Style), text, style.Size);
        }

        void LayoutPieces(float maximumWidth)
        {
            _inlineLayoutWidth = maximumWidth;
            float x = 0f;
            float y = 0f;
            float lineHeight = 0f;
            float widest = 0f;
            int lineStart = 0;
            for (int i = 0; i < _pieces.Count; i++)
            {
                InlinePiece piece = _pieces[i];
                piece.Style.Family = FontResolver.Resolve(piece.Style.Family, piece.Style.Weight, piece.Style.Style);
                piece.Style.Weight = FontWeight.Normal;
                piece.Style.Style = FontStyle.Normal;
                Vector2 size = MeasurePiece(piece);
                if (piece.Break)
                {
                    lineHeight = Math.Max(lineHeight, size.Y);
                    FinishLine(lineStart, i, x, lineHeight, maximumWidth);
                    widest = Math.Max(widest, x);
                    y += lineHeight;
                    x = 0f;
                    lineHeight = 0f;
                    lineStart = i + 1;
                    piece.Rect = new RectangleF(0f, y, 0f, 0f);
                    continue;
                }
                float visibleWidth = piece.Text == null ? size.X : MeasureText(piece.Style, piece.Text.TrimEnd()).X;
                if (x > 0f && x + visibleWidth > maximumWidth + WrapTolerance)
                {
                    FinishLine(lineStart, i, x, lineHeight, maximumWidth);
                    widest = Math.Max(widest, x);
                    y += lineHeight;
                    x = 0f;
                    lineHeight = 0f;
                    lineStart = i;
                }
                piece.Rect = new RectangleF(x, y, size.X, size.Y);
                x += size.X;
                lineHeight = Math.Max(lineHeight, size.Y);
            }
            FinishLine(lineStart, _pieces.Count, x, lineHeight, maximumWidth);
            widest = Math.Max(widest, x);
            _inlineSize = new Vector2(widest, y + lineHeight);
        }

        void FinishLine(int start, int end, float lineWidth, float lineHeight, float maximumWidth)
        {
            float shift = 0f;
            HorizontalAlignment alignment = NormalizeHorizontal(DrawnTextAlignment);
            if (!float.IsPositiveInfinity(maximumWidth) && alignment != HorizontalAlignment.Left)
                shift = alignment == HorizontalAlignment.Center
                    ? (maximumWidth - lineWidth) * .5f
                    : maximumWidth - lineWidth;
            for (int i = start; i < end; i++)
            {
                InlinePiece piece = _pieces[i];
                RectangleF rect = piece.Rect;
                rect.X += Math.Max(0f, shift);
                rect.Y += LineOffset(piece.Style.Baseline, lineHeight, rect.Height);
                piece.Rect = rect;
            }
        }

        // Where a piece rect.Height tall sits in a line lineHeight tall. Glyph boxes share their proportions, so the
        // baseline lines up with the bottom; superscript sits at the top, subscript a fifth of its height below the
        // baseline.
        static float LineOffset(BaselineAlignment? alignment, float lineHeight, float height)
        {
            if (!alignment.HasValue)
                return (lineHeight - height) * .5f;
            switch (alignment.Value)
            {
                case BaselineAlignment.Top:
                case BaselineAlignment.TextTop:
                case BaselineAlignment.Superscript:
                    return 0f;
                case BaselineAlignment.Center:
                    return (lineHeight - height) * .5f;
                case BaselineAlignment.Subscript:
                    return lineHeight - height + height * .2f;
                default:
                    return lineHeight - height;
            }
        }

        static HorizontalAlignment NormalizeHorizontal(HorizontalAlignment alignment)
        {
            return alignment == HorizontalAlignment.Stretch
                ? HorizontalAlignment.Left
                : alignment;
        }

        static VerticalAlignment NormalizeVertical(VerticalAlignment alignment)
        {
            return alignment == VerticalAlignment.Stretch
                ? VerticalAlignment.Top
                : alignment;
        }
    }
}
