using System;
using System.Collections.Generic;
using Acrux.Controls.Chrome;
using Acrux.Core;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    public sealed class TextPresenter : VisualElement
    {
        const string Font = "White";

        public string Text { get; set; } = string.Empty;
        public float Scale { get; set; } = 0.72f;
        public Color Color { get; set; } = Color.White;
        public bool ShowCaret { get; set; }
        public int CaretIndex { get; set; }
        public float CaretWidth { get; set; } = 1f;
        /// <summary>Where the text sits when it is narrower than <see cref="AlignmentWidth"/>.</summary>
        public HorizontalAlignment TextAlignment { get; set; } = HorizontalAlignment.Left;
        /// <summary>The width the text is aligned in (the box's viewport); 0 leaves it at the left.</summary>
        public float AlignmentWidth { get; set; }

        /// <summary>TextPresenter.SelectionStart: one end of the highlighted range (either order).</summary>
        public int SelectionStart { get; set; }
        /// <summary>TextPresenter.SelectionEnd: the other end of the highlighted range.</summary>
        public int SelectionEnd { get; set; }
        /// <summary>The color behind selected text.</summary>
        public Color SelectionBrush { get; set; } = new Color(0, 120, 215, 160);
        /// <summary>The color of selected text; transparent (the default) keeps the text's own color.</summary>
        public Color SelectionForegroundBrush { get; set; } = Color.Transparent;
        /// <summary>The caret's color; transparent (the default) uses the text's color.</summary>
        public Color CaretBrush { get; set; } = Color.Transparent;
        /// <summary>TextPresenter.Background: filled behind the text; null (the default) draws nothing.</summary>
        public BackgroundBrush Background { get; set; }
        /// <summary>TextPresenter.CaretBlinkInterval: the owning TextBox's, which it keeps here (the TextBox blinks the
        /// caret).</summary>
        public TimeSpan CaretBlinkInterval { get; set; } = TimeSpan.FromMilliseconds(500);
        /// <summary>TextPresenter.ShowSelectionHighlight: whether the selection is drawn.</summary>
        public bool ShowSelectionHighlight { get; set; } = true;

        /// <summary>TextPresenter.TextWrapping: Wrap breaks lines at words to fit <see cref="AlignmentWidth"/>.</summary>
        public TextWrapping TextWrapping { get; set; }
        /// <summary>TextPresenter.LineHeight: the distance between lines (layout units); NaN uses the font's.</summary>
        public float LineHeight { get; set; } = float.NaN;
        // A multi-line box: its lines start at the top. A single-line box centers its one line.
        internal bool IsMultiline { get; set; }
        // The box's VerticalContentAlignment: where the lines sit when they take less height than the presenter
        // (Stretch: a single line centered, several from the top).
        internal VerticalAlignment VerticalContentAlignment { get; set; } = VerticalAlignment.Stretch;

        // Shows an up-chevron beside the caret while a host-side caps lock is on.
        internal bool ShowCapsLock { get; set; }

        // One laid-out line: Length characters from Start, without the line break; Next is where the next line starts.
        internal struct Line
        {
            public int Start;
            public int Length;
            public int Next;
            public float Width;
        }

        readonly List<Line> _lines = new List<Line>();
        string _laidText;
        float _laidScale, _laidWidth;
        TextWrapping _laidWrapping;
        ITextMetrics _laidMetrics;

        // The lines of the text: split at line breaks (\n, \r\n or \r), and with Wrap, at words to fit the width.
        internal List<Line> Lines()
        {
            string text = Text ?? string.Empty;
            float width = TextWrapping == TextWrapping.Wrap && AlignmentWidth > 0f ? AlignmentWidth : float.PositiveInfinity;
            if (ReferenceEquals(_laidText, text) && _laidScale == Scale && _laidWidth == width &&
                _laidWrapping == TextWrapping && ReferenceEquals(_laidMetrics, TextMetrics))
                return _lines;
            _laidText = text;
            _laidScale = Scale;
            _laidWidth = width;
            _laidWrapping = TextWrapping;
            _laidMetrics = TextMetrics;
            _lines.Clear();
            int position = 0;
            while (true)
            {
                int end = position;
                while (end < text.Length && text[end] != '\n' && text[end] != '\r')
                    end++;
                int next = end >= text.Length ? -1 : end + (text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1);
                AddParagraph(text, position, end, next < 0 ? end : next, width);
                if (next < 0)
                    break;
                position = next;
            }
            return _lines;
        }

        void AddParagraph(string text, int start, int end, int next, float width)
        {
            while (true)
            {
                float full = TextWidth(text, start, end - start);
                if (full <= width || end - start <= 1)
                {
                    _lines.Add(new Line { Start = start, Length = end - start, Next = next, Width = full });
                    return;
                }
                // The most characters that fit (at least one), then back to the last space among them.
                int low = start + 1, high = end;
                while (low < high)
                {
                    int mid = (low + high + 1) / 2;
                    if (TextWidth(text, start, mid - start) <= width)
                        low = mid;
                    else
                        high = mid - 1;
                }
                int cut = low;
                for (int i = low; i > start; i--)
                    if (text[i - 1] == ' ' || text[i - 1] == '\t')
                    {
                        cut = i;
                        break;
                    }
                // A space at the break stays on its line (as Avalonia), so the caret can sit after it.
                while (cut < end && text[cut] == ' ' && TextWidth(text, start, cut + 1 - start) <= width)
                    cut++;
                _lines.Add(new Line { Start = start, Length = cut - start, Next = cut, Width = TextWidth(text, start, cut - start) });
                start = cut;
            }
        }

        float TextWidth(string text, int start, int length)
        {
            return length <= 0 ? 0f : MeasureText(text.Substring(start, length)).X;
        }

        /// <summary>The distance between lines: <see cref="LineHeight"/>, or the font's line height.</summary>
        internal float ActualLineHeight
        {
            get
            {
                float measured = Math.Max(1f, MeasureText("M").Y);
                return float.IsNaN(LineHeight) || LineHeight <= 0f ? measured : LineHeight;
            }
        }

        /// <summary>How many lines the text takes (wrapped to <see cref="AlignmentWidth"/> with Wrap).</summary>
        internal int LineCount => Lines().Count;

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            List<Line> lines = Lines();
            float widest = 0f;
            for (int i = 0; i < lines.Count; i++)
                widest = Math.Max(widest, lines[i].Width);
            float width = Math.Max(1f, ContentWidth(widest));
            // Aligned text fills the viewport, so it can sit at its center or right; longer text scrolls as before.
            if ((TextAlignment != HorizontalAlignment.Left || TextWrapping == TextWrapping.Wrap) && AlignmentWidth > width)
                width = AlignmentWidth;
            float height = lines.Count <= 1 ? Math.Max(1f, MeasureText(Text ?? string.Empty).Y) : 0f;
            if (lines.Count > 1 || IsMultiline)
                height = Math.Max(height, lines.Count * ActualLineHeight);
            return new Vector2(
                Math.Min(availableSize.X, width),
                Math.Min(availableSize.Y, height));
        }

        // The vertical center of a line, relative to the presenter's top.
        float LineCenter(int line, int count)
        {
            VerticalAlignment alignment = VerticalContentAlignment;
            if (alignment == VerticalAlignment.Stretch)
            {
                if (count <= 1 && !IsMultiline)
                    return Bounds.Height * 0.5f;
                alignment = VerticalAlignment.Top;
            }
            float free = Math.Max(0f, Bounds.Height - count * ActualLineHeight);
            float top = alignment == VerticalAlignment.Bottom ? free : alignment == VerticalAlignment.Center ? free * 0.5f : 0f;
            return top + (line + 0.5f) * ActualLineHeight;
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (Background != null)
                context.Fill(Bounds, Background);
            string text = Text ?? string.Empty;
            List<Line> lines = Lines();
            int selectionStart = Math.Max(0, Math.Min(Math.Min(SelectionStart, SelectionEnd), text.Length));
            int selectionEnd = Math.Max(0, Math.Min(Math.Max(SelectionStart, SelectionEnd), text.Length));
            bool selected = ShowSelectionHighlight && selectionEnd > selectionStart;
            float selectionHeight = CaretHeight();
            for (int i = 0; i < lines.Count; i++)
            {
                Line line = lines[i];
                float lead = LeadOffset(line);
                float y = Bounds.Y + LineCenter(i, lines.Count);
                int from = Math.Max(selectionStart, line.Start);
                int to = Math.Min(selectionEnd, line.Start + line.Length);
                bool lineSelected = selected && (from < to || selectionEnd > line.Start + line.Length && selectionStart <= line.Start + line.Length && line.Next > line.Start + line.Length);
                if (lineSelected)
                {
                    float left = Bounds.X + lead + TextWidth(text, line.Start, from - line.Start);
                    float right = Bounds.X + lead + TextWidth(text, line.Start, Math.Max(from, to) - line.Start);
                    // A selected line break shows as a space's width.
                    if (selectionEnd > line.Start + line.Length && line.Next > line.Start + line.Length)
                        right += MeasureText(" ").X;
                    context.Fill(new RectangleF(left, y - selectionHeight * 0.5f, Math.Max(1f, right - left), selectionHeight),
                        SelectionBrush);
                }
                if (line.Length > 0)
                {
                    context.Text(
                        text.Substring(line.Start, line.Length),
                        new Vector2(Bounds.X + lead, y),
                        Scale,
                        Color,
                        HorizontalAlignment.Left,
                        VerticalAlignment.Center,
                        TextOptions.GetDropShadow(this));
                    // Selected text in its own color: drawn again over the same glyphs.
                    if (selected && from < to && SelectionForegroundBrush.A > 0)
                    {
                        float left = Bounds.X + lead + TextWidth(text, line.Start, from - line.Start);
                        context.Text(text.Substring(from, to - from), new Vector2(left, y),
                            Scale, SelectionForegroundBrush, HorizontalAlignment.Left, VerticalAlignment.Center, false);
                    }
                }
            }

            if (!ShowCaret)
                return;

            RectangleF caretBounds = GetCaretBounds();
            float x = Bounds.X + caretBounds.X;
            float caretHeight = caretBounds.Height;
            float top = Bounds.Y + caretBounds.Y;
            Color caret = CaretBrush.A > 0 ? CaretBrush : Color;
            context.Fill(new RectangleF(x, top, Math.Max(1f, CaretWidth), caretHeight), caret);
            float height = caretHeight;
            TextureSource chevron;
            if (ShowCapsLock && CaptionGlyphs.TryGet(context, CaptionGlyph.Maximize, false, out chevron))
            {
                float side = height * .9f;
                context.DrawTexture(chevron, new RectangleF(x - side * .2f, top + height * .25f - side * .5f, side, side), caret);
            }
        }

        float CaretHeight()
        {
            return Math.Max(4f, MeasureText("M").Y * 0.82f);
        }

        // The text, its caret and the caps lock chevron, unaligned.
        float ContentWidth(float textWidth)
        {
            return textWidth + (ShowCaret ? Math.Max(1f, CaretWidth) : 0f) +
                   (ShowCaret && ShowCapsLock ? CaretHeight() * .5f : 0f);
        }

        // How far a line starts from the presenter's left edge: the free width, all of it (right) or half (center).
        float LeadOffset(Line line)
        {
            if (TextAlignment != HorizontalAlignment.Center && TextAlignment != HorizontalAlignment.Right)
                return 0f;
            float free = Bounds.Width - ContentWidth(line.Width);
            if (free <= 0f)
                return 0f;
            return TextAlignment == HorizontalAlignment.Right ? free : free * 0.5f;
        }

        /// <summary>The line holding a caret index (at a wrapped break, the line it starts).</summary>
        internal int LineOf(int index)
        {
            List<Line> lines = Lines();
            for (int i = 0; i < lines.Count - 1; i++)
                if (index < lines[i + 1].Start)
                    return i;
            return lines.Count - 1;
        }

        /// <summary>The caret index at the start of the line holding <paramref name="index"/>.</summary>
        internal int GetLineStart(int index)
        {
            return Lines()[LineOf(index)].Start;
        }

        /// <summary>The caret index at the end of the line holding <paramref name="index"/> (before its line break).</summary>
        internal int GetLineEnd(int index)
        {
            Line line = Lines()[LineOf(index)];
            return line.Start + line.Length;
        }

        /// <summary>The caret's distance from the presenter's left edge (alignment included).</summary>
        public float GetCaretOffset()
        {
            return GetCaretBounds().X;
        }

        /// <summary>The caret's rectangle, relative to the presenter's top left (alignment included).</summary>
        internal RectangleF GetCaretBounds()
        {
            string text = Text ?? string.Empty;
            List<Line> lines = Lines();
            int index = Math.Max(0, Math.Min(CaretIndex, text.Length));
            int lineIndex = LineOf(index);
            Line line = lines[lineIndex];
            float x = LeadOffset(line) + TextWidth(text, line.Start, Math.Min(index, line.Start + line.Length) - line.Start);
            float height = CaretHeight();
            float center = LineCenter(lineIndex, lines.Count);
            return new RectangleF(x, center - height * 0.5f, Math.Max(1f, CaretWidth), height);
        }

        /// <summary>The caret index nearest a distance from the presenter's left edge, on the caret's line.</summary>
        public int GetCaretIndexAt(float contentX)
        {
            int line = LineOf(Math.Max(0, Math.Min(CaretIndex, (Text ?? string.Empty).Length)));
            return IndexInLine(Lines()[line], contentX);
        }

        /// <summary>The caret index nearest a point relative to the presenter's top left.</summary>
        public int GetCaretIndexAt(Vector2 point)
        {
            List<Line> lines = Lines();
            int line = 0;
            if (lines.Count > 1 || IsMultiline)
                line = Math.Max(0, Math.Min(lines.Count - 1, (int)Math.Floor(point.Y / ActualLineHeight)));
            return IndexInLine(lines[line], point.X);
        }

        int IndexInLine(Line line, float contentX)
        {
            contentX -= LeadOffset(line);
            string text = Text ?? string.Empty;
            if (line.Length == 0 || contentX <= 0f)
                return line.Start;
            if (contentX >= line.Width)
                return line.Start + line.Length;

            int low = 0;
            int high = line.Length;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (TextWidth(text, line.Start, mid) < contentX)
                    low = mid + 1;
                else
                    high = mid;
            }

            int rightIndex = Math.Max(0, Math.Min(low, line.Length));
            int leftIndex = Math.Max(0, rightIndex - 1);
            float leftWidth = TextWidth(text, line.Start, leftIndex);
            float rightWidth = TextWidth(text, line.Start, rightIndex);
            return line.Start + (Math.Abs(contentX - leftWidth) <= Math.Abs(rightWidth - contentX) ? leftIndex : rightIndex);
        }

        Vector2 MeasureText(string value)
        {
            return TextMetrics?.Measure(Font, value, Scale) ?? Vector2.Zero;
        }
    }
}
