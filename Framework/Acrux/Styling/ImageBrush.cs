using System;
using Acrux.Rendering;
using VRageMath;

namespace Acrux.Styling
{
    /// <summary>Media.AlignmentX: where a tile's image sits across when the stretch leaves room.</summary>
    public enum AlignmentX
    {
        Left,
        Center,
        Right
    }

    /// <summary>Media.AlignmentY: where a tile's image sits down when the stretch leaves room.</summary>
    public enum AlignmentY
    {
        Top,
        Center,
        Bottom
    }

    /// <summary>Media.Stretch.</summary>
    public enum Stretch
    {
        None,
        Fill,
        Uniform,
        UniformToFill
    }

    /// <summary>Media.TileMode subset.</summary>
    public enum TileMode
    {
        None,
        Tile
    }

    /// <summary>
    /// ImageBrush over a renderer texture key. As an OpacityMask over a solid fill it
    /// renders the image tinted with that fill. Content is centred in <see cref="DestinationRect"/>;
    /// <see cref="Transform"/> honours scales.
    /// </summary>
    public sealed class ImageBrush : BackgroundBrush
    {
        const int MaxTiles = 2048;

        public ImageBrush()
        {
        }

        public ImageBrush(string source)
        {
            Source = source;
        }

        public string Source { get; set; }
        public Stretch Stretch { get; set; } = Stretch.Fill;
        public TileMode TileMode { get; set; }
        /// <summary>TileBrush.AlignmentX: the image's place across its tile when the stretch leaves room (centered by default).</summary>
        public AlignmentX AlignmentX { get; set; } = AlignmentX.Center;
        /// <summary>TileBrush.AlignmentY: the image's place down its tile when the stretch leaves room (centered by default).</summary>
        public AlignmentY AlignmentY { get; set; } = AlignmentY.Center;
        public RelativeRect DestinationRect { get; set; } = RelativeRect.Fill;

        /// <summary>The part of the texture to show (in % of it, or in texture pixels where the texture's size is known,
        /// as in the preview; the whole texture by default): it is stretched into <see cref="DestinationRect"/> and the
        /// rest is clipped away. Without the size a % part fills the destination whatever the Stretch.</summary>
        public RelativeRect SourceRect { get; set; } = RelativeRect.Fill;
        public Transform Transform { get; set; }
        public RelativePoint TransformOrigin { get; set; } = RelativePoint.TopLeft;

        float _opacity = 1f;

        /// <summary>Brush.Opacity: the image's alpha (0-1), on top of the element's own Opacity.</summary>
        public float Opacity
        {
            get { return _opacity; }
            set { _opacity = MathHelper.Clamp(value, 0f, 1f); }
        }

        public override Color FallbackColor => Color.Transparent;

        /// <summary>Sets one markup attribute (Source, Stretch, TileMode, DestinationRect, Transform, TransformOrigin,
        /// Opacity) from its text; false for an unknown name.</summary>
        internal static bool TrySetMarkupProperty(ImageBrush brush, string name, string value)
        {
            switch (name)
            {
                case "Source":
                    brush.Source = value;
                    return true;
                case "Stretch":
                    brush.Stretch = (Stretch)Enum.Parse(typeof(Stretch), value.Trim(), true);
                    return true;
                case "TileMode":
                    brush.TileMode = (TileMode)Enum.Parse(typeof(TileMode), value.Trim(), true);
                    return true;
                case "AlignmentX":
                    brush.AlignmentX = (AlignmentX)Enum.Parse(typeof(AlignmentX), value.Trim(), true);
                    return true;
                case "AlignmentY":
                    brush.AlignmentY = (AlignmentY)Enum.Parse(typeof(AlignmentY), value.Trim(), true);
                    return true;
                case "DestinationRect":
                    brush.DestinationRect = RelativeRect.Parse(value);
                    return true;
                case "SourceRect":
                    brush.SourceRect = RelativeRect.Parse(value);
                    return true;
                case "Transform":
                    brush.Transform = Transform.Parse(value);
                    return true;
                case "TransformOrigin":
                    brush.TransformOrigin = RelativePoint.Parse(value);
                    return true;
                case "Opacity":
                    brush.Opacity = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                default:
                    return false;
            }
        }

        internal ImageBrush WithOpacity(float opacity)
        {
            return new ImageBrush(Source)
            {
                Stretch = Stretch,
                TileMode = TileMode,
                AlignmentX = AlignmentX,
                AlignmentY = AlignmentY,
                DestinationRect = DestinationRect,
                SourceRect = SourceRect,
                Transform = Transform,
                TransformOrigin = TransformOrigin,
                Opacity = opacity
            };
        }

        protected override bool EqualsCore(BackgroundBrush other)
        {
            var brush = (ImageBrush)other;
            return string.Equals(Source, brush.Source, StringComparison.Ordinal) &&
                   Stretch == brush.Stretch &&
                   TileMode == brush.TileMode &&
                   AlignmentX == brush.AlignmentX &&
                   AlignmentY == brush.AlignmentY &&
                   DestinationRect.Equals(brush.DestinationRect) &&
                   SourceRect.Equals(brush.SourceRect) &&
                   Equals(Transform, brush.Transform) &&
                   TransformOrigin.Equals(brush.TransformOrigin) &&
                   Opacity.Equals(brush.Opacity);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (Source ?? string.Empty).GetHashCode();
                hash = hash * 397 ^ (int)Stretch;
                hash = hash * 397 ^ (int)TileMode;
                hash = hash * 397 ^ ((int)AlignmentX * 3 + (int)AlignmentY);
                hash = hash * 397 ^ DestinationRect.GetHashCode();
                hash = hash * 397 ^ SourceRect.GetHashCode();
                hash = hash * 397 ^ (Transform == null ? 0 : Transform.GetHashCode());
                hash = hash * 397 ^ TransformOrigin.GetHashCode();
                return hash * 397 ^ Opacity.GetHashCode();
            }
        }

        internal void Draw(RenderContext context, RectangleF bounds)
        {
            if (string.IsNullOrWhiteSpace(Source) || bounds.Width <= 0f || bounds.Height <= 0f)
                return;
            if (Opacity < 1f)
            {
                using (context.PushOpacity(Opacity))
                    DrawImage(context, bounds);
                return;
            }
            DrawImage(context, bounds);
        }

        void DrawImage(RenderContext context, RectangleF bounds)
        {
            TextureSource texture = TextureSource.FromKey(Source);
            if (!context.Textures.IsAvailable(texture))
                texture = context.Textures.MissingTexture;

            Vector2 sourceSize;
            bool sized = context.Textures.TryGetSize(texture, out sourceSize);
            RectangleF tile = DestinationRect.ToPixels(bounds);
            RectangleF content = Align(tile, sized ? Arrange(tile, Stretch, sourceSize) : Arrange(tile, Stretch));
            // A SourceRect in % works without the texture's size (filling the destination); one in pixels needs it.
            bool cropped = !SourceRect.Equals(RelativeRect.Fill) && (sized || SourceRect.Unit == RelativeUnit.Relative);
            if (cropped)
            {
                // Sprites cannot crop a texture: draw it whole, placed so the source part lands where it belongs, and
                // clip to that part.
                Vector2 whole = sized ? sourceSize : Vector2.One;
                RectangleF part = SourceRect.ToPixels(new RectangleF(0f, 0f, whole.X, whole.Y));
                if (part.Width <= 0f || part.Height <= 0f)
                    return;
                RectangleF shown = sized ? Align(tile, Arrange(tile, Stretch, part.Size)) : tile;
                Vector2 scale = shown.Size / part.Size;
                content = new RectangleF(shown.Position - part.Position * scale, whole * scale);
                tile = Intersect(tile, shown);
            }
            if (Transform != null)
            {
                Vector2 origin = TransformOrigin.ToPixels(bounds);
                Vector2 scale = Transform.ScaleFactor;
                tile = Scale(tile, origin, scale);
                content = Scale(content, origin, scale);
            }
            if (tile.Width <= 0f || tile.Height <= 0f)
                return;

            using (context.PushClip(bounds))
            {
                if (TileMode == TileMode.None)
                {
                    using (context.PushClip(tile))
                        context.DrawTexture(texture, content, Color.White);
                    return;
                }

                int firstColumn = (int)Math.Floor((bounds.X - tile.X) / tile.Width);
                int firstRow = (int)Math.Floor((bounds.Y - tile.Y) / tile.Height);
                int columns = (int)Math.Ceiling((bounds.Right - tile.X) / tile.Width) - firstColumn;
                int rows = (int)Math.Ceiling((bounds.Bottom - tile.Y) / tile.Height) - firstRow;
                if ((long)columns * rows > MaxTiles)
                    return;
                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    var offset = new Vector2((firstColumn + column) * tile.Width, (firstRow + row) * tile.Height);
                    var placed = new RectangleF(content.Position + offset, content.Size);
                    if (!cropped)
                    {
                        context.DrawTexture(texture, placed, Color.White);
                        continue;
                    }
                    using (context.PushClip(new RectangleF(tile.Position + offset, tile.Size)))
                        context.DrawTexture(texture, placed, Color.White);
                }
            }
        }

        // Moves a centered arrangement to AlignmentX / AlignmentY within the tile.
        RectangleF Align(RectangleF tile, RectangleF arranged)
        {
            float x = AlignmentX == AlignmentX.Left ? tile.X : AlignmentX == AlignmentX.Right ? tile.Right - arranged.Width : arranged.X;
            float y = AlignmentY == AlignmentY.Top ? tile.Y : AlignmentY == AlignmentY.Bottom ? tile.Bottom - arranged.Height : arranged.Y;
            return new RectangleF(x, y, arranged.Width, arranged.Height);
        }

        static RectangleF Intersect(RectangleF a, RectangleF b)
        {
            float left = Math.Max(a.X, b.X), top = Math.Max(a.Y, b.Y);
            float right = Math.Min(a.Right, b.Right), bottom = Math.Min(a.Bottom, b.Bottom);
            return new RectangleF(left, top, Math.Max(0f, right - left), Math.Max(0f, bottom - top));
        }

        // With Image.StretchDirection: UpOnly never shrinks the source, DownOnly never grows it.
        internal static RectangleF Arrange(RectangleF bounds, Stretch stretch, Vector2 sourceSize, StretchDirection direction)
        {
            if (direction == StretchDirection.Both || stretch == Stretch.None || sourceSize.X <= 0f || sourceSize.Y <= 0f)
                return Arrange(bounds, stretch, sourceSize);
            Vector2 scale;
            if (stretch == Stretch.Fill)
                scale = new Vector2(bounds.Width / sourceSize.X, bounds.Height / sourceSize.Y);
            else
                scale = new Vector2(stretch == Stretch.Uniform
                    ? Math.Min(bounds.Width / sourceSize.X, bounds.Height / sourceSize.Y)
                    : Math.Max(bounds.Width / sourceSize.X, bounds.Height / sourceSize.Y));
            scale = direction == StretchDirection.UpOnly ? Vector2.Max(scale, Vector2.One) : Vector2.Min(scale, Vector2.One);
            Vector2 size = sourceSize * scale;
            return new RectangleF(bounds.Center - size * .5f, size);
        }

        internal static RectangleF Arrange(RectangleF bounds, Stretch stretch, Vector2 sourceSize)
        {
            if (stretch == Stretch.Fill || sourceSize.X <= 0f || sourceSize.Y <= 0f)
                return bounds;
            float scale = stretch == Stretch.None ? 1f
                : stretch == Stretch.Uniform
                    ? Math.Min(bounds.Width / sourceSize.X, bounds.Height / sourceSize.Y)
                    : Math.Max(bounds.Width / sourceSize.X, bounds.Height / sourceSize.Y);
            Vector2 size = sourceSize * scale;
            return new RectangleF(bounds.Center - size * .5f, size);
        }

        internal static RectangleF Arrange(RectangleF bounds, Stretch stretch)
        {
            if (stretch == Stretch.Fill)
                return bounds;
            float side = stretch == Stretch.UniformToFill
                ? Math.Max(bounds.Width, bounds.Height)
                : Math.Min(bounds.Width, bounds.Height);
            return new RectangleF(bounds.Center - new Vector2(side * .5f), new Vector2(side));
        }

        static RectangleF Scale(RectangleF rect, Vector2 origin, Vector2 scale)
        {
            return new RectangleF(origin + (rect.Position - origin) * scale, rect.Size * scale);
        }
    }
}
