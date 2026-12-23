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
