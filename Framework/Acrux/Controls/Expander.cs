using System;
using Acrux.Animation;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Which way an <see cref="Expander"/>'s content unfolds from its header.</summary>
    public enum ExpandDirection
    {
        Down,
        Up,
        Left,
        Right
    }

    /// <summary>
    /// Expander: a header that folds its content away, as Avalonia's. The theme's ControlTemplate presents the header in
    /// PART_ToggleButton (a <see cref="ToggleButton"/> whose checked state follows <see cref="IsExpanded"/>) and the
    /// content in PART_ContentPresenter, hidden while collapsed. Expanding and Collapsing can be cancelled; with a
    /// <see cref="ContentTransition"/> the content slides open and shut over its duration. Pseudo-classes: :expanded,
    /// and :down, :up, :left or :right by <see cref="ExpandDirection"/>.
    /// </summary>
    public class Expander : TemplatedControl
    {
        static Expander() { }

        public static readonly StyledProperty<PageSlide> ContentTransitionProperty =
            StyledProperty.Register<Expander, PageSlide>(nameof(ContentTransition), null, UiInvalidation.None);
        public static readonly StyledProperty<ExpandDirection> ExpandDirectionProperty =
            StyledProperty.Register<Expander, ExpandDirection>(nameof(ExpandDirection), ExpandDirection.Down,
                UiInvalidation.Style | UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsExpandedProperty =
            StyledProperty.Register<Expander, bool>(nameof(IsExpanded), false, UiInvalidation.Style | UiInvalidation.Measure);
        public static readonly StyledProperty<object> HeaderProperty =
            StyledProperty.Register<Expander, object>(nameof(Header), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> HeaderTemplateProperty =
            StyledProperty.Register<Expander, IDataTemplate>(nameof(HeaderTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<Expander, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<Expander, HorizontalAlignment>(nameof(HorizontalContentAlignment),
                HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<Expander, VerticalAlignment>(nameof(VerticalContentAlignment),
                VerticalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<Expander, BackgroundBrush>(nameof(Background), null, UiInvalidation.Render);
        public static readonly StyledProperty<Color> ForegroundProperty =
            StyledProperty.Register<Expander, Color>(nameof(Foreground), Color.White, UiInvalidation.Render);
        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<Expander, Color>(nameof(BorderBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<Expander, Vector4>(nameof(BorderThickness), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<Expander, Vector4>(nameof(CornerRadius), Vector4.Zero, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<Expander, Vector4>(nameof(Padding), Vector4.Zero, UiInvalidation.Measure);

        public static readonly RoutedEvent<RoutedEventArgs> CollapsedEvent =
            RoutedEvent.Register<Expander, RoutedEventArgs>(nameof(Collapsed), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<CancelRoutedEventArgs> CollapsingEvent =
            RoutedEvent.Register<Expander, CancelRoutedEventArgs>(nameof(Collapsing), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> ExpandedEvent =
            RoutedEvent.Register<Expander, RoutedEventArgs>(nameof(Expanded), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<CancelRoutedEventArgs> ExpandingEvent =
            RoutedEvent.Register<Expander, CancelRoutedEventArgs>(nameof(Expanding), RoutingStrategies.Bubble);

        object _content;
        // The visuals shown for Header and Content: the value itself when it is a visual, else built by the template
        // (or a TextBlock, for content; a text header is drawn by the toggle button).
        VisualElement _headerVisual;
        VisualElement _contentVisual;
        bool _ownsHeaderVisual;
        bool _ownsContentVisual;
        ToggleButton _toggle;
        Decorator _presenter;
        bool _coercing;
        // Whether the content visual itself was hidden (before a template supplied the presenter to hide instead).
        bool _hidContent;
        bool _syncingToggle;
        // How much of the content shows, 0 to 1, while ContentTransition plays; 1 otherwise.
        float _reveal = 1f;
        AnimationHandle _transition;

        public Expander()
        {
            UpdateDirectionClasses();
        }

        /// <summary>The header: a visual, or any value shown as text (through HeaderTemplate when set).</summary>
        public object Header
        {
            get { return GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }

        /// <summary>Builds the header's visual from Header when Header is not a visual.</summary>
        public IDataTemplate HeaderTemplate
        {
            get { return GetValue(HeaderTemplateProperty); }
            set { SetValue(HeaderTemplateProperty, value); }
        }

        /// <summary>The content shown while expanded: a visual, or any value shown as text (through ContentTemplate when set).</summary>
        public object Content
        {
            get { return _content; }
            set
            {
                if (ReferenceEquals(_content, value))
                    return;
                _content = value;
                UpdateContent();
            }
        }

        /// <summary>Builds the content's visual from Content when Content is not a visual.</summary>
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

        /// <summary>
        /// Slides the content open and shut over its Duration (its Orientation is ignored: the content unfolds along
        /// ExpandDirection). Null shows and hides it at once.
        /// </summary>
        public PageSlide ContentTransition
        {
            get { return GetValue(ContentTransitionProperty); }
            set { SetValue(ContentTransitionProperty, value); }
        }

        /// <summary>Which way the content unfolds from the header.</summary>
        public ExpandDirection ExpandDirection
        {
            get { return GetValue(ExpandDirectionProperty); }
            set { SetValue(ExpandDirectionProperty, value); }
        }

        /// <summary>Whether the content shows. Expanding and Collapsing handlers can cancel a change.</summary>
        public bool IsExpanded
        {
            get { return GetValue(IsExpandedProperty); }
            set
            {
                if (value == IsExpanded)
                    return;
                bool coerced = OnCoerceIsExpanded(value);
                if (coerced == IsExpanded)
                {
                    SyncToggle();
                    return;
                }
                _coercing = true;
                try
                {
                    SetValue(IsExpandedProperty, coerced);
                }
                finally
                {
                    _coercing = false;
                }
            }
        }

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public Color Foreground
        {
            get { return GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, Vector4.Max(value, Vector4.Zero)); }
        }

        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }

        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        /// <summary>Raised after the content folded away.</summary>
        public event Action<object, RoutedEventArgs> Collapsed;
        /// <summary>Raised before the content folds away; set Cancel to keep it.</summary>
        public event Action<object, CancelRoutedEventArgs> Collapsing;
        /// <summary>Raised after the content unfolded.</summary>
        public event Action<object, RoutedEventArgs> Expanded;
        /// <summary>Raised before the content unfolds; set Cancel to keep it folded.</summary>
        public event Action<object, CancelRoutedEventArgs> Expanding;

        protected virtual void OnCollapsed(RoutedEventArgs eventArgs)
        {
            Action<object, RoutedEventArgs> handler = Collapsed;
            if (handler != null)
                handler(this, eventArgs);
            CollapsedEvent.RaiseClassHandlers(this, eventArgs);
        }

        protected virtual void OnCollapsing(CancelRoutedEventArgs eventArgs)
        {
            Action<object, CancelRoutedEventArgs> handler = Collapsing;
            if (handler != null)
                handler(this, eventArgs);
            CollapsingEvent.RaiseClassHandlers(this, eventArgs);
        }

        protected virtual void OnExpanded(RoutedEventArgs eventArgs)
        {
            Action<object, RoutedEventArgs> handler = Expanded;
            if (handler != null)
                handler(this, eventArgs);
            ExpandedEvent.RaiseClassHandlers(this, eventArgs);
        }

        protected virtual void OnExpanding(CancelRoutedEventArgs eventArgs)
        {
            Action<object, CancelRoutedEventArgs> handler = Expanding;
            if (handler != null)
                handler(this, eventArgs);
            ExpandingEvent.RaiseClassHandlers(this, eventArgs);
        }

        /// <summary>
        /// Decides the IsExpanded a change asks for: raises Expanding (or Collapsing) and keeps the current value when a
        /// handler cancels it.
        /// </summary>
        protected virtual bool OnCoerceIsExpanded(bool value)
        {
            CancelRoutedEventArgs e;
            if (value)
            {
                e = new CancelRoutedEventArgs(ExpandingEvent, this);
                OnExpanding(e);
            }
            else
            {
                e = new CancelRoutedEventArgs(CollapsingEvent, this);
                OnCollapsing(e);
            }
            return e.Cancel ? !value : value;
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (ReferenceEquals(property, IsExpandedProperty))
                IsExpandedChanged();
            else if (ReferenceEquals(property, ExpandDirectionProperty))
                UpdateDirectionClasses();
            else if (ReferenceEquals(property, HeaderProperty) || ReferenceEquals(property, HeaderTemplateProperty))
                UpdateHeader();
            else if (ReferenceEquals(property, ContentTemplateProperty))
                UpdateContent();
            else if (ReferenceEquals(property, ForegroundProperty))
                ApplyForeground();
            else if (ReferenceEquals(property, HorizontalContentAlignmentProperty) ||
                     ReferenceEquals(property, VerticalContentAlignmentProperty))
                ApplyContentAlignment();
        }

        void IsExpandedChanged()
        {
            bool expanded = GetValue(IsExpandedProperty);
            // Set without the CLR setter (a style, a binding): still coerced, after the fact.
            if (!_coercing)
            {
                bool coerced;
                _coercing = true;
                try
                {
                    coerced = OnCoerceIsExpanded(expanded);
                    if (coerced != expanded)
                    {
                        SetValue(IsExpandedProperty, coerced);
                        SyncToggle();
                        return;
                    }
                }
                finally
                {
                    _coercing = false;
                }
            }
            SyncToggle();
            StartTransition(expanded);
            ShowContent();
            if (expanded)
                OnExpanded(new RoutedEventArgs(ExpandedEvent, this));
            else
                OnCollapsed(new RoutedEventArgs(CollapsedEvent, this));
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(":expanded", IsExpanded);
            UpdateDirectionClasses();
        }

        void UpdateDirectionClasses()
        {
            ExpandDirection direction = ExpandDirection;
            PseudoClasses.Set(":down", direction == ExpandDirection.Down);
            PseudoClasses.Set(":up", direction == ExpandDirection.Up);
            PseudoClasses.Set(":left", direction == ExpandDirection.Left);
            PseudoClasses.Set(":right", direction == ExpandDirection.Right);
        }

        // ---------------------------------------------------------------- transition

        bool Vertical => ExpandDirection == ExpandDirection.Down || ExpandDirection == ExpandDirection.Up;

        void StartTransition(bool expanding)
        {
            PageSlide transition = ContentTransition;
            int frames = transition == null ? 0 : transition.Frames;
            if (_transition != null)
                this.CancelAnimations();
            _transition = null;
            if (frames <= 0 || AnimationController == null || _presenter == null)
            {
                _reveal = 1f;
                return;
            }
            if (expanding && !(_reveal < 1f))
                _reveal = 0f;
            _transition = this.RunAnimation(
                "ExpanderContent",
                AnimationConflict.Replace,
                new Keyframe(() => _reveal, value =>
                {
                    _reveal = value;
                    Invalidate(UiInvalidation.Measure);
                }, expanding ? 1f : 0f, frames, EasingMode.EaseInOutCubic),
                new ActionKeyframe(() =>
                {
                    _transition = null;
                    _reveal = 1f;
                    ShowContent();
                    Invalidate(UiInvalidation.Measure);
                }, false));
        }

        bool IsTransitioning => _transition != null && _transition.IsRunning;

        // The content shows while expanded, and while it slides shut.
        void ShowContent()
        {
            bool visible = IsExpanded || IsTransitioning;
            if (_hidContent && _contentVisual != null && (_presenter != null || visible))
            {
                _contentVisual.Visible = true;
                _hidContent = false;
            }
            if (_presenter != null)
                _presenter.Visible = visible;
            else if (_contentVisual != null && !visible && _contentVisual.Visible)
            {
                _contentVisual.Visible = false;
                _hidContent = true;
            }
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            VisualElement root = TemplateRoot;
            if (root == null)
            {
                if (_contentVisual == null || !_contentVisual.Visible)
                    return Vector2.Zero;
                return _contentVisual.Measure(availableSize);
            }
            Vector2 full = root.Measure(availableSize);
            if (!IsTransitioning || _presenter == null || !_presenter.Visible)
                return full;
            // Mid-transition the control is as big as the header and the revealed share of the content.
            Vector2 content = _presenter.DesiredSize;
            float hidden = (1f - _reveal) * (Vertical ? content.Y : content.X);
            return Vertical ? new Vector2(full.X, Math.Max(0f, full.Y - hidden)) : new Vector2(Math.Max(0f, full.X - hidden), full.Y);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            VisualElement root = TemplateRoot;
            if (root == null)
            {
                if (_contentVisual != null && _contentVisual.Visible)
                    _contentVisual.ArrangeInSlot(bounds);
                return;
            }
            if (!IsTransitioning || _presenter == null)
            {
                ArrangeTemplate(bounds);
                return;
            }
            // The template keeps its full size, the header fixed and the content cut where the control ends.
            Vector2 full = root.DesiredSize;
            RectangleF slot = bounds;
            if (Vertical)
            {
                float missing = Math.Max(0f, full.Y - bounds.Height);
                slot = new RectangleF(bounds.X, ExpandDirection == ExpandDirection.Up ? bounds.Y - missing : bounds.Y,
                    bounds.Width, bounds.Height + missing);
            }
            else
            {
                float missing = Math.Max(0f, full.X - bounds.Width);
                slot = new RectangleF(ExpandDirection == ExpandDirection.Left ? bounds.X - missing : bounds.X, bounds.Y,
                    bounds.Width + missing, bounds.Height);
            }
            root.ArrangeInSlot(slot);
        }

        protected override IDisposable BeginChildDraw(RenderContext context, VisualElement child)
        {
            return IsTransitioning ? context.PushClip(Bounds) : null;
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return false;
        }

        // ---------------------------------------------------------------- header and content

        void UpdateHeader()
        {
            object header = Header;
            VisualElement visual = header as VisualElement;
            bool owns = false;
            IDataTemplate template = header == null || visual != null ? null : this.FindDataTemplate(header, HeaderTemplate) ?? HeaderTemplate;
            if (visual == null && header != null && template != null)
            {
                visual = template.Build(header);
                owns = true;
            }
            if (_ownsHeaderVisual && _headerVisual != null && !ReferenceEquals(_headerVisual, visual))
            {
                if (_toggle != null && ReferenceEquals(_toggle.Content, _headerVisual))
                    _toggle.Content = null;
                _headerVisual.Dispose();
            }
            _headerVisual = visual;
            _ownsHeaderVisual = owns;
            ApplyHeader();
        }

        void ApplyHeader()
        {
            if (_toggle == null)
                return;
            // A text header is the toggle button's own text, drawn in its foreground.
            object header = Header;
            _toggle.Content = _headerVisual ?? (header == null ? null : (object)header.ToString());
        }

        void UpdateContent()
        {
            VisualElement visual = _content as VisualElement;
            bool owns = false;
            if (visual == null && _content != null)
            {
                IDataTemplate used;
                visual = DataTemplateExtensions.BuildContent(this, _content, ContentTemplate, out used);
                owns = true;
            }
            SetContentVisual(visual, owns);
        }

        void SetContentVisual(VisualElement visual, bool owns)
        {
            VisualElement previous = _contentVisual;
            if (ReferenceEquals(previous, visual))
                return;
            _contentVisual = null;
            if (previous != null)
            {
                if (_presenter != null && ReferenceEquals(_presenter.Child, previous))
                    _presenter.Child = null;
                else if (ReferenceEquals(previous.Parent, this))
                    base.RemoveChild(previous);
                if (_ownsContentVisual)
                    previous.Dispose();
            }
            if (_hidContent && previous != null)
                previous.Visible = true;
            _hidContent = false;
            _contentVisual = visual;
            _ownsContentVisual = owns;
            if (visual != null)
            {
                if (_presenter != null)
                    _presenter.Child = visual;
                else
                    base.AddChild(visual);
            }
            ApplyForeground();
            ShowContent();
            Invalidate(UiInvalidation.Measure);
        }

        void ApplyForeground()
        {
            var text = _ownsContentVisual ? _contentVisual as TextBlock : null;
            if (text != null && ContentTemplate == null)
                text.Foreground = Foreground;
        }

        void ApplyContentAlignment()
        {
            var presenter = _presenter as ContentPresenter;
            if (presenter == null)
                return;
            presenter.HorizontalContentAlignment = HorizontalContentAlignment;
            presenter.VerticalContentAlignment = VerticalContentAlignment;
        }

        // ---------------------------------------------------------------- template

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _toggle = GetTemplateChild<ToggleButton>("PART_ToggleButton");
            _presenter = GetTemplateChild<Decorator>("PART_ContentPresenter");
            if (_toggle != null)
            {
                _toggle.IsCheckedChanged += OnToggleChanged;
                ApplyHeader();
                SyncToggle();
            }
            if (_presenter != null && _contentVisual != null)
            {
                VisualElement content = _contentVisual;
                if (ReferenceEquals(content.Parent, this))
                    base.RemoveChild(content);
                _presenter.Child = content;
            }
            ApplyContentAlignment();
            ShowContent();
        }

        protected override void OnTemplateChanging()
        {
            if (_toggle != null)
            {
                _toggle.IsCheckedChanged -= OnToggleChanged;
                if (_headerVisual != null && ReferenceEquals(_toggle.Content, _headerVisual))
                    _toggle.Content = null;
            }
            if (_presenter != null && _contentVisual != null && ReferenceEquals(_presenter.Child, _contentVisual))
                _presenter.Child = null;
            _toggle = null;
            _presenter = null;
            base.OnTemplateChanging();
        }

        void OnToggleChanged(object sender, RoutedEventArgs e)
        {
            if (_syncingToggle || _toggle == null)
                return;
            IsExpanded = _toggle.IsChecked == true;
            SyncToggle();
        }

        void SyncToggle()
        {
            if (_toggle == null)
                return;
            bool expanded = GetValue(IsExpandedProperty);
            if (_toggle.IsChecked == expanded)
                return;
            _syncingToggle = true;
            try
            {
                _toggle.IsChecked = expanded;
            }
            finally
            {
                _syncingToggle = false;
            }
        }

        // A child added in markup is the content, as Avalonia's content property.
        protected override void ValidateChildForAdd(VisualElement child)
        {
            if (IsApplyingTemplate || ReferenceEquals(child, _contentVisual))
            {
                base.ValidateChildForAdd(child);
                return;
            }
            if (_contentVisual != null)
                throw new InvalidOperationException("Expander accepts a single content visual.");
            _content = child;
            _contentVisual = child;
            _ownsContentVisual = false;
            _hidContent = false;
            ShowContent();
        }

        public override bool RemoveChild(VisualElement child)
        {
            bool removed = base.RemoveChild(child);
            if (removed && ReferenceEquals(child, _contentVisual) && _presenter == null)
            {
                _contentVisual = null;
                _content = null;
            }
            return removed;
        }

        public override void ClearChildren()
        {
            Content = null;
        }

        public override void Dispose()
        {
            Collapsed = null;
            Collapsing = null;
            Expanded = null;
            Expanding = null;
            base.Dispose();
        }
    }
}
