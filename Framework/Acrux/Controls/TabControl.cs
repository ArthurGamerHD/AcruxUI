using System;
using System.Collections.Generic;
using Acrux.Animation;
using Acrux.Controls.Primitives;
using Acrux.Core;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Core.PropertySystem;
using Acrux.Interactivity;
using Acrux.Layout;
using Acrux.Media;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Avalonia's Dock: a side of a container.</summary>
    public enum Dock
    {
        Left,
        Bottom,
        Right,
        Top
    }

    /// <summary>
    /// TabControl with the strip on one side (<see cref="TabStripPlacement"/>, the top by default): each item gets a <see cref="TabItem"/> container whose header is the
    /// item (or its <see cref="ItemsControl.ItemTemplate"/>), and the selected item is shown below through
    /// <see cref="ContentTemplate"/>. A tab is always selected while there are items. Tabs stay on one line: when they
    /// overflow, the strip scrolls and arrow buttons appear on each side, and the selected tab is kept in view.
    /// </summary>
    public class TabControl : ItemsControl
    {
        static TabControl() { }

        public static readonly StyledProperty<int> SelectedIndexProperty =
            StyledProperty.Register<TabControl, int>(nameof(SelectedIndex), -1, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<TabControl, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.Measure);
        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =

            TemplatedControl.BackgroundProperty.AddOwner<TabControl>(new SolidColorBrush(Color.Transparent), UiInvalidation.Render);
        public new static readonly StyledProperty<Color> BorderBrushProperty =

            TemplatedControl.BorderBrushProperty.AddOwner<TabControl>(Color.Transparent, UiInvalidation.Render);
        public new static readonly StyledProperty<Vector4> BorderThicknessProperty =

            TemplatedControl.BorderThicknessProperty.AddOwner<TabControl>(Vector4.Zero, UiInvalidation.Measure);
        public new static readonly StyledProperty<Vector4> PaddingProperty =

            TemplatedControl.PaddingProperty.AddOwner<TabControl>(Vector4.Zero, UiInvalidation.Measure);
        public new static readonly StyledProperty<float> FontSizeProperty =

            TemplatedControl.FontSizeProperty.AddOwner<TabControl>(float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<Dock> TabStripPlacementProperty =
            StyledProperty.Register<TabControl, Dock>(nameof(TabStripPlacement), Dock.Top, UiInvalidation.Measure);
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<TabControl, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<TabControl, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);
        public static readonly StyledProperty<PageSlide> PageTransitionProperty =
            StyledProperty.Register<TabControl, PageSlide>(nameof(PageTransition), null, UiInvalidation.None);

        readonly ScrollViewer _strip = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        readonly RepeatButton _scrollLeft = CreateScrollButton("M7 1 L2 6 L7 11");
        readonly RepeatButton _scrollRight = CreateScrollButton("M1 1 L6 6 L1 11");
        readonly ContentPresenter _contentHost;
        // The page sliding out during a PageTransition, and the slide's progress (0: old page, 1: new page).
        readonly ContentPresenter _outgoing = new ContentPresenter { Visible = false };
        float _slide = 1f;
        int _slideDirection;
        int _previousIndex = -1;
        IDataTemplate _selectedContentTemplate;
        object _selectedContent;
        IDataTemplate _appliedContentTemplate;
        RectangleF _contentBounds;
        bool _bringSelectedIntoView = true;

        public TabControl()
        {
            AddChild(_scrollLeft);
            AddChild(_scrollRight);
            _scrollLeft.Clicked = () => ScrollTabs(-1);
            _scrollRight.Clicked = () => ScrollTabs(1);
            _strip.ScrollChanged = _ => UpdateScrollButtons();
            _contentHost = AddChild(new ContentPresenter());
            AddChild(_outgoing);
        }

        /// <summary>The side the tab strip is on. Left and Right stack the tabs vertically (scrolled by the wheel when
        /// they overflow).</summary>
        public Dock TabStripPlacement
        {
            get { return GetValue(TabStripPlacementProperty); }
            set { SetValue(TabStripPlacementProperty, value); }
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

        /// <summary>Slides the new page in (and the old one out) when the selection changes; its Orientation picks
        /// the axis. Null switches at once.</summary>
        public PageSlide PageTransition
        {
            get { return GetValue(PageTransitionProperty); }
            set { SetValue(PageTransitionProperty, value); }
        }

        /// <summary>The template the selected content was built with (ContentTemplate, or the DataTemplates entry that
        /// matched); null when it is a visual or shown as text.</summary>
        public IDataTemplate SelectedContentTemplate => _selectedContentTemplate;

        bool VerticalStrip => TabStripPlacement == Dock.Left || TabStripPlacement == Dock.Right;

        public int SelectedIndex
        {
            get { return GetValue(SelectedIndexProperty); }
            set { SetValue(SelectedIndexProperty, value); }
        }

        public object SelectedItem
        {
            get
            {
                int index = SelectedIndex;
                return index >= 0 && index < ItemCount ? GetItemAt(index) : null;
            }
            set { SelectedIndex = value == null ? -1 : IndexOfItem(value); }
        }

        public static readonly StyledProperty<object> SelectedValueProperty =
            StyledProperty.Register<TabControl, object>(nameof(SelectedValue), null);
        public static readonly RoutedEvent<SelectionChangedEventArgs> SelectionChangedEvent =
            RoutedEvent.Register<TabControl, SelectionChangedEventArgs>(nameof(SelectionChanged), RoutingStrategies.Bubble);

        /// <summary>SelectingItemsControl.SelectedValue: the selected item (Acrux has no SelectedValueBinding yet);
        /// setting it selects the item equal to it.</summary>
        public object SelectedValue
        {
            get { return GetValue(SelectedValueProperty); }
            set { SetValue(SelectedValueProperty, value); }
        }

        /// <summary>The selected item changed (by the user or by code).</summary>
        public event Action<object, SelectionChangedEventArgs> SelectionChanged;

        object _reportedItem;
        bool _syncingValue;

        // After SelectedIndex changed: SelectedValue follows, and SelectionChanged reports the change.
        void SelectedIndexChanged()
        {
            int index = SelectedIndex;
            object item = index >= 0 && index < ItemCount ? GetItemAt(index) : null;
            _syncingValue = true;
            try { SetValue(SelectedValueProperty, item); }
            finally { _syncingValue = false; }
            object previous = _reportedItem;
            if (ReferenceEquals(previous, item) || Equals(previous, item))
                return;
            _reportedItem = item;
            var e = new SelectionChangedEventArgs(SelectionChangedEvent,
                previous == null ? new object[0] : new[] { previous }, item == null ? new object[0] : new[] { item }) { Source = this };
            Action<object, SelectionChangedEventArgs> handler = SelectionChanged;
            if (handler != null)
                handler(this, e);
            SelectionChangedEvent.RaiseClassHandlers(this, e);
        }

        void SelectedValueChanged()
        {
            if (_syncingValue)
                return;
            int index = IndexOfItem(SelectedValue);
            if (index >= 0 || SelectedValue == null)
                SelectedIndex = index;
            SelectedIndexChanged();
        }

        public static readonly StyledProperty<bool> WrapSelectionProperty =
            StyledProperty.Register<TabControl, bool>(nameof(WrapSelection), false);
        public static readonly StyledProperty<bool> AutoScrollToSelectedItemProperty =
            StyledProperty.Register<TabControl, bool>(nameof(AutoScrollToSelectedItem), true);

        public static readonly StyledProperty<bool> IsTextSearchEnabledProperty =
            StyledProperty.Register<TabControl, bool>(nameof(IsTextSearchEnabled), false);

        readonly TextSearchState _textSearch = new TextSearchState();

        /// <summary>SelectingItemsControl.IsTextSearchEnabled: typing on a focused tab selects the next tab whose
        /// header starts with the typed text (off by default, as Avalonia).</summary>
        public bool IsTextSearchEnabled
        {
            get { return GetValue(IsTextSearchEnabledProperty); }
            set { SetValue(IsTextSearchEnabledProperty, value); }
        }

        // From a focused tab: the typed characters, for text search. True when they selected a tab.
        internal bool SearchText(IEnumerable<char> typed)
        {
            if (!IsTextSearchEnabled || ItemCount == 0)
                return false;
            int found = _textSearch.Find(typed, ItemCount, i =>
            {
                var tab = GetContainerAt(i) as TabItem;
                object header = tab != null ? tab.Header : GetItemAt(i);
                var text = header as TextBlock;
                return text != null ? text.Text : header == null ? null : header.ToString();
            });
            if (found < 0)
                return false;
            SelectedIndex = found;
            VisualElement container = GetContainerAt(found);
            if (container != null)
                container.Focus();
            return true;
        }

        /// <summary>Whether the arrow keys go round from the last tab to the first, and back.</summary>
        public bool WrapSelection
        {
            get { return GetValue(WrapSelectionProperty); }
            set { SetValue(WrapSelectionProperty, value); }
        }

        /// <summary>Whether the tab strip scrolls to show a newly selected tab (true, as Avalonia).</summary>
        public bool AutoScrollToSelectedItem
        {
            get { return GetValue(AutoScrollToSelectedItemProperty); }
            set { SetValue(AutoScrollToSelectedItemProperty, value); }
        }

        public object SelectedContent => _selectedContent;

        public IDataTemplate ContentTemplate
        {
            get { return GetValue(ContentTemplateProperty); }
            set { SetValue(ContentTemplateProperty, value); }
        }






        protected override Panel CreateDefaultItemsPanel()
        {
            return new StackPanel { Orientation = StackOrientation.Horizontal };
        }

        protected override void AttachItemsPanel(Panel panel)
        {
            if (_strip.Parent == null)
                AddChild(_strip);
            _strip.Child = panel;
        }

        protected override void DetachItemsPanel(Panel panel)
        {
            if (ReferenceEquals(_strip.Child, panel))
                _strip.Child = null;
        }

        static RepeatButton CreateScrollButton(string glyph)
        {
            var button = new RepeatButton { StyleClass = "tab-scroll", Visible = false };
            button.AddChild(new Shapes.Path
            {
                Data = Geometry.Parse(glyph),
                Width = 8,
                Height = 12,
                StrokeThickness = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            return button;
        }

        protected override VisualElement CreateContainer(object item, VisualElement content)
        {
            var tab = new TabItem();
            tab.SetGeneratedHeader(content, ItemTemplate == null && content is TextBlock);
            return tab;
        }

        protected override void PrepareContainer(VisualElement container, VisualElement content, object item)
        {
            TabItem tab = container as TabItem;
            if (tab == null)
                return;
            tab.Header = item;
            tab.Content = item;
            tab.Owner = this;
            tab.TabStripPlacement = TabStripPlacement;
            if (!float.IsNaN(FontSize))
                tab.FontSize = FontSize;
        }

        protected override void OnItemsRefreshed()
        {
            int count = ItemCount;
            int index = SelectedIndex;
            if (count == 0)
                index = -1;
            else if (index < 0)
                index = 0;
            else if (index >= count)
                index = count - 1;
            if (index != SelectedIndex)
                SelectedIndex = index;
            else
            {
                SynchronizeSelection();
                SelectedIndexChanged();
            }
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == SelectedIndexProperty)
            {
                _bringSelectedIntoView = AutoScrollToSelectedItem;
                SynchronizeSelection();
                Invalidate(UiInvalidation.Arrange);
                SelectedIndexChanged();
            }
            else if (property == SelectedValueProperty)
                SelectedValueChanged();
            else if (property == ContentTemplateProperty)
                SynchronizeSelection();
            else if (property == TabStripPlacementProperty)
                ApplyPlacement();
            else if (property == HorizontalContentAlignmentProperty || property == VerticalContentAlignmentProperty)
            {
                _contentHost.HorizontalContentAlignment = HorizontalContentAlignment;
                _contentHost.VerticalContentAlignment = VerticalContentAlignment;
                _outgoing.HorizontalContentAlignment = HorizontalContentAlignment;
                _outgoing.VerticalContentAlignment = VerticalContentAlignment;
            }
            else if (property == FontSizeProperty && !float.IsNaN(FontSize))
                for (int i = 0; i < ItemCount; i++)
                {
                    TabItem tab = GetContainerAt(i) as TabItem;
                    if (tab != null)
                        tab.FontSize = FontSize;
                }
        }

        // The strip's orientation and scrolling follow the placement; tabs learn it for their looks.
        void ApplyPlacement()
        {
            bool vertical = VerticalStrip;
            _strip.HorizontalScrollBarVisibility = vertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
            _strip.VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
            var stack = ItemsPanelRoot as StackPanel;
            if (stack != null)
                stack.Orientation = vertical ? StackOrientation.Vertical : StackOrientation.Horizontal;
            for (int i = 0; i < ItemCount; i++)
            {
                TabItem tab = GetContainerAt(i) as TabItem;
                if (tab != null)
                    tab.TabStripPlacement = TabStripPlacement;
            }
            _bringSelectedIntoView = true;
            Invalidate(UiInvalidation.Measure);
        }

        // A tab's Content or ContentTemplate changed: the shown page follows if it is the selected tab's.
        internal void TabContentChanged(TabItem tab)
        {
            if (tab.IsSelected)
                SynchronizeSelection();
        }

        internal void Select(TabItem tab)
        {
            for (int i = 0; i < ItemCount; i++)
                if (ReferenceEquals(GetContainerAt(i), tab))
                {
                    SelectedIndex = i;
                    return;
                }
        }

        internal void MoveSelection(int direction)
        {
            int count = ItemCount;
            if (count <= 0)
                return;
            int next = SelectedIndex + direction;
            SelectedIndex = WrapSelection ? (next % count + count) % count : Math.Max(0, Math.Min(count - 1, next));
        }

        // Scrolls just far enough to fully show the next tab cut off on that side.
        void ScrollTabs(int direction)
        {
            float left = _strip.HorizontalOffset;
            float right = left + _strip.ViewportWidth;
            float origin = ItemsPanelRoot.Bounds.X;
            if (direction > 0)
            {
                for (int i = 0; i < ItemCount; i++)
                {
                    VisualElement tab = GetContainerAt(i);
                    if (tab != null && tab.Bounds.Right - origin > right + 0.5f)
                    {
                        _strip.Offset = new Vector2(tab.Bounds.Right - origin - _strip.ViewportWidth, 0f);
                        break;
                    }
                }
            }
            else
            {
                for (int i = ItemCount - 1; i >= 0; i--)
                {
                    VisualElement tab = GetContainerAt(i);
                    if (tab != null && tab.Bounds.X - origin < left - 0.5f)
                    {
                        _strip.Offset = new Vector2(tab.Bounds.X - origin, 0f);
                        break;
                    }
                }
            }
            UpdateScrollButtons();
        }

        void UpdateScrollButtons()
        {
            _scrollLeft.Enabled = _strip.HorizontalOffset > 0.5f;
            _scrollRight.Enabled = _strip.HorizontalOffset < _strip.MaxHorizontalOffset - 0.5f;
        }

        void SynchronizeSelection()
        {
            int selected = SelectedIndex;
            for (int i = 0; i < ItemCount; i++)
            {
                TabItem tab = GetContainerAt(i) as TabItem;
                if (tab != null)
                    tab.IsSelected = i == selected;
            }

            TabItem selectedTab = selected >= 0 && selected < ItemCount ? GetContainerAt(selected) as TabItem : null;
            object content = selectedTab != null ? selectedTab.Content
                : selected >= 0 && selected < ItemCount ? GetItemAt(selected) : null;
            // The tab's own ContentTemplate comes first, as Avalonia's SelectedContentTemplate.
            IDataTemplate template = (selectedTab != null ? selectedTab.ContentTemplate : null) ?? ContentTemplate;
            if (ReferenceEquals(content, _selectedContent) && ReferenceEquals(template, _appliedContentTemplate) &&
                (content == null) == (_contentHost.Content == null))
                return;

            _selectedContent = content;
            _appliedContentTemplate = template;
            VisualElement previous = _contentHost.Content as VisualElement;
            _contentHost.Content = null;
            int index = SelectedIndex;
            bool slide = previous != null && PageTransition != null && PageTransition.Frames > 0 && AnimationController != null &&
                         _previousIndex >= 0 && index >= 0 && index != _previousIndex;
            if (slide)
                StartSlide(previous, index > _previousIndex ? 1 : -1);
            else if (previous != null)
                previous.Dispose();
            _previousIndex = index;
            _contentHost.DataContext = content;
            _contentHost.Content = BuildContent(content, template);
            _contentByLookup = template == null && content != null && !(content is VisualElement);
            Invalidate(UiInvalidation.Measure | UiInvalidation.Render);
        }

        // Whether the shown content came from DataTemplates or text: looked up again once the control is in a tree.
        bool _contentByLookup;

        protected override void OnLoaded(Acrux.Interactivity.RoutedEventArgs e)
        {
            base.OnLoaded(e);
            if (_contentByLookup)
            {
                _selectedContent = null;
                SynchronizeSelection();
            }
        }

        VisualElement BuildContent(object content, IDataTemplate template)
        {
            _selectedContentTemplate = null;
            if (content == null)
                return null;
            IDataTemplate used;
            VisualElement built = DataTemplateExtensions.BuildContent(this, content, template, out used);
            _selectedContentTemplate = used;
            return built;
        }

        void StartSlide(VisualElement previous, int direction)
        {
            FinishSlide();
            _outgoing.Content = previous;
            _outgoing.Visible = true;
            _slideDirection = direction;
            _slide = 0f;
            this.RunAnimation(
                "TabPageSwitch",
                AnimationConflict.Replace,
                new Keyframe(() => _slide, value =>
                {
                    _slide = value;
                    Invalidate(UiInvalidation.Arrange);
                }, 1f, PageTransition.Frames, EasingMode.EaseInOutCubic),
                new ActionKeyframe(FinishSlide, false));
        }

        void FinishSlide()
        {
            _slide = 1f;
            var old = _outgoing.Content as VisualElement;
            _outgoing.Content = null;
            _outgoing.Visible = false;
            if (old != null)
                old.Dispose();
            Invalidate(UiInvalidation.Arrange);
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            if (VerticalStrip)
                return MeasureVertical(availableSize);
            float tabsWidth = base.MeasureOverride(new Vector2(float.PositiveInfinity, availableSize.Y)).X;
            Vector2 arrows = _scrollLeft.Measure(new Vector2(float.PositiveInfinity, availableSize.Y)) +
                _scrollRight.Measure(new Vector2(float.PositiveInfinity, availableSize.Y));
            bool overflow = tabsWidth > availableSize.X + 0.5f;
            Vector2 strip = _strip.Measure(new Vector2(
                overflow ? Deflate(availableSize.X, arrows.X) : availableSize.X, availableSize.Y));
            strip = new Vector2(overflow ? availableSize.X : strip.X, Math.Max(strip.Y, ItemsPanelRoot.DesiredSize.Y));
            Vector4 inset = BorderThickness + Padding;
            float horizontal = inset.X + inset.Z;
            float vertical = inset.Y + inset.W;
            Vector2 content = _contentHost.Measure(new Vector2(
                Deflate(availableSize.X, horizontal),
                Deflate(availableSize.Y, strip.Y + vertical)));
            if (_outgoing.Visible)
                _outgoing.Measure(new Vector2(Deflate(availableSize.X, horizontal), Deflate(availableSize.Y, strip.Y + vertical)));
            return new Vector2(
                Math.Max(strip.X, content.X + horizontal),
                strip.Y + content.Y + vertical);
        }

        Vector2 MeasureVertical(Vector2 availableSize)
        {
            base.MeasureOverride(new Vector2(availableSize.X, float.PositiveInfinity));
            _scrollLeft.Measure(Vector2.Zero);
            _scrollRight.Measure(Vector2.Zero);
            Vector2 strip = _strip.Measure(new Vector2(availableSize.X, availableSize.Y));
            float stripWidth = Math.Max(strip.X, ItemsPanelRoot.DesiredSize.X);
            Vector4 inset = BorderThickness + Padding;
            float horizontal = inset.X + inset.Z;
            float vertical = inset.Y + inset.W;
            var contentAvailable = new Vector2(Deflate(availableSize.X, stripWidth + horizontal), Deflate(availableSize.Y, vertical));
            Vector2 content = _contentHost.Measure(contentAvailable);
            if (_outgoing.Visible)
                _outgoing.Measure(contentAvailable);
            return new Vector2(stripWidth + content.X + horizontal, Math.Max(strip.Y, content.Y + vertical));
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            Dock placement = TabStripPlacement;
            if (placement != Dock.Top)
            {
                ArrangePlaced(bounds, placement);
                return;
            }
            float stripHeight = Math.Min(bounds.Height, ItemsPanelRoot.DesiredSize.Y);
            bool overflow = ItemsPanelRoot.DesiredSize.X > bounds.Width + 0.5f;
            if (_scrollLeft.Visible != overflow)
            {
                _scrollLeft.Visible = overflow;
                _scrollRight.Visible = overflow;
            }
            float leftWidth = overflow ? _scrollLeft.DesiredSize.X : 0f;
            float rightWidth = overflow ? _scrollRight.DesiredSize.X : 0f;
            _scrollLeft.ArrangeInSlot(new RectangleF(bounds.X, bounds.Y, leftWidth, stripHeight));
            _scrollRight.ArrangeInSlot(new RectangleF(bounds.Right - rightWidth, bounds.Y, rightWidth, stripHeight));
            _strip.ArrangeInSlot(new RectangleF(bounds.X + leftWidth, bounds.Y,
                Math.Max(0f, bounds.Width - leftWidth - rightWidth), stripHeight));
            if (_bringSelectedIntoView && SelectedIndex >= 0 && SelectedIndex < ItemCount)
            {
                VisualElement selected = GetContainerAt(SelectedIndex);
                if (selected != null)
                {
                    float origin = ItemsPanelRoot.Bounds.X;
                    _strip.BringIntoView(new RectangleF(selected.Bounds.X - origin, 0f, selected.Bounds.Width,
                        selected.Bounds.Height));
                    _bringSelectedIntoView = false;
                }
            }
            UpdateScrollButtons();
            _contentBounds = new RectangleF(bounds.X, bounds.Y + stripHeight, bounds.Width,
                Math.Max(0f, bounds.Height - stripHeight));
            ArrangePages();
        }

        // Bottom, Left and Right: the strip on that side (no scroll arrows for the vertical ones), the page beside it.
        void ArrangePlaced(RectangleF bounds, Dock placement)
        {
            if (placement == Dock.Bottom)
            {
                float stripHeight = Math.Min(bounds.Height, ItemsPanelRoot.DesiredSize.Y);
                bool overflow = ItemsPanelRoot.DesiredSize.X > bounds.Width + 0.5f;
                _scrollLeft.Visible = overflow;
                _scrollRight.Visible = overflow;
                float leftWidth = overflow ? _scrollLeft.DesiredSize.X : 0f;
                float rightWidth = overflow ? _scrollRight.DesiredSize.X : 0f;
                float stripY = bounds.Bottom - stripHeight;
                _scrollLeft.ArrangeInSlot(new RectangleF(bounds.X, stripY, leftWidth, stripHeight));
                _scrollRight.ArrangeInSlot(new RectangleF(bounds.Right - rightWidth, stripY, rightWidth, stripHeight));
                _strip.ArrangeInSlot(new RectangleF(bounds.X + leftWidth, stripY,
                    Math.Max(0f, bounds.Width - leftWidth - rightWidth), stripHeight));
                _contentBounds = new RectangleF(bounds.X, bounds.Y, bounds.Width, Math.Max(0f, bounds.Height - stripHeight));
                UpdateScrollButtons();
            }
            else
            {
                _scrollLeft.Visible = false;
                _scrollRight.Visible = false;
                float stripWidth = Math.Min(bounds.Width, Math.Max(_strip.DesiredSize.X, ItemsPanelRoot.DesiredSize.X));
                float stripX = placement == Dock.Left ? bounds.X : bounds.Right - stripWidth;
                _strip.ArrangeInSlot(new RectangleF(stripX, bounds.Y, stripWidth, bounds.Height));
                _contentBounds = new RectangleF(placement == Dock.Left ? bounds.X + stripWidth : bounds.X, bounds.Y,
                    Math.Max(0f, bounds.Width - stripWidth), bounds.Height);
            }
            if (_bringSelectedIntoView && SelectedIndex >= 0 && SelectedIndex < ItemCount)
            {
                VisualElement selected = GetContainerAt(SelectedIndex);
                if (selected != null)
                {
                    Vector2 origin = ItemsPanelRoot.Bounds.Position;
                    _strip.BringIntoView(new RectangleF(selected.Bounds.X - origin.X, selected.Bounds.Y - origin.Y,
                        selected.Bounds.Width, selected.Bounds.Height));
                    _bringSelectedIntoView = false;
                }
            }
            ArrangePages();
        }

        // The page in the content area; during a PageTransition the old and new pages side by side, sliding.
        void ArrangePages()
        {
            Vector4 inset = BorderThickness + Padding;
            var page = new RectangleF(
                _contentBounds.X + inset.X,
                _contentBounds.Y + inset.Y,
                Math.Max(0f, _contentBounds.Width - inset.X - inset.Z),
                Math.Max(0f, _contentBounds.Height - inset.Y - inset.W));
            if (!_outgoing.Visible)
            {
                _contentHost.ArrangeInSlot(page);
                return;
            }
            bool vertical = PageTransition != null && PageTransition.Orientation == SlideAxis.Vertical;
            Vector2 step = vertical ? new Vector2(0f, page.Height) : new Vector2(page.Width, 0f);
            Vector2 incoming = step * (_slideDirection * (1f - _slide));
            Vector2 leaving = -step * (_slideDirection * _slide);
            _contentHost.ArrangeInSlot(new RectangleF(page.X + incoming.X, page.Y + incoming.Y, page.Width, page.Height));
            _outgoing.ArrangeInSlot(new RectangleF(page.X + leaving.X, page.Y + leaving.Y, page.Width, page.Height));
        }

        protected override void DrawSelf(RenderContext context)
        {
            context.Fill(_contentBounds, Background);
            context.Border(_contentBounds, BorderBrush, BorderThickness);
        }

        // Sliding pages stay inside the content area.
        protected override IDisposable BeginChildDraw(RenderContext context, VisualElement child)
        {
            return _outgoing.Visible && (ReferenceEquals(child, _contentHost) || ReferenceEquals(child, _outgoing))
                ? context.PushClip(_contentBounds)
                : null;
        }

        static float Deflate(float available, float amount)
        {
            return float.IsPositiveInfinity(available) ? available : Math.Max(0f, available - amount);
        }
    }

    /// <summary>
    /// A tab header in a <see cref="TabControl"/> strip; its <see cref="Content"/> is shown while selected. Its look comes from the theme's ControlTemplate, which presents the header in PART_ContentPresenter.
    /// </summary>
    public class TabItem : TemplatedControl
    {
        static TabItem() { }

        public static readonly StyledProperty<bool> IsSelectedProperty =
            StyledProperty.Register<TabItem, bool>(nameof(IsSelected), false, UiInvalidation.Render);
        public new static readonly StyledProperty<BackgroundBrush> BackgroundProperty =

            TemplatedControl.BackgroundProperty.AddOwner<TabItem>(new SolidColorBrush(Color.Transparent), UiInvalidation.Render);
        public new static readonly StyledProperty<Color> BorderBrushProperty =

            TemplatedControl.BorderBrushProperty.AddOwner<TabItem>(Color.Transparent, UiInvalidation.Render);
        public new static readonly StyledProperty<Vector4> BorderThicknessProperty =

            TemplatedControl.BorderThicknessProperty.AddOwner<TabItem>(Vector4.Zero, UiInvalidation.Measure);
        public new static readonly StyledProperty<Vector4> CornerRadiusProperty =

            TemplatedControl.CornerRadiusProperty.AddOwner<TabItem>(Vector4.Zero, UiInvalidation.Render);
        public new static readonly StyledProperty<Vector4> PaddingProperty =

            TemplatedControl.PaddingProperty.AddOwner<TabItem>(Vector4.Zero, UiInvalidation.Measure);
        public new static readonly StyledProperty<float> FontSizeProperty =

            TemplatedControl.FontSizeProperty.AddOwner<TabItem>(float.NaN, UiInvalidation.Measure);
        public static readonly StyledProperty<Dock> TabStripPlacementProperty =
            StyledProperty.Register<TabItem, Dock>(nameof(TabStripPlacement), Dock.Top, UiInvalidation.Style);
        public static readonly StyledProperty<IDataTemplate> HeaderTemplateProperty =
            StyledProperty.Register<TabItem, IDataTemplate>(nameof(HeaderTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<object> IconProperty =
            StyledProperty.Register<TabItem, object>(nameof(Icon), null, UiInvalidation.Measure);
        public static readonly StyledProperty<IDataTemplate> IconTemplateProperty =
            StyledProperty.Register<TabItem, IDataTemplate>(nameof(IconTemplate), null, UiInvalidation.Measure);
        /// <summary>ContentControl.ContentTemplate: builds this tab's page, before the TabControl's ContentTemplate.</summary>
        public static readonly StyledProperty<IDataTemplate> ContentTemplateProperty =
            StyledProperty.Register<TabItem, IDataTemplate>(nameof(ContentTemplate), null, UiInvalidation.None);
        /// <summary>Where the header sits across the tab (Stretch: the theme's layout).</summary>
        public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
            StyledProperty.Register<TabItem, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Stretch, UiInvalidation.Arrange);
        /// <summary>Where the header sits down the tab (Stretch: the theme's layout).</summary>
        public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
            StyledProperty.Register<TabItem, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Stretch, UiInvalidation.Arrange);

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

        object _header;
        VisualElement _headerVisual;
        ContentPresenter _presenter;
        ContentPresenter _iconPresenter;
        bool _ownsHeaderText;
        bool _headerFromTemplate;

        /// <summary>The strip side of the owning TabControl (set by it; styles select on it).</summary>
        public Dock TabStripPlacement
        {
            get { return GetValue(TabStripPlacementProperty); }
            set { SetValue(TabStripPlacementProperty, value); }
        }

        /// <summary>Builds the header's visual when Header is not a visual.</summary>
        public IDataTemplate HeaderTemplate
        {
            get { return GetValue(HeaderTemplateProperty); }
            set { SetValue(HeaderTemplateProperty, value); }
        }

        /// <summary>Shown before the header (in the template's PART_IconPresenter): a visual, or a value shown through
        /// <see cref="IconTemplate"/>.</summary>
        public object Icon
        {
            get { return GetValue(IconProperty); }
            set { SetValue(IconProperty, value); }
        }

        public IDataTemplate IconTemplate
        {
            get { return GetValue(IconTemplateProperty); }
            set { SetValue(IconTemplateProperty, value); }
        }

        public object Header
        {
            get { return _header; }
            set
            {
                if (ReferenceEquals(_header, value))
                    return;
                _header = value;
                ApplyHeader();
            }
        }

        void ApplyHeader()
        {
            object value = _header;
            {
                VisualElement visual = value as VisualElement;
                IDataTemplate template = HeaderTemplate;
                if (visual != null)
                {
                    _ownsHeaderText = false;
                    _headerFromTemplate = false;
                    SetHeaderVisual(visual);
                }
                else if (value != null && template != null)
                {
                    VisualElement built = template.Build(value);
                    if (built != null && built.DataContext == null)
                        built.DataContext = value;
                    _ownsHeaderText = false;
                    _headerFromTemplate = true;
                    SetHeaderVisual(built);
                }
                else if (_ownsHeaderText || _headerVisual == null || _headerFromTemplate)
                {
                    _ownsHeaderText = true;
                    _ownsHeaderText = true;
                    _headerFromTemplate = false;
                    TextBlock text = _headerVisual as TextBlock ?? new TextBlock();
                    text.Text = value == null ? string.Empty : value.ToString();
                    SetHeaderVisual(text);
                    ApplyFontSize();
                }
            }
        }

        void ApplyIcon()
        {
            if (_iconPresenter == null)
                return;
            _iconPresenter.ContentTemplate = IconTemplate;
            _iconPresenter.Content = Icon;
            _iconPresenter.Visible = Icon != null;
        }

        object _content;

        /// <summary>The tab's page: its item by default; shown (through ContentTemplate) while the tab is selected.</summary>
        public object Content
        {
            get { return _content; }
            set
            {
                if (ReferenceEquals(_content, value))
                    return;
                _content = value;
                if (Owner != null)
                    Owner.TabContentChanged(this);
            }
        }

        public bool IsSelected
        {
            get { return GetValue(IsSelectedProperty); }
            set { SetValue(IsSelectedProperty, value); }
        }







        public override bool AcceptsKeyboardFocus => true;

        internal TabControl Owner { get; set; }

        // Uses a header built by the owning TabControl; text headers follow FontSize.
        internal void SetGeneratedHeader(VisualElement visual, bool isText)
        {
            _ownsHeaderText = isText;
            SetHeaderVisual(visual);
        }

        void SetHeaderVisual(VisualElement visual)
        {
            if (ReferenceEquals(_headerVisual, visual))
                return;
            DetachHeader();
            _headerVisual = visual;
            AttachHeader();
            Invalidate(UiInvalidation.Measure);
        }

        void AttachHeader()
        {
            if (_headerVisual == null)
                return;
            if (_presenter != null)
                _presenter.Content = _headerVisual;
            else if (_headerVisual.Parent == null)
                AddChild(_headerVisual);
        }

        void DetachHeader()
        {
            if (_headerVisual == null)
                return;
            if (_presenter != null && ReferenceEquals(_presenter.Content, _headerVisual))
                _presenter.Content = null;
            else if (ReferenceEquals(_headerVisual.Parent, this))
                RemoveChild(_headerVisual);
        }

        protected override void OnApplyTemplate()
        {
            DetachHeader();
            _presenter = GetTemplateChild<ContentPresenter>("PART_ContentPresenter");
            _iconPresenter = GetTemplateChild<ContentPresenter>("PART_IconPresenter");
            AttachHeader();
            ApplyIcon();
        }

        protected override void OnTemplateChanging()
        {
            DetachHeader();
            if (_iconPresenter != null)
                _iconPresenter.Content = null;
            _presenter = null;
            _iconPresenter = null;
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == IsSelectedProperty)
                PseudoClasses.Set(PseudoClassNames.Selected, IsSelected);
            else if (property == FontSizeProperty)
                ApplyFontSize();
            else if (property == HeaderTemplateProperty)
                ApplyHeader();
            else if (property == IconProperty || property == IconTemplateProperty)
                ApplyIcon();
            else if (property == ContentTemplateProperty && Owner != null)
                Owner.TabContentChanged(this);
        }

        void ApplyFontSize()
        {
            TextBlock text = _headerVisual as TextBlock;
            if (_ownsHeaderText && text != null && !float.IsNaN(FontSize))
                text.FontSize = FontSize;
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            ArrangeTemplate(bounds);
            if (_headerVisual != null && ReferenceEquals(_headerVisual.Parent, this))
            {
                Vector4 padding = Padding;
                if (HorizontalContentAlignment != HorizontalAlignment.Stretch || VerticalContentAlignment != VerticalAlignment.Stretch)
                    ContentSlot.ArrangeAligned(_headerVisual, bounds, padding, HorizontalContentAlignment, VerticalContentAlignment);
                else
                    _headerVisual.ArrangeInSlot(new RectangleF(bounds.X + padding.X, bounds.Y + padding.Y,
                        Math.Max(0f, bounds.Width - padding.X - padding.Z),
                        Math.Max(0f, bounds.Height - padding.Y - padding.W)));
            }
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return true;
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Selected, IsSelected);
            PseudoClasses.Set(PseudoClassNames.Pressed, IsPressed);
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            if (clicked && Owner != null)
                Owner.Select(this);
        }

        internal override void KeyboardInput(IInputSource input)
        {
            if (input == null || Owner == null)
                return;
            if (Owner.SearchText(input.TextInput))
                return;
            if (input.IsNewKeyPressed(Key.Enter) || input.IsNewKeyPressed(Key.Space))
                Owner.Select(this);
            else if (input.IsNewKeyPressed(Key.Left) || input.IsNewKeyPressed(Key.Up))
                Owner.MoveSelection(-1);
            else if (input.IsNewKeyPressed(Key.Right) || input.IsNewKeyPressed(Key.Down))
                Owner.MoveSelection(1);
        }
    }
}
