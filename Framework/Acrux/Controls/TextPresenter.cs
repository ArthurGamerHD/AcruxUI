using System;
using Acrux.Controls.Chrome;
using Acrux.Core;
using Acrux.Rendering;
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
        /// <summary>TextPresenter.ShowSelectionHighlight: whether the selection is drawn.</summary>
        public bool ShowSelectionHighlight { get; set; } = true;

        // Shows an up-chevron beside the caret while a host-side caps lock is on.
        internal bool ShowCapsLock { get; set; }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            Vector2 measured = MeasureText(Text);
            float width = Math.Max(1f, ContentWidth(measured.X));
            // Aligned text fills the viewport, so it can sit at its center or right; longer text scrolls as before.
            if (TextAlignment != HorizontalAlignment.Left && AlignmentWidth > width)
                width = AlignmentWidth;
            float height = Math.Max(1f, measured.Y);
            return new Vector2(
                Math.Min(availableSize.X, width),
                Math.Min(availableSize.Y, height));
        }

        protected override void DrawSelf(RenderContext context)
        {
            string text = Text ?? string.Empty;
            int selectionStart = Math.Max(0, Math.Min(Math.Min(SelectionStart, SelectionEnd), text.Length));
            int selectionEnd = Math.Max(0, Math.Min(Math.Max(SelectionStart, SelectionEnd), text.Length));
            bool selected = ShowSelectionHighlight && selectionEnd > selectionStart;
            float lead = LeadOffset();
            if (selected)
            {
                float selectionHeight = CaretHeight();
                float left = Bounds.X + lead + (selectionStart == 0 ? 0f : MeasureText(text.Substring(0, selectionStart)).X);
                float right = Bounds.X + lead + MeasureText(text.Substring(0, selectionEnd)).X;
                context.Fill(new RectangleF(left, Bounds.Center.Y - selectionHeight * 0.5f, Math.Max(1f, right - left), selectionHeight),
                    SelectionBrush);
            }
            if (text.Length > 0)
            {
                context.Text(
                    text,
                    new Vector2(Bounds.X + lead, Bounds.Center.Y),
                    Scale,
                    Color,
                    HorizontalAlignment.Left,
                    VerticalAlignment.Center,
                    TextOptions.GetDropShadow(this));
                // Selected text in its own color: drawn again over the same glyphs.
                if (selected && SelectionForegroundBrush.A > 0)
                {
                    float left = Bounds.X + lead + (selectionStart == 0 ? 0f : MeasureText(text.Substring(0, selectionStart)).X);
                    context.Text(text.Substring(selectionStart, selectionEnd - selectionStart), new Vector2(left, Bounds.Center.Y),
                        Scale, SelectionForegroundBrush, HorizontalAlignment.Left, VerticalAlignment.Center, false);
                }
            }

            if (!ShowCaret)
                return;

            float x = Bounds.X + GetCaretOffset();
            float caretHeight = CaretHeight();
            float top = Bounds.Center.Y - caretHeight * 0.5f;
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

        // How far the text starts from the presenter's left edge: the free width, all of it (right) or half (center).
        float LeadOffset()
        {
            if (TextAlignment != HorizontalAlignment.Center && TextAlignment != HorizontalAlignment.Right)
                return 0f;
            float free = Bounds.Width - ContentWidth(MeasureText(Text ?? string.Empty).X);
            if (free <= 0f)
                return 0f;
            return TextAlignment == HorizontalAlignment.Right ? free : free * 0.5f;
        }

        /// <summary>The caret's distance from the presenter's left edge (alignment included).</summary>
        public float GetCaretOffset()
        {
            string text = Text ?? string.Empty;
            int index = Math.Max(0, Math.Min(CaretIndex, text.Length));
            float lead = LeadOffset();
            if (index == 0)
                return lead;
            return lead + MeasureText(text.Substring(0, index)).X;
        }

        /// <summary>The caret index nearest a distance from the presenter's left edge (alignment included).</summary>
        public int GetCaretIndexAt(float contentX)
        {
            contentX -= LeadOffset();
            string text = Text ?? string.Empty;
            if (text.Length == 0 || contentX <= 0f)
                return 0;

            float fullWidth = MeasureText(text).X;
            if (contentX >= fullWidth)
                return text.Length;

            int low = 0;
            int high = text.Length;
            while (low < high)
            {
                int mid = (low + high) / 2;
                float width = mid == 0 ? 0f : MeasureText(text.Substring(0, mid)).X;
                if (width < contentX)
                    low = mid + 1;
                else
                    high = mid;
            }

            int rightIndex = Math.Max(0, Math.Min(low, text.Length));
            int leftIndex = Math.Max(0, rightIndex - 1);
            float leftWidth = leftIndex == 0 ? 0f : MeasureText(text.Substring(0, leftIndex)).X;
            float rightWidth = rightIndex == 0 ? 0f : MeasureText(text.Substring(0, rightIndex)).X;
            return Math.Abs(contentX - leftWidth) <= Math.Abs(rightWidth - contentX)
                ? leftIndex
                : rightIndex;
        }

        Vector2 MeasureText(string value)
        {
            return TextMetrics?.Measure(Font, value, Scale) ?? Vector2.Zero;
        }
    }
}
