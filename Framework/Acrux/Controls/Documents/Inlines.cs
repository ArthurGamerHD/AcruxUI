using System;
using System.Collections.Generic;
using Acrux.Core;
using VRageMath;

namespace Acrux.Controls.Documents
{
    public enum FontWeight
    {
        Normal,
        Bold
    }

    public enum FontStyle
    {
        Normal,
        Italic
    }

    public enum TextDecorationLocation
    {
        Underline,
        Strikethrough,
        Overline,
        Baseline
    }

    /// <summary>TextDecorationUnit: what a decoration's StrokeThickness and StrokeOffset count in.</summary>
    public enum TextDecorationUnit
    {
        /// <summary>Multiples of the font's own line thickness.</summary>
        FontRecommended,
        /// <summary>Multiples of the font's size (its line height).</summary>
        FontRenderingEmSize,
        Pixel
    }

    /// <summary>
    /// TextDecoration: a line under, through or over the text. Stroke (null: the text's color), StrokeThickness and
    /// StrokeOffset (in their units), StrokeDashArray / StrokeDashOffset (in multiples of the thickness) and
    /// StrokeLineCap (Round draws as Square: sprites have no rounded ends).
    /// </summary>
    public sealed class TextDecoration
    {
        public TextDecorationLocation Location { get; set; }
        public Color? Stroke { get; set; }
        public double StrokeThickness { get; set; } = 1d;
        public TextDecorationUnit StrokeThicknessUnit { get; set; }
        public double StrokeOffset { get; set; }
        public TextDecorationUnit StrokeOffsetUnit { get; set; }
        public List<double> StrokeDashArray { get; set; }
        public double StrokeDashOffset { get; set; }
        public Acrux.Controls.Shapes.PenLineCap StrokeLineCap { get; set; }

        // Draws the decoration for text spanning left..left+width, in a line box from top, height tall, with the
        // font's recommended thickness.
        internal void Draw(Acrux.Rendering.RenderContext context, float left, float width, float top, float height,
            float recommended, Color textColor)
        {
            if (width <= 0f)
                return;
            float thickness = Measure(StrokeThickness, StrokeThicknessUnit, height, recommended);
            if (thickness <= 0f)
                return;
            float offset = Measure(StrokeOffset, StrokeOffsetUnit, height, recommended);
            float y;
            switch (Location)
            {
                case TextDecorationLocation.Strikethrough: y = top + height * .5f - thickness * .5f; break;
                case TextDecorationLocation.Overline: y = top; break;
                case TextDecorationLocation.Baseline: y = top + height * .8f - thickness * .5f; break;
                default: y = top + height - thickness; break;
            }
            y += offset;
            Color color = Stroke ?? textColor;
            List<double> dashes = StrokeDashArray;
            if (dashes == null || dashes.Count == 0)
            {
                context.FillRectangle(new RectangleF(left, y, width, thickness), color);
                return;
            }
            float pattern = 0f;
            for (int i = 0; i < dashes.Count; i++)
                pattern += Math.Max(0f, (float)dashes[i]) * thickness;
            if (pattern <= 0f)
            {
                context.FillRectangle(new RectangleF(left, y, width, thickness), color);
                return;
            }
            float cap = StrokeLineCap == Acrux.Controls.Shapes.PenLineCap.Flat ? 0f : thickness * .5f;
            float x = left - ((float)StrokeDashOffset * thickness % pattern);
            int index = 0;
            for (int guard = 0; x < left + width && guard < 4096; guard++)
            {
                float length = Math.Max(0f, (float)dashes[index % dashes.Count]) * thickness;
                if (index % 2 == 0)
                {
                    float start = Math.Max(left, x - cap), end = Math.Min(left + width, x + length + cap);
                    if (end > start)
                        context.FillRectangle(new RectangleF(start, y, end - start, thickness), color);
                }
                x += length;
                index++;
            }
        }

        static float Measure(double value, TextDecorationUnit unit, float height, float recommended)
        {
            switch (unit)
            {
                case TextDecorationUnit.Pixel: return (float)value;
                case TextDecorationUnit.FontRenderingEmSize: return (float)value * height;
                default: return (float)value * recommended;
            }
        }
    }

    public sealed class TextDecorationCollection : List<TextDecoration>
    {
        internal bool Has(TextDecorationLocation location)
        {
            for (int i = 0; i < Count; i++)
                if (this[i].Location == location)
                    return true;
            return false;
        }
    }

    /// <summary>TextDecorations: the stock decoration collections.</summary>
    public static class TextDecorations
    {
        public static TextDecorationCollection Underline =>
            new TextDecorationCollection { new TextDecoration { Location = TextDecorationLocation.Underline } };

        public static TextDecorationCollection Strikethrough =>
            new TextDecorationCollection { new TextDecoration { Location = TextDecorationLocation.Strikethrough } };

        public static TextDecorationCollection Overline =>
            new TextDecorationCollection { new TextDecoration { Location = TextDecorationLocation.Overline } };

        public static TextDecorationCollection Baseline =>
            new TextDecorationCollection { new TextDecoration { Location = TextDecorationLocation.Baseline } };
    }

    /// <summary>
    /// Maps a family plus weight/style to a concrete font name. Space Engineers has no synthetic bold or italic, so the
    /// default resolver uses the "-Bold", "-Italic" and "-Bold-Italic" variants for families that define them.
    /// </summary>
    public static class FontResolver
    {
        static readonly HashSet<string> StyledFamilies = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "White" };

        public static void RegisterStyledFamily(string family)
        {
            if (!string.IsNullOrWhiteSpace(family))
                StyledFamilies.Add(family);
        }

        public static string Resolve(string family, FontWeight weight, FontStyle style)
        {
            if (string.IsNullOrWhiteSpace(family) || !StyledFamilies.Contains(family))
                return family;
            if (weight == FontWeight.Bold && style == FontStyle.Italic)
                return family + "-Bold-Italic";
            if (weight == FontWeight.Bold)
                return family + "-Bold";
            return style == FontStyle.Italic ? family + "-Italic" : family;
        }
    }

    /// <summary>BaselineAlignment: where an inline sits in the height of its line.</summary>
    public enum BaselineAlignment
    {
        Top,
        Center,
        Bottom,
        Baseline,
        TextTop,
        TextBottom,
        Subscript,
        Superscript
    }

    /// <summary>Inline: a piece of text content with optional formatting overrides.</summary>
    public abstract class Inline
    {
        object _dataContext;

        public string FontFamily { get; set; }
        public float? FontSize { get; set; }
        public Color? Foreground { get; set; }
        public FontWeight? FontWeight { get; set; }
        public FontStyle? FontStyle { get; set; }
        public TextDecorationCollection TextDecorations { get; set; }

        /// <summary>TextElement.Background: filled behind the inline's text (and a span's contents).</summary>
        public Acrux.Styling.BackgroundBrush Background { get; set; }

        /// <summary>Inline.BaselineAlignment: where the inline sits in its line. Unset (null), it is centered in the
        /// line, as Acrux always placed inlines.</summary>
        public BaselineAlignment? BaselineAlignment { get; set; }

        /// <summary>StyledElement.Name.</summary>
        public string Name { get; set; }

        /// <summary>StyledElement.DataContext: the inline's own, or else its parent's.</summary>
        public object DataContext
        {
            get
            {
                if (_dataContext != null)
                    return _dataContext;
                var inline = Parent as Inline;
                if (inline != null)
                    return inline.DataContext;
                var element = Parent as VisualElement;
                return element != null ? element.DataContext : null;
            }
            set { _dataContext = value; }
        }

        /// <summary>StyledElement.Parent: the span or the text block holding the inline (once the text block has
        /// laid its inlines out).</summary>
        public object Parent { get; internal set; }

        /// <summary>StyledElement.TemplatedParent: inlines are never part of a control template.</summary>
        public object TemplatedParent => null;
    }

    public sealed class InlineCollection : List<Inline>
    {
        public void Add(string text)
        {
            Add(new Run(text));
        }
    }

    public class Run : Inline
    {
        public Run()
        {
        }

        public Run(string text)
        {
            Text = text;
        }

        public string Text { get; set; }
    }

    public class Span : Inline
    {
        public InlineCollection Inlines { get; } = new InlineCollection();
    }

    public sealed class Bold : Span
    {
        public Bold()
        {
            FontWeight = Documents.FontWeight.Bold;
        }
    }

    public sealed class Italic : Span
    {
        public Italic()
        {
            FontStyle = Documents.FontStyle.Italic;
        }
    }

    public sealed class Underline : Span
    {
        public Underline()
        {
            TextDecorations = Documents.TextDecorations.Underline;
        }
    }

    public sealed class LineBreak : Inline
    {
    }

    /// <summary>Hosts a visual (an image, for instance) inside the text flow.</summary>
    public sealed class InlineUIContainer : Inline
    {
        public InlineUIContainer()
        {
        }

        public InlineUIContainer(VisualElement child)
        {
            Child = child;
        }

        public VisualElement Child { get; set; }
    }
}
