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
    /// A single-child decorator with optional rounded background/border styling and
    /// pointer-state visuals. Standard generated textures are shared and reference
    /// counted; square borders bypass generated textures entirely.
    /// </summary>
    public sealed class Border : Decorator
    {
        static Border() { }

        static int _nextTextureId;

        readonly int _textureId = System.Threading.Interlocked.Increment(ref _nextTextureId);
        BorderTextureCache.Lease _sharedTexture;
        BorderTextureCache.Lease _ringTexture;
        BorderTextureCache _sharedTextureOwner;
        BorderTextureCache _ringTextureOwner;
        // A generated texture draws in the frame it is created and filled: the renderer handles the create and pixel
        // messages before that frame's sprites (only its lower mips and ready flag wait for frame end). So a new size's
        // texture replaces the old one at once; the pre-release API's one-frame hold is gone.
        IDynamicTexture _ownedTexture;
        IDynamicTextureFactory _ownedTextureFactory;
        bool _useGeneratedTexture;
        Action<PixelCanvas> _customTexturePainter;
        string _generatedTextureName;
        bool _textureDirty = true;
        GradientTextureCache.Lease _gradientTexture;
        // The last drawn gradient, kept on screen while its replacement is still being painted.
        GradientTextureCache.Lease _staleGradient;
        // A key whose texture could not be made: not retried every frame, only once something about it changes.
        GradientTextureCache.Key _gradientFailed;
        bool _hasGradientFailed;

        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<Border, BackgroundBrush>(
                "Background", new SolidColorBrush(Color.Transparent),
                UiInvalidation.Render);
        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<Border, Color>(
                nameof(BorderBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<Border, Vector4>(nameof(BorderThickness), new Vector4(0f), UiInvalidation.Measure);
        /// <summary>Border.BoxShadow: the shadows of the border's shape; Acrux draws the first one that is not inset.</summary>
        public static readonly StyledProperty<Acrux.Media.BoxShadows> BoxShadowProperty =
            StyledProperty.Register<Border, Acrux.Media.BoxShadows>(nameof(BoxShadow), null, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<Border, Vector4>(
                nameof(CornerRadius), Vector4.Zero, UiInvalidation.Render);

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        internal Color BackgroundColor
        {
            get
            {
                BackgroundBrush brush = GetValue(BackgroundProperty);
                return brush == null ? Color.Transparent : brush.FallbackColor;
            }
            set { SetValue(BackgroundProperty, new SolidColorBrush(value)); }
        }

        internal Func<Color> BackgroundColorProvider { get; set; }

        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        internal Func<Color> BorderColorProvider { get; set; }
        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        bool HasBorderThickness =>
            BorderThickness.X > 0f || BorderThickness.Y > 0f || BorderThickness.Z > 0f || BorderThickness.W > 0f;

        internal Color ShadowColor { get; set; } = Color.Transparent;
        internal Vector2 ShadowOffset { get; set; }

        /// <summary>
        /// Shadows of the border's shape ("5 5 10 0 #80000000"): offset, blur and spread. Acrux draws the first one that
        /// is not inset; its blur is approximated by stacked, growing layers.
        /// </summary>
        public Acrux.Media.BoxShadows BoxShadow
        {
            get { return GetValue(BoxShadowProperty); }
            set { SetValue(BoxShadowProperty, value); }
        }

        // The shadow drawn: the theme's ShadowColor/ShadowOffset when set, else the first outset BoxShadow.
        bool TryGetShadow(out Color color, out RectangleF rect, out float blur)
        {
            blur = 0f;
            if (ShadowColor.A > 0)
            {
                color = ShadowColor;
                rect = new RectangleF(Bounds.Position + ShadowOffset, Bounds.Size);
                return true;
            }
            Acrux.Media.BoxShadows shadows = BoxShadow;
            Acrux.Media.BoxShadow shadow = shadows == null ? null : shadows.FirstOutset;
            if (shadow == null || shadow.Color.A == 0)
            {
                color = Color.Transparent;
                rect = default(RectangleF);
                return false;
            }
            color = shadow.Color;
            float spread = shadow.Spread;
            rect = new RectangleF(Bounds.X + shadow.OffsetX - spread, Bounds.Y + shadow.OffsetY - spread,
                Math.Max(0f, Bounds.Width + spread * 2f), Math.Max(0f, Bounds.Height + spread * 2f));
            blur = shadow.Blur;
            return rect.Width > 0f && rect.Height > 0f;
        }

        bool HasShadow
        {
            get
            {
                Color color;
                RectangleF rect;
                float blur;
                return TryGetShadow(out color, out rect, out blur);
            }
        }

        const int ShadowBlurLayers = 4;

        // Draws the shadow, in the border's shape when a texture is given, else as a rectangle. A blurred shadow is layers
        // from the blur's full width in to none, each a share of the color, so the edge fades out.
        void DrawShadow(RenderContext context, TextureSource? shape)
        {
            Color color;
            RectangleF rect;
            float blur;
            if (!TryGetShadow(out color, out rect, out blur))
                return;
            int layers = blur > 0f ? ShadowBlurLayers : 1;
            Color layerColor = layers == 1 ? color : new Color(color.R, color.G, color.B, (byte)Math.Max(1, color.A / layers));
            for (int i = 0; i < layers; i++)
            {
                float grow = layers == 1 ? 0f : blur * .5f * (1f - i / (float)(layers - 1));
                var layer = new RectangleF(rect.X - grow, rect.Y - grow, rect.Width + grow * 2f, rect.Height + grow * 2f);
                if (shape.HasValue)
                    context.DrawTexture(shape.Value, layer, layerColor);
                else
                    context.Fill(layer, layerColor);
            }
        }

        internal bool Interactive { get; set; }
        internal Action Clicked { get; set; }
        internal Action SecondaryClicked { get; set; }

        /// <summary>Top-left, top-right, bottom-right and bottom-left radii, like CornerRadius.</summary>
        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set
            {
                Vector4 next = Vector4.Max(value, Vector4.Zero);
                Vector4 current = CornerRadius;
                if (Math.Abs(current.X - next.X) < 0.001f && Math.Abs(current.Y - next.Y) < 0.001f &&
                    Math.Abs(current.Z - next.Z) < 0.001f && Math.Abs(current.W - next.W) < 0.001f)
                    return;
                SetValue(CornerRadiusProperty, next);
            }
        }

        internal bool UseGeneratedTexture
        {
            get { return _useGeneratedTexture; }
            set
            {
                if (_useGeneratedTexture == value)
                    return;
                _useGeneratedTexture = value;
                _textureDirty = true;
            }
        }

        internal Action<PixelCanvas> CustomTexturePainter
        {
            get { return _customTexturePainter; }
            set
            {
                if (ReferenceEquals(_customTexturePainter, value))
                    return;
                bool ownershipModeChanged = (_customTexturePainter == null) != (value == null);
                _customTexturePainter = value;
                if (ownershipModeChanged)
                    DisposeTexture();
                _textureDirty = true;
            }
        }

        internal string GeneratedTextureName
        {
            get { return _generatedTextureName; }
            set
            {
                if (string.Equals(_generatedTextureName, value, StringComparison.Ordinal))
                    return;
                _generatedTextureName = value;
                DisposeOwnedTexture();
                _textureDirty = true;
            }
        }


        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Pressed, Interactive && IsPressed);
        }

        protected override Vector4 GetLayoutPadding()
        {
            return Padding + BorderThickness;
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return Interactive || ContextMenu != null || ContextFlyout != null;
        }

        protected override void DrawSelf(RenderContext context)
        {
            BackgroundBrush background = ResolveBackground();
            Color border = ResolveBorder();
            GradientBrush gradient = background as GradientBrush;

            ImageBrush mask = OpacityMask as ImageBrush;
            if (mask != null)
            {
                ReleaseSharedTexture();
                DisposeOwnedTexture();
                if (background != null && !string.IsNullOrWhiteSpace(mask.Source))
                {
                    Transform transform = RenderTransform;
                    float rotation = transform == null ? 0f : transform.RotationRadians;
                    RectangleF maskBounds = ImageBrush.Arrange(Bounds, mask.Stretch);
                    if (transform != null)
                    {
                        Vector2 shift = transform.RotationShift;
                        maskBounds = new RectangleF(maskBounds.X + shift.X, maskBounds.Y + shift.Y, maskBounds.Width, maskBounds.Height);
                    }
                    if (gradient != null && DrawMaskedGradient(context, gradient, mask.Source, maskBounds, rotation))
                        return;
                    DisposeGradientTexture();
                    context.Texture(mask.Source, maskBounds, background.FallbackColor, true, rotation);
                }
                else
                    DisposeGradientTexture();
                return;
            }

            if (gradient != null)
            {
                DrawGradient(context, gradient, border);
                return;
            }
            DisposeGradientTexture();

            if (background != null && !(background is SolidColorBrush))
            {
                ReleaseFillTexture();
                DisposeOwnedTexture();
                UpdateRing(context, HasBorderThickness && border.A > 0, Vector4.Zero);
                DrawBrush(context, background, border);
                return;
            }

            Color backgroundColor = background == null ? Color.Transparent : background.FallbackColor;

            if (CustomTexturePainter != null)
            {
                EnsureCustomTexture(context);
                UpdateRing(context, HasBorderThickness && border.A > 0, Vector4.Zero);
                DrawCustom(context, backgroundColor, border);
                return;
            }

            // A square Border without a stroke is one rectangle, and an opaque one with a stroke is two (the
            // stroke's, then the background's inside it): neither consumes a generated texture. Only a stroke that
            // something shows through needs the shared ring texture.
            Vector4 corners = CornerRadius;
            if (Math.Max(Math.Max(corners.X, corners.Y), Math.Max(corners.Z, corners.W)) <= 0f)
            {
                ReleaseFillTexture();
                DisposeOwnedTexture();
                UpdateRing(context,
                    NeedsRing(backgroundColor, border) && !CanStackStroke(context, backgroundColor, border),
                    Vector4.Zero);
                DrawSquare(context, backgroundColor, border);
                return;
            }

            // Overlapping caps are safe only when the final draw is fully opaque.
            // Translucent fills (including inherited opacity) use one cached mask.
            if (TryDrawOpaquePill(context, backgroundColor, border))
            {
                ReleaseSharedTexture();
                DisposeOwnedTexture();
                return;
            }

            EnsureStandardTexture(context, backgroundColor, border);
            DrawRounded(context, backgroundColor, border);
        }

        // While the mask decodes nothing is drawn; false draws the mask in one color instead.
        bool DrawMaskedGradient(RenderContext context, GradientBrush gradient, string source, RectangleF maskBounds,
            float rotation)
        {
            TexturePixels pixels;
            MaskState state = GradientTexture.GetMask(source, out pixels);
            if (state == MaskState.Loading)
            {
                context.MarkVolatile(this);
                return true;
            }
            if (state == MaskState.Failed)
                return false;
            Vector2I size = context.DynamicTextures.FitToSupportedSize(new Vector2I(pixels.Width, pixels.Height));
            var gradientBounds = new RectangleF(Vector2.Zero, Bounds.Size);
            var relative = new RectangleF(maskBounds.Position - Bounds.Position, maskBounds.Size);
            IDynamicTexture texture = EnsureGradientTexture(context, size, gradient, Vector4.Zero, source, relative,
                brush => GradientTexture.PrepareMasked(brush, gradientBounds, relative, pixels));
            if (texture == null || !texture.IsAvailable)
                return _gradientTexture != null && _gradientTexture.Pending;
            context.DrawTexture(texture.Source, maskBounds, Color.White, rotation);
            return true;
        }

        void DrawGradient(RenderContext context, GradientBrush gradient, Color border)
        {
            DisposeOwnedTexture();
            Vector4 corners = CornerRadius;
            bool rounded = Math.Max(Math.Max(corners.X, corners.Y), Math.Max(corners.Z, corners.W)) > 0f;

            // At display size even without corners: the dithering that hides 8-bit bands only works near one texel per
            // pixel, and stretching a smaller texture would blur it back into bands.
            Vector2I supported = GetSupportedSize(context);
            Vector4 radius = rounded && supported.X > 0 && supported.Y > 0
                ? Vector4.Min(corners * GetTextureScale(supported), new Vector4(Math.Min(supported.X, supported.Y) * 0.5f))
                : Vector4.Zero;

            if (HasShadow)
            {
                if (rounded && supported.X > 0 && supported.Y > 0)
                {
                    UpdateFillMask(context, supported, radius);
                    if (_sharedTexture != null && _sharedTexture.Texture != null && _sharedTexture.Texture.IsAvailable)
                        DrawShadow(context, _sharedTexture.Texture.Source);
                    else
                        DrawShadow(context, null);
                }
                else
                {
                    ReleaseFillTexture();
                    DrawShadow(context, null);
                }
            }
            else
                ReleaseFillTexture();

            Vector2 layout = Bounds.Size;
            IDynamicTexture texture = EnsureGradientTexture(context, supported, gradient, radius, null, default(RectangleF),
                brush => GradientTexture.PrepareFill(brush, layout, radius));
            if (texture != null && texture.IsAvailable)
                context.DrawTexture(texture.Source, Bounds, Color.White);
            else
                context.Fill(Bounds, gradient.FallbackColor);

            bool stroke = HasBorderThickness && border.A > 0;
            UpdateRing(context, stroke, corners);
            if (stroke)
                DrawStroke(context, border);
        }

        // The texture to draw now: the baked one, or while it is still being painted the previous gradient (or null, for
        // the fallback color). A pending bake keeps the frame volatile, so the surface redraws until it is ready.
        IDynamicTexture EnsureGradientTexture(
            RenderContext context,
            Vector2I size,
            GradientBrush gradient,
            Vector4 radius,
            string mask,
            RectangleF maskBounds,
            Func<GradientBrush, GradientRowPainter> prepare)
        {
            GradientTextureCache cache = context.BorderTextures.Gradients;
            var key = new GradientTextureCache.Key
            {
                Brush = gradient,
                Size = size,
                Radius = radius,
                Layout = Bounds.Size,
                Mask = mask,
                MaskBounds = maskBounds
            };
            if (_gradientTexture == null || !ReferenceEquals(_gradientTexture.Owner, cache) ||
                !_gradientTexture.CacheKey.Equals(key))
            {
                if (_hasGradientFailed && _gradientFailed.Equals(key))
                    return null;
                // Acquired before the old lease is released, so a texture this Border shares is not dropped in between.
                GradientTextureCache.Lease next = cache.Acquire(context.DynamicTextures, key, prepare);
                GradientTextureCache.Lease previous = _gradientTexture;
                _gradientTexture = next;
                if (previous != null)
                {
                    if (next != null && next.Pending && ReferenceEquals(previous.Owner, cache) && previous.Texture != null)
                    {
                        DisposeStaleGradient();
                        _staleGradient = previous;
                    }
                    else
                        previous.Dispose();
                }
                if (next == null)
                    RememberGradientFailure(key);
                else
                    _hasGradientFailed = false;
            }
            if (_gradientTexture == null)
            {
                DisposeStaleGradient();
                return null;
            }

            IDynamicTexture ready = _gradientTexture.Texture;
            if (ready != null)
            {
                DisposeStaleGradient();
                return ready;
            }
            if (!_gradientTexture.Pending)
            {
                RememberGradientFailure(key);
                DisposeGradientTexture();
                return null;
            }
            context.MarkVolatile(this);
            return _staleGradient == null ? null : _staleGradient.Texture;
        }

        void RememberGradientFailure(GradientTextureCache.Key key)
        {
            _hasGradientFailed = true;
            key.Brush = GradientBrushes.Clone(key.Brush);
            _gradientFailed = key;
        }

        void DisposeGradientTexture()
        {
            if (_gradientTexture != null)
                _gradientTexture.Dispose();
            _gradientTexture = null;
            DisposeStaleGradient();
        }

        void DisposeStaleGradient()
        {
            if (_staleGradient != null)
                _staleGradient.Dispose();
            _staleGradient = null;
        }

        bool TryDrawOpaquePill(RenderContext context, Color background, Color border)
        {
            float diameter = Math.Min(Bounds.Width, Bounds.Height);
            Vector4 corners = CornerRadius;
            if (diameter <= 0f ||
                Math.Min(Math.Min(corners.X, corners.Y), Math.Min(corners.Z, corners.W)) < diameter * 0.5f ||
                background.A != 255 || context.Opacity < 1f || HasShadow ||
                (HasBorderThickness && border.A > 0 && border != background))
                return false;

            var circle = TextureSource.FromKey("Circle");
            if (!context.Textures.IsAvailable(circle))
                return false;

            float radius = diameter * 0.5f;
            bool horizontal = Bounds.Width >= Bounds.Height;
            float middleLength = (horizontal ? Bounds.Width : Bounds.Height) - diameter;
            if (middleLength > 0f)
            {
                context.Fill(horizontal
                    ? new RectangleF(Bounds.X + radius, Bounds.Y, middleLength, diameter)
                    : new RectangleF(Bounds.X, Bounds.Y + radius, diameter, middleLength), background);
                context.DrawTexture(circle, horizontal
                    ? new RectangleF(Bounds.Right - diameter, Bounds.Y, diameter, diameter)
                    : new RectangleF(Bounds.X, Bounds.Bottom - diameter, diameter, diameter), background);
            }
            context.DrawTexture(circle, new RectangleF(Bounds.X, Bounds.Y, diameter, diameter), background);
            return true;
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            if (clicked && Clicked != null)
                Clicked();
        }

        internal override void SecondaryPointerReleased(Vector2 point, bool clicked)
        {
            if (clicked && SecondaryClicked != null)
                SecondaryClicked();
        }

        internal override bool HandlesSecondaryClick => SecondaryClicked != null;

        BackgroundBrush ResolveBackground()
        {
            return BackgroundColorProvider == null
                ? Background
                : new SolidColorBrush(BackgroundColorProvider());
        }

        Color ResolveBorder()
        {
            return BorderColorProvider?.Invoke() ?? BorderBrush;
        }

        void DrawBrush(
            RenderContext context,
            BackgroundBrush background,
            Color border)
        {
            DrawShadow(context, null);
            context.Fill(Bounds, background);
            if (HasBorderThickness && border.A > 0)
                DrawStroke(context, border);
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (ReferenceEquals(property, BackgroundProperty) ||
                ReferenceEquals(property, BorderBrushProperty) ||
                ReferenceEquals(property, BorderThicknessProperty) ||
                ReferenceEquals(property, CornerRadiusProperty))
            {
                _textureDirty = true;
            }
        }

        void DrawSquare(RenderContext context, Color background, Color border)
        {
            DrawShadow(context, null);

            if (!NeedsRing(background, border))
            {
                if (background.A > 0)
                    context.Fill(Bounds, background);
                return;
            }

            if (CanStackStroke(context, background, border))
            {
                context.Fill(Bounds, border);
                RectangleF inner = StrokeInnerBounds();
                if (inner.Width > 0f && inner.Height > 0f)
                    context.Fill(inner, background);
                return;
            }

            if (background.A > 0)
                context.Fill(Bounds, background);
            DrawStroke(context, border);
        }

        // True when the stroke can be a full rectangle with the background drawn over its inside. That only looks the
        // same as a ring when nothing shows through either of them.
        static bool CanStackStroke(RenderContext context, Color background, Color border)
        {
            return background.A == 255 && border.A == 255 && context.Opacity >= 1f;
        }

        RectangleF StrokeInnerBounds()
        {
            Vector4 thickness = BorderThickness;
            float left = Math.Min(Math.Max(0f, thickness.X), Bounds.Width);
            float top = Math.Min(Math.Max(0f, thickness.Y), Bounds.Height);
            float right = Math.Min(Math.Max(0f, thickness.Z), Bounds.Width);
            float bottom = Math.Min(Math.Max(0f, thickness.W), Bounds.Height);
            return new RectangleF(
                Bounds.X + left,
                Bounds.Y + top,
                Bounds.Width - left - right,
                Bounds.Height - top - bottom);
        }

        // The stroke alone, as the shared ring texture: one sprite. Until that texture can be drawn (SE does not draw a
        // generated texture in the frame it is created, and the texture pool may be full) it is the four edge
        // rectangles.
        void DrawStroke(RenderContext context, Color border)
        {
            if (_ringTexture != null && _ringTexture.Texture != null && _ringTexture.Texture.IsAvailable)
            {
                context.DrawTexture(_ringTexture.Texture.Source, Bounds, border);
                return;
            }

            context.Border(Bounds, border, BorderThickness);
            if (_ringTexture != null)
                context.MarkVolatile(this);
        }

        void DrawRounded(RenderContext context, Color background, Color border)
        {
            IDynamicTexture texture = ActiveTexture;
            if (texture == null || !texture.IsAvailable)
            {
                DrawSquare(context, background, border);
                return;
            }

            DrawShadow(context, texture.Source);
            if (background.A > 0)
                context.DrawTexture(texture.Source, Bounds, background);
            if (!NeedsRing(background, border))
                return;
            if (_ringTexture != null && _ringTexture.Texture != null && _ringTexture.Texture.IsAvailable)
                context.DrawTexture(_ringTexture.Texture.Source, Bounds, border);
            else
            {
                context.Border(Bounds, border, BorderThickness);
                context.MarkVolatile(this);
            }
        }

        bool NeedsRing(Color background, Color border)
        {
            return HasBorderThickness && border.A > 0 && border != background;
        }

        void DrawCustom(RenderContext context, Color background, Color border)
        {
            IDynamicTexture texture = ActiveTexture;
            if (texture == null || !texture.IsAvailable)
            {
                DrawSquare(context, background, border);
                return;
            }

            DrawShadow(context, texture.Source);
            if (background.A > 0)
                context.DrawTexture(texture.Source, Bounds, background);
            if (HasBorderThickness && border.A > 0)
                DrawStroke(context, border);
        }

        IDynamicTexture ActiveTexture
        {
            get
            {
                if (_sharedTexture != null)
                    return _sharedTexture.Texture;
                return _ownedTexture;
            }
        }

        void EnsureStandardTexture(RenderContext context, Color background, Color border)
        {
            DisposeOwnedTexture();

            Vector2I supported = GetSupportedSize(context);
            if (supported.X <= 0 || supported.Y <= 0)
                return;

            Vector4 radius = Vector4.Min(
                CornerRadius * GetTextureScale(supported),
                new Vector4(Math.Min(supported.X, supported.Y) * 0.5f));
            UpdateFillMask(context, supported, radius);

            UpdateRing(context, NeedsRing(background, border), CornerRadius);

            _textureDirty = false;
        }

        void UpdateFillMask(RenderContext context, Vector2I supported, Vector4 radius)
        {
            var fill = new BorderTextureCache.Key(supported, radius, Vector4.Zero, Color.White, Color.White, false);
            bool sameOwner = ReferenceEquals(_sharedTextureOwner, context.BorderTextures);
            if (_sharedTexture == null || !sameOwner || !_sharedTexture.CacheKey.Equals(fill))
            {
                BorderTextureCache.Lease next = context.BorderTextures.AcquireMask(supported, radius, context);
                ReleaseFillTexture();
                _sharedTexture = next;
            }
            _sharedTextureOwner = context.BorderTextures;
        }

        // Keeps the shared ring texture of this Border's stroke (its size, thickness and corners) while wanted, and
        // gives it back otherwise. Borders of one geometry share one texture, tinted when drawn.
        void UpdateRing(RenderContext context, bool wanted, Vector4 cornerRadius)
        {
            Vector2I supported = wanted ? GetSupportedSize(context) : Vector2I.Zero;
            if (supported.X <= 0 || supported.Y <= 0)
            {
                ReleaseRingTexture();
                return;
            }

            float scale = GetTextureScale(supported);
            Vector4 thickness = BorderThickness * scale;
            Vector4 radius = Vector4.Min(
                Vector4.Max(cornerRadius, Vector4.Zero) * scale,
                new Vector4(Math.Min(supported.X, supported.Y) * 0.5f));
            var ring = new BorderTextureCache.Key(supported, radius, thickness, Color.White, Color.White, true);
            if (_ringTexture == null || !ReferenceEquals(_ringTextureOwner, context.BorderTextures) ||
                !_ringTexture.CacheKey.Equals(ring))
            {
                BorderTextureCache.Lease next = context.BorderTextures.AcquireRing(supported, radius, thickness, context);
                ReleaseRingTexture();
                _ringTexture = next;
            }
            _ringTextureOwner = context.BorderTextures;
        }

        void EnsureCustomTexture(RenderContext context)
        {
            ReleaseFillTexture();

            Vector2I requested = new Vector2I(
                Math.Max(1, (int)Math.Round(Bounds.Width)),
                Math.Max(1, (int)Math.Round(Bounds.Height)));
            Vector2I supported = context.DynamicTextures.FitToSupportedSize(requested);
            if (supported.X <= 0 || supported.Y <= 0)
                return;

            if (_ownedTexture == null ||
                !ReferenceEquals(_ownedTextureFactory, context.DynamicTextures) ||
                _ownedTexture.Size != supported)
            {
                DisposeOwnedTexture();
                string prefix = string.IsNullOrWhiteSpace(GeneratedTextureName)
                    ? "AcruxBorder"
                    : GeneratedTextureName;
                _ownedTexture = context.DynamicTextures.Create(prefix + "_" + _textureId, requested);
                _ownedTextureFactory = context.DynamicTextures;
                _textureDirty = true;
            }

            if (!_textureDirty || _ownedTexture == null || !_ownedTexture.IsAvailable)
                return;

            _ownedTexture.Update(CustomTexturePainter);
            _textureDirty = false;
        }

        Vector2I GetSupportedSize(RenderContext context)
        {
            Vector2I requested = new Vector2I(
                Math.Max(1, (int)Math.Round(Bounds.Width)),
                Math.Max(1, (int)Math.Round(Bounds.Height)));
            return context.DynamicTextures.FitToSupportedSize(requested);
        }

        // Texture pixels per layout unit: the texture is allocated at a renderer-friendly size and stretched over
        // Bounds, so lengths painted into it (corner radius, stroke) are scaled to match.
        float GetTextureScale(Vector2I supported)
        {
            return Bounds.Width >= Bounds.Height
                ? supported.X / Math.Max(1f, (float)Math.Round(Bounds.Width))
                : supported.Y / Math.Max(1f, (float)Math.Round(Bounds.Height));
        }

        void DisposeTexture()
        {
            ReleaseSharedTexture();
            DisposeOwnedTexture();
            DisposeGradientTexture();
        }

        void ReleaseSharedTexture()
        {
            ReleaseFillTexture();
            ReleaseRingTexture();
            _sharedTextureOwner = null;
        }

        void ReleaseFillTexture()
        {
            if (_sharedTexture != null)
                _sharedTexture.Dispose();
            _sharedTexture = null;
        }

        void ReleaseRingTexture()
        {
            if (_ringTexture != null)
                _ringTexture.Dispose();
            _ringTexture = null;
            _ringTextureOwner = null;
        }

        void DisposeOwnedTexture()
        {
            if (_ownedTexture != null)
                _ownedTexture.Dispose();
            _ownedTexture = null;
            _ownedTextureFactory = null;
        }

        public override void Dispose()
        {
            DisposeTexture();
            base.Dispose();
        }
    }
}
