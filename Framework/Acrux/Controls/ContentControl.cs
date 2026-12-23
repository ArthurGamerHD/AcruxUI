using System;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>
    /// Avalonia's ContentControl: shows one Content. A visual is hosted as is; any other value is built through
    /// <see cref="ContentTemplate"/>, else the first matching template of <see cref="Control.DataTemplates"/> up the tree
    /// (so a view model picks its view), else shown as text. A built view takes the value as its DataContext.
    /// </summary>
    public class ContentControl : Decorator
    {
        public static readonly StyledProperty<object> ContentProperty =
            StyledProperty.Register<ContentControl, object>(nameof(Content), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<ContentControl, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<ContentControl, HorizontalAlignment>(
                nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<ContentControl, VerticalAlignment>(
                nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

        readonly ContentSlot _slot;

        public ContentControl()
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
                _slot.Changed(Content);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            _slot.Ensure(Content, ContentTemplate);
            return base.MeasureOverride(availableSize);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ContentSlot.ArrangeAligned(Child, bounds, Padding, HorizontalContentAlignment, VerticalContentAlignment);
            ArrangeTemplate(bounds);
        }
    }

    // The visual a content host shows for its Content, kept in step: a visual content goes in at once (so it has its
    // parent straight away); a value is built at measure, when the host's ancestors (and their DataTemplates) are known,
    // and rebuilt when the template that applies changes.
    internal sealed class ContentSlot
    {
        readonly Control _host;
        readonly Action<VisualElement> _setChild;
        readonly Func<VisualElement> _getChild;
        // The visual this slot put in (a visual content or a built one), so a child added otherwise is left alone.
        VisualElement _hosted;
        bool _ownsHosted;
        object _builtFor;
        IDataTemplate _builtWith;
        bool _dirty = true;

        public ContentSlot(Control host, Action<VisualElement> setChild, Func<VisualElement> getChild)
        {
            _host = host;
            _setChild = setChild;
            _getChild = getChild;
        }

        // The TextBlock built for a value no template applies to (shown as text), else null.
        public Acrux.Controls.TextBlock TextHost { get; private set; }

        public void Changed(object content)
        {
            _dirty = true;
            var visual = content as VisualElement;
            if (visual != null || content == null)
                Host(visual, false);
        }

        public void Ensure(object content, IDataTemplate template)
        {
            if (content == null || content is VisualElement)
            {
                if (_dirty)
                    Host(content as VisualElement, false);
                _dirty = false;
                return;
            }
            IDataTemplate applies = template ?? _host.FindDataTemplate(content);
            if (!_dirty && ReferenceEquals(content, _builtFor) && ReferenceEquals(applies, _builtWith) && _hosted != null)
                return;
            IDataTemplate used;
            VisualElement built = DataTemplateExtensions.BuildContent(_host, content, applies, out used);
            TextHost = used == null ? built as Acrux.Controls.TextBlock : null;
            _builtFor = content;
            _builtWith = applies;
            _dirty = false;
            Host(built, true);
        }

        void Host(VisualElement visual, bool owns)
        {
            VisualElement previous = _hosted;
            bool ownedPrevious = _ownsHosted;
            if (ReferenceEquals(previous, visual))
                return;
            if (visual == null && previous == null)
                return;
            _hosted = visual;
            _ownsHosted = owns;
            if (visual != null || ReferenceEquals(_getChild(), previous))
                _setChild(visual);
            if (!owns)
            {
                _builtFor = null;
                _builtWith = null;
                TextHost = null;
            }
            if (ownedPrevious && previous != null)
                previous.Dispose();
        }

        public static void ArrangeAligned(VisualElement child, RectangleF bounds, Vector4 padding,
            HorizontalAlignment horizontal, VerticalAlignment vertical)
        {
            if (child == null || !child.Visible)
                return;
            float left = bounds.X + Math.Max(0f, padding.X);
            float top = bounds.Y + Math.Max(0f, padding.Y);
            float width = Math.Max(0f, bounds.Right - Math.Max(0f, padding.Z) - left);
            float height = Math.Max(0f, bounds.Bottom - Math.Max(0f, padding.W) - top);
            float childWidth = horizontal == HorizontalAlignment.Stretch ? width : Math.Min(width, child.DesiredSize.X);
            float childHeight = vertical == VerticalAlignment.Stretch ? height : Math.Min(height, child.DesiredSize.Y);
            float x = horizontal == HorizontalAlignment.Center ? left + (width - childWidth) * 0.5f
                : horizontal == HorizontalAlignment.Right ? left + width - childWidth
                : left;
            float y = vertical == VerticalAlignment.Center ? top + (height - childHeight) * 0.5f
                : vertical == VerticalAlignment.Bottom ? top + height - childHeight
                : top;
            child.ArrangeInSlot(new RectangleF(x, y, childWidth, childHeight));
        }
    }
}
