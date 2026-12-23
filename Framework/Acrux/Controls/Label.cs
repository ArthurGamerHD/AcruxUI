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
