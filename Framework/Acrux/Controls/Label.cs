using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Controls.Documents;
using Acrux.Styling;
using System;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>A text label; clicking it gives keyboard focus to its <see cref="Target"/>, as Avalonia's Label.</summary>
    public sealed class Label : TextBlock
    {
        static Label() { }

        public static readonly StyledProperty<VisualElement> TargetProperty =
            StyledProperty.Register<Label, VisualElement>(nameof(Target), null, UiInvalidation.None);

        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<Label, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<Label, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Render);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<Label, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Render);

        object _content;
        VisualElement _shown;
        IDataTemplate _builtWith;
        bool _builtOwned, _contentDirty;

        /// <summary>ContentControl.Content: text is shown as the label's text; a visual is shown inline; another value
        /// through ContentTemplate or a matching DataTemplate up the tree, else as text. Text set on its own is returned
        /// while no Content is set.</summary>
        public object Content
        {
            get { return _content ?? Text; }
            set
            {
                _content = value;
                _contentDirty = true;
                Present(false);
                Invalidate(UiInvalidation.Measure);
            }
        }

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }

        /// <summary>Where the content sits across the label (Stretch: as TextAlignment says).</summary>
        public HorizontalAlignment HorizontalContentAlignment
        {
            get { return GetValue(HorizontalContentAlignmentProperty); }
            set { SetValue(HorizontalContentAlignmentProperty, value); }
        }

        /// <summary>Where the content sits down the label (Stretch: centered, as a TextBlock).</summary>
        public VerticalAlignment VerticalContentAlignment
        {
            get { return GetValue(VerticalContentAlignmentProperty); }
            set { SetValue(VerticalContentAlignmentProperty, value); }
        }

        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<Label, Color>(nameof(BorderBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<Label, Vector4>(nameof(BorderThickness), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<Label, Vector4>(nameof(CornerRadius), Vector4.Zero, UiInvalidation.Render);

        /// <summary>TemplatedControl.BorderBrush: the color of the label's border.</summary>
        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        /// <summary>TemplatedControl.BorderThickness: the label's border, inside its bounds (the text moves in by it).</summary>
        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, value); }
        }

        /// <summary>TemplatedControl.CornerRadius: rounds the label's background and border.</summary>
        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }

        // Draws the background and border when either is shaped (a border, rounded corners).
        Border _chrome;

        bool HasChrome => BorderThickness != Vector4.Zero || CornerRadius != Vector4.Zero;

        internal override Vector4 TextInset => base.TextInset + Vector4.Max(Vector4.Zero, BorderThickness);

        internal override bool DrawsTextBackground => !HasChrome;

        protected override void DrawSelf(Acrux.Rendering.RenderContext context)
        {
            if (HasChrome)
            {
                if (_chrome == null)
                    _chrome = new Border();
                _chrome.Background = Background;
                _chrome.BorderBrush = BorderBrush;
                _chrome.BorderThickness = BorderThickness;
                _chrome.CornerRadius = CornerRadius;
                if (!ReferenceEquals(_chrome.AttachedTextMetrics, AttachedTextMetrics))
                    _chrome.AttachTextMetrics(AttachedTextMetrics);
                _chrome.Measure(Bounds.Size);
                _chrome.Arrange(Bounds);
                _chrome.DrawTree(context);
            }
            base.DrawSelf(context);
        }

        internal override HorizontalAlignment DrawnTextAlignment =>
            HorizontalContentAlignment == HorizontalAlignment.Stretch ? base.DrawnTextAlignment : HorizontalContentAlignment;

        internal override VerticalAlignment DrawnVerticalAlignment =>
            VerticalContentAlignment == VerticalAlignment.Stretch ? base.DrawnVerticalAlignment : VerticalContentAlignment;

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ContentTemplateProperty)
            {
                _contentDirty = true;
                Invalidate(UiInvalidation.Measure);
            }
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            Present(true);
            return base.MeasureOverride(availableSize);
        }

        // Shows the content: a visual inline, a value through its template (looked up at measure, once the ancestors
        // are known), else as text.
        void Present(bool measuring)
        {
            object value = _content;
            var visual = value as VisualElement;
            IDataTemplate template = null;
            if (visual == null && value != null)
            {
                template = ContentTemplate;
                if (template == null && measuring && !(value is string))
                    template = this.FindDataTemplate(value);
            }
            if (!_contentDirty && ReferenceEquals(template, _builtWith))
                return;
            if (visual == null && template == null && !measuring && value != null && !(value is string) && ContentTemplate == null)
            {
                // Measure looks the template up; text until then.
                ShowText(value.ToString());
                return;
            }
            _contentDirty = false;
            _builtWith = template;
            if (visual != null)
                ShowVisual(visual, false);
            else if (template != null)
            {
                IDataTemplate used;
                ShowVisual(DataTemplateExtensions.BuildContent(this, value, template, out used), true);
            }
            else
                ShowText(value == null ? null : value.ToString());
        }

        void ShowText(string text)
        {
            ReleaseShown();
            Text = text;
        }

        void ShowVisual(VisualElement visual, bool owned)
        {
            if (ReferenceEquals(visual, _shown))
                return;
            ReleaseShown();
            Text = null;
            _shown = visual;
            _builtOwned = owned;
            Inlines.Add(new InlineUIContainer(visual));
            InvalidateInlines();
        }

        void ReleaseShown()
        {
            if (_shown == null)
                return;
            VisualElement shown = _shown;
            _shown = null;
            Inlines.Clear();
            InvalidateInlines();
            if (_builtOwned)
                shown.Dispose();
        }

        /// <summary>The control a click on the label focuses (a TextBox it names, for instance).</summary>
        public VisualElement Target
        {
            get { return GetValue(TargetProperty); }
            set { SetValue(TargetProperty, value); }
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return Target != null || base.HitTestSelf(point);
        }

        internal override void PointerPressedCore(Vector2 point)
        {
            base.PointerPressedCore(point);
            VisualElement target = Target;
            if (target != null && target.IsEffectivelyEnabled)
                target.Focus();
        }
    }
}
