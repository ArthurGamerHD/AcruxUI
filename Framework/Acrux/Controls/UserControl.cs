using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// A reusable view whose single content tree is normally supplied by generated XML initialization code. As
    /// Avalonia's ContentControl, a value Content is built through <see cref="ContentTemplate"/> or a DataTemplate up
    /// the tree.
    /// </summary>
    public class UserControl : Decorator
    {
        public static readonly StyledProperty<object> ContentProperty =
            StyledProperty.Register<UserControl, object>(nameof(Content), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<UserControl, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<UserControl, HorizontalAlignment>(
                nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<UserControl, VerticalAlignment>(
                nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

        readonly ContentSlot _slot;

        public UserControl()
        {
            _slot = new ContentSlot(this, visual => Child = visual, () => Child);
        }

        /// <summary>The view's content: a visual, or a value shown through its template. A Child set directly is
        /// returned while no Content is set.</summary>
        public object Content
        {
            get { return GetValue(ContentProperty) ?? Child; }
            set { SetValue(ContentProperty, value); }
        }

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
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

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ContentProperty || property == ContentTemplateProperty)
                _slot.Changed(GetValue(ContentProperty));
        }

        // Builds a value Content, once the ancestors' DataTemplates are known.
        internal void EnsureContent()
        {
            object content = GetValue(ContentProperty);
            if (content != null)
                _slot.Ensure(content, ContentTemplate);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            EnsureContent();
            return base.MeasureOverride(availableSize);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            if (HorizontalContentAlignment == HorizontalAlignment.Stretch && VerticalContentAlignment == VerticalAlignment.Stretch)
            {
                base.ArrangeChildren(bounds);
                return;
            }
            ContentSlot.ArrangeAligned(Child, bounds, GetLayoutPadding(), HorizontalContentAlignment, VerticalContentAlignment);
            ArrangeTemplate(bounds);
        }
    }
}
