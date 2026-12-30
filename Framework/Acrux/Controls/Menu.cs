using System;
using System.Collections.Generic;
using Acrux.Controls.Shapes;
using Acrux.Core;
using Acrux.Core.Input;
using Acrux.Core.Invalidation;
using Acrux.Interactivity;
using Acrux.Core.PropertySystem;
using Acrux.Layout;
using Acrux.Rendering;
using Acrux.Styling;
using VRageMath;

namespace Acrux.Controls
{
    /// <summary>Avalonia's MenuItemToggleType: whether a menu item is a plain command, a check box or a radio button.</summary>
    public enum MenuItemToggleType
    {
        None,
        CheckBox,
        Radio
    }

    /// <summary>
    /// Menu: a horizontal bar of top-level <see cref="MenuItem"/>s. Clicking an item with children opens its
    /// submenu; the whole open chain is one light-dismiss overlay, so a click on another top-level item switches menus.
    /// </summary>
    public class Menu : VisualElement, IOverlayProvider, ILightDismissOverlayProvider
    {
        public static readonly StyledProperty<BackgroundBrush> BackgroundProperty =
            StyledProperty.Register<Menu, BackgroundBrush>(nameof(Background), null, UiInvalidation.Render);

        readonly List<MenuItem> _openPath = new List<MenuItem>();
        readonly MenuOverlayLayer _layer;

        static Menu()
        {
            StylePropertyRegistry.Global.RegisterType<Menu>(nameof(Menu));
        }

        public Menu()
        {
            Items = new MenuItemCollection(this, null);
            _layer = new MenuOverlayLayer(this);
        }

        public BackgroundBrush Background
        {
            get { return GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public static readonly StyledProperty<Color> BorderBrushProperty =
            StyledProperty.Register<Menu, Color>(nameof(BorderBrush), Color.Transparent, UiInvalidation.Render);
        public static readonly StyledProperty<Vector4> BorderThicknessProperty =
            StyledProperty.Register<Menu, Vector4>(nameof(BorderThickness), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> PaddingProperty =
            StyledProperty.Register<Menu, Vector4>(nameof(Padding), Vector4.Zero, UiInvalidation.Measure);
        public static readonly StyledProperty<Vector4> CornerRadiusProperty =
            StyledProperty.Register<Menu, Vector4>(nameof(CornerRadius), Vector4.Zero, UiInvalidation.Render);

        /// <summary>Rounds the bar's background and border.</summary>
        public Vector4 CornerRadius
        {
            get { return GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }

        // Draws a rounded bar's background and border.
        Border _chrome;

        /// <summary>The menu bar's border color.</summary>
        public Color BorderBrush
        {
            get { return GetValue(BorderBrushProperty); }
            set { SetValue(BorderBrushProperty, value); }
        }

        public Vector4 BorderThickness
        {
            get { return GetValue(BorderThicknessProperty); }
            set { SetValue(BorderThicknessProperty, value); }
        }

        /// <summary>The room between the bar's border and its items.</summary>
        public Vector4 Padding
        {
            get { return GetValue(PaddingProperty); }
            set { SetValue(PaddingProperty, value); }
        }

        Vector4 Inset => Vector4.Max(Vector4.Zero, Padding) + Vector4.Max(Vector4.Zero, BorderThickness);

        public static readonly StyledProperty<ITemplate<Panel>> ItemsPanelProperty =
            StyledProperty.Register<Menu, ITemplate<Panel>>(nameof(ItemsPanel), null, UiInvalidation.Measure);

        /// <summary>ItemsControl.ItemsPanel: the panel the bar's items are laid out in (null: a row, as before).</summary>
        public ITemplate<Panel> ItemsPanel
        {
            get { return GetValue(ItemsPanelProperty); }
            set { SetValue(ItemsPanelProperty, value); }
        }

        // The panel built from ItemsPanel, holding the items; null while they are the menu's own children in a row.
        Panel _itemsPanel;

        void ApplyItemsPanel()
        {
            ITemplate<Panel> template = ItemsPanel;
            Panel next = template == null ? null : template.Build();
            if (ReferenceEquals(next, _itemsPanel))
                return;
            var items = (MenuItemCollection)Items;
            Panel previous = _itemsPanel;
            _itemsPanel = next;
            if (next != null)
                AddChild(next);
            items.Rehost(next ?? (VisualElement)this);
            if (previous != null)
                RemoveChild(previous);
        }

        public IList<MenuItem> Items { get; }

        public static readonly StyledProperty<System.Collections.IEnumerable> ItemsSourceProperty =
            StyledProperty.Register<Menu, System.Collections.IEnumerable>(nameof(ItemsSource), null);
        public static readonly StyledProperty<IDataTemplate> ItemTemplateProperty =
            StyledProperty.Register<Menu, IDataTemplate>(nameof(ItemTemplate), null);

        MenuItemsSource _itemsSource;

        /// <summary>ItemsControl.ItemsSource: each item becomes a MenuItem whose Header and DataContext are the item
        /// (a MenuItem item is used as is). It replaces Items while set.</summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return GetValue(ItemsSourceProperty); }
            set { SetValue(ItemsSourceProperty, value); }
        }

        /// <summary>ItemsControl.ItemTemplate: the header template of the MenuItems made for ItemsSource.</summary>
        public IDataTemplate ItemTemplate
        {
            get { return GetValue(ItemTemplateProperty); }
            set { SetValue(ItemTemplateProperty, value); }
        }

        /// <summary>ItemsControl.ItemCount: the number of items.</summary>
        public int ItemCount => Items.Count;

        void ItemsSourcePropertyChanged(IStyledProperty property)
        {
            if (property != ItemsSourceProperty && property != ItemTemplateProperty)
                return;
            if (_itemsSource == null)
                _itemsSource = new MenuItemsSource(Items, () => ItemsSource, () => ItemTemplate);
            _itemsSource.Refresh();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            ItemsSourcePropertyChanged(property);
            if (property == ItemsPanelProperty)
                ApplyItemsPanel();
        }

        public static readonly RoutedEvent<RoutedEventArgs> OpenedEvent =
            RoutedEvent.Register<Menu, RoutedEventArgs>(nameof(Opened), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<RoutedEventArgs> ClosedEvent =
            RoutedEvent.Register<Menu, RoutedEventArgs>(nameof(Closed), RoutingStrategies.Bubble);

        /// <summary>A submenu opened while none was.</summary>
        public event Action<object, RoutedEventArgs> Opened;
        /// <summary>The last open submenu closed.</summary>
        public event Action<object, RoutedEventArgs> Closed;

        void RaiseOpenChanged(bool wasOpen)
        {
            if (wasOpen == IsOpen)
                return;
            RoutedEvent<RoutedEventArgs> routed = IsOpen ? OpenedEvent : ClosedEvent;
            var e = new RoutedEventArgs(routed, this);
            Action<object, RoutedEventArgs> handler = IsOpen ? Opened : Closed;
            if (handler != null)
                handler(this, e);
            routed.RaiseClassHandlers(this, e);
        }

        internal IReadOnlyList<MenuItem> OpenPath => _openPath;

        public bool IsOpen => _openPath.Count > 0;

        public void Close()
        {
            if (_openPath.Count == 0)
                return;
            for (int i = 0; i < _openPath.Count; i++)
                _openPath[i].IsSubMenuOpen = false;
            _openPath.Clear();
            Invalidate(UiInvalidation.Render);
            RaiseOpenChanged(true);
        }

        internal void Activate(MenuItem item)
        {
            if (item.HasSubMenu)
            {
                Toggle(item);
                return;
            }
            item.Execute();
            if (!item.StaysOpenOnClick)
                Close();
        }

        void Toggle(MenuItem item)
        {
            bool wasOpen = IsOpen;
            ToggleCore(item);
            RaiseOpenChanged(wasOpen);
        }

        void ToggleCore(MenuItem item)
        {
            int level = item.Level;
            bool wasOpen = level < _openPath.Count && ReferenceEquals(_openPath[level], item);
            while (_openPath.Count > level)
            {
                _openPath[_openPath.Count - 1].IsSubMenuOpen = false;
                _openPath.RemoveAt(_openPath.Count - 1);
            }
            if (!wasOpen)
            {
                item.IsSubMenuOpen = true;
                _openPath.Add(item);
            }
            Invalidate(UiInvalidation.Render);
        }

        internal MenuItem TopLevelItemAt(Vector2 point)
        {
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Visible && Items[i].Bounds.Contains(point))
                    return Items[i];
            return null;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            if (_itemsPanel != null)
            {
                Vector4 panelInset = Inset;
                Vector2 panelSize = _itemsPanel.Measure(new Vector2(Math.Max(0f, availableSize.X - panelInset.X - panelInset.Z),
                    Math.Max(0f, availableSize.Y - panelInset.Y - panelInset.W)));
                return panelSize + new Vector2(panelInset.X + panelInset.Z, panelInset.Y + panelInset.W);
            }
            float width = 0f;
            float height = 0f;
            for (int i = 0; i < Items.Count; i++)
            {
                MenuItem item = Items[i];
                if (!item.Visible)
                    continue;
                Vector2 desired = item.Measure(new Vector2(float.PositiveInfinity, Math.Max(0f, availableSize.Y - Inset.Y - Inset.W)));
                width += desired.X;
                height = Math.Max(height, desired.Y);
            }
            Vector4 inset = Inset;
            return new Vector2(width + inset.X + inset.Z, height + inset.Y + inset.W);
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
            Vector4 inset = Inset;
            if (_itemsPanel != null)
            {
                _itemsPanel.ArrangeInSlot(new RectangleF(bounds.X + inset.X, bounds.Y + inset.Y,
                    Math.Max(0f, bounds.Width - inset.X - inset.Z), Math.Max(0f, bounds.Height - inset.Y - inset.W)));
                return;
            }
            float x = bounds.X + inset.X;
            float top = bounds.Y + inset.Y;
            float height = Math.Max(0f, bounds.Height - inset.Y - inset.W);
            for (int i = 0; i < Items.Count; i++)
            {
                MenuItem item = Items[i];
                if (!item.Visible)
                    continue;
                float width = item.DesiredSize.X;
                item.ArrangeInSlot(new RectangleF(x, top, width, height));
                x += width;
            }
        }

        protected override void DrawSelf(RenderContext context)
        {
            if (CornerRadius != Vector4.Zero)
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
                return;
            }
            BackgroundBrush background = Background;
            if (background != null)
                context.Fill(Bounds, background);
            if (BorderBrush.A > 0 && BorderThickness != Vector4.Zero)
                context.Border(Bounds, BorderBrush, BorderThickness);
        }

        bool IOverlayProvider.IsOverlayOpen => IsOpen && Visible;
        VisualElement IOverlayProvider.OverlayElement => _layer;
        void IOverlayProvider.UpdateOverlayLayout() { _layer.UpdateLayout(); }
        void IOverlayProvider.CloseOverlay() { Close(); }
        bool ILightDismissOverlayProvider.IsLightDismissEnabled => true;
        bool ILightDismissOverlayProvider.OverlayDismissEventPassThrough => false;

        internal sealed class MenuItemCollection : IList<MenuItem>
        {
            readonly List<MenuItem> _items = new List<MenuItem>();
            VisualElement _host;
            readonly MenuItem _parent;

            // Moves the items into another host (the panel ItemsPanel builds), in order.
            internal void Rehost(VisualElement host)
            {
                if (ReferenceEquals(host, _host))
                    return;
                for (int i = 0; i < _items.Count; i++)
                    _host.RemoveChild(_items[i]);
                _host = host;
                for (int i = 0; i < _items.Count; i++)
                    _host.AddChild(_items[i]);
            }

            public MenuItemCollection(VisualElement host, MenuItem parent)
            {
                _host = host;
                _parent = parent;
            }

            public int Count => _items.Count;
            public bool IsReadOnly => false;

            public MenuItem this[int index]
            {
                get { return _items[index]; }
                set
                {
                    RemoveAt(index);
                    Insert(index, value);
                }
            }

            public void Add(MenuItem item)
            {
                Insert(_items.Count, item);
            }

            public void Insert(int index, MenuItem item)
            {
                if (item == null)
                    throw new ArgumentNullException(nameof(item));
                _items.Insert(index, item);
                item.ParentItem = _parent;
                _host.AddChild(item);
                if (_parent != null)
                    _parent.ItemsChanged();
            }

            public void RemoveAt(int index)
            {
                MenuItem item = _items[index];
                _items.RemoveAt(index);
                item.ParentItem = null;
                _host.RemoveChild(item);
                if (_parent != null)
                    _parent.ItemsChanged();
            }

            public bool Remove(MenuItem item)
            {
                int index = _items.IndexOf(item);
                if (index < 0)
                    return false;
                RemoveAt(index);
                return true;
            }

            public void Clear()
            {
                while (_items.Count > 0)
                    RemoveAt(_items.Count - 1);
            }

            public int IndexOf(MenuItem item) => _items.IndexOf(item);
            public bool Contains(MenuItem item) => _items.Contains(item);
            public void CopyTo(MenuItem[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);
            public IEnumerator<MenuItem> GetEnumerator() => _items.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();
        }
    }

    /// <summary>Full-window layer holding the open submenus; clicks on the menu bar are routed back to its items.</summary>
    sealed class MenuOverlayLayer : VisualElement
    {
        readonly Menu _menu;

        public MenuOverlayLayer(Menu menu)
        {
            _menu = menu;
        }

        public void UpdateLayout()
        {
            VisualElement root = _menu;
            while (root.Parent != null)
                root = root.Parent;
            RectangleF area = root.Bounds;

            IReadOnlyList<MenuItem> path = _menu.OpenPath;
            if (!MatchesPath(path))
            {
                ClearChildren();
                // The layer is outside the tree: each panel takes its item's data context, as the item's children would.
                for (int i = 0; i < path.Count; i++)
                    AddChild(path[i].SubMenu).InheritDataContext(path[i].DataContext);
            }

            Measure(area.Size);
            Arrange(area);
            for (int i = 0; i < path.Count; i++)
            {
                MenuItem owner = path[i];
                VisualElement panel = owner.SubMenu;
                Vector2 size = panel.Measure(new Vector2(area.Width, area.Height));
                RectangleF anchor = owner.Bounds;
                float x = owner.Level == 0 ? anchor.X : anchor.Right;
                float y = owner.Level == 0 ? anchor.Bottom : anchor.Y;
                x = MathHelper.Clamp(x, area.X, Math.Max(area.X, area.Right - size.X));
                y = MathHelper.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - size.Y));
                panel.Arrange(new RectangleF(x, y, size.X, size.Y));
            }
        }

        bool MatchesPath(IReadOnlyList<MenuItem> path)
        {
            IReadOnlyList<VisualElement> children = LogicalChildren;
            if (children.Count != path.Count)
                return false;
            for (int i = 0; i < path.Count; i++)
                if (!ReferenceEquals(children[i], path[i].SubMenu))
                    return false;
            return true;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            return availableSize;
        }

        protected override void ArrangeChildren(RectangleF bounds)
        {
        }

        protected override bool HitTestSelf(Vector2 point)
        {
            return _menu.TopLevelItemAt(point) != null;
        }

        internal override bool OverlayContains(Vector2 point)
        {
            if (_menu.TopLevelItemAt(point) != null)
                return true;
            IReadOnlyList<VisualElement> panels = LogicalChildren;
            for (int i = 0; i < panels.Count; i++)
                if (panels[i].Visible && panels[i].Bounds.Contains(point))
                    return true;
            return false;
        }

        internal override void PointerReleasedCore(Vector2 point, bool clicked)
        {
            MenuItem item = clicked ? _menu.TopLevelItemAt(point) : null;
            if (item != null)
                _menu.Activate(item);
        }
    }

    /// <summary>
    /// MenuItem: a header, optional icon, and child items that open as a submenu. Leaf items run their
    /// command and close the menu. As in Avalonia, one whose header is "-" or a <see cref="Separator"/> is a separator
    /// (:separator): a line that cannot be picked. A '_' in a text header marks its access key: "_File" opens on Alt+F,
    /// and in an open menu the letter alone picks the item ("__" shows one '_'). The key is underlined while Alt is held,
    /// and until the menu closes when it was opened so.
    /// </summary>
    public class MenuItem : Button
    {
        // Whether this control counts as open in VisualTree's open-overlay count. Setting the open property to its default
        // (a first "close") reports a change too, so only real transitions may move the count.
        bool _overlayCounted;

        public static readonly StyledProperty<object> HeaderProperty =
            StyledProperty.Register<MenuItem, object>(nameof(Header), null, UiInvalidation.Measure);
        public static readonly StyledProperty<object> IconProperty =
            StyledProperty.Register<MenuItem, object>(nameof(Icon), null, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsSubMenuOpenProperty =
            StyledProperty.Register<MenuItem, bool>(nameof(IsSubMenuOpen), false, UiInvalidation.Render);
        public static readonly StyledProperty<IDataTemplate> HeaderTemplateProperty =
            StyledProperty.Register<MenuItem, IDataTemplate>(nameof(HeaderTemplate), null, UiInvalidation.Measure);
        public static readonly StyledProperty<MenuItemToggleType> ToggleTypeProperty =
            StyledProperty.Register<MenuItem, MenuItemToggleType>(nameof(ToggleType), MenuItemToggleType.None, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> IsCheckedProperty =
            StyledProperty.Register<MenuItem, bool>(nameof(IsChecked), false, UiInvalidation.Render);
        public static readonly StyledProperty<string> GroupNameProperty =
            StyledProperty.Register<MenuItem, string>(nameof(GroupName), null);
        public static readonly StyledProperty<KeyGesture> InputGestureProperty =
            StyledProperty.Register<MenuItem, KeyGesture>(nameof(InputGesture), null, UiInvalidation.Measure);
        public static readonly StyledProperty<bool> StaysOpenOnClickProperty =
            StyledProperty.Register<MenuItem, bool>(nameof(StaysOpenOnClick), false);

        public static readonly RoutedEvent<RoutedEventArgs> SubmenuOpenedEvent =
            RoutedEvent.Register<MenuItem, RoutedEventArgs>(nameof(SubmenuOpened), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerEventArgs> PointerEnteredItemEvent =
            RoutedEvent.Register<MenuItem, PointerEventArgs>(nameof(PointerEnteredItem), RoutingStrategies.Bubble);
        public static readonly RoutedEvent<PointerEventArgs> PointerExitedItemEvent =
            RoutedEvent.Register<MenuItem, PointerEventArgs>(nameof(PointerExitedItem), RoutingStrategies.Bubble);

        /// <summary>This item's submenu opened; bubbles through the items above it.</summary>
        public event Action<object, RoutedEventArgs> SubmenuOpened;
        /// <summary>The pointer entered this item; bubbles through the items above it.</summary>
        public event Action<object, PointerEventArgs> PointerEnteredItem;
        /// <summary>The pointer left this item; bubbles through the items above it.</summary>
        public event Action<object, PointerEventArgs> PointerExitedItem;

        readonly Border _subMenu;
        readonly StackPanel _subMenuItems;

        public static readonly StyledProperty<ITemplate<Panel>> ItemsPanelProperty =
            StyledProperty.Register<MenuItem, ITemplate<Panel>>(nameof(ItemsPanel), null, UiInvalidation.Measure);

        /// <summary>ItemsControl.ItemsPanel: the panel the submenu's items are laid out in (null: a column).</summary>
        public ITemplate<Panel> ItemsPanel
        {
            get { return GetValue(ItemsPanelProperty); }
            set { SetValue(ItemsPanelProperty, value); }
        }

        void ApplyItemsPanel()
        {
            ITemplate<Panel> template = ItemsPanel;
            Panel next = template == null ? null : template.Build();
            VisualElement host = next ?? (VisualElement)_subMenuItems;
            if (ReferenceEquals(_subMenu.Child, host))
                return;
            ((Menu.MenuItemCollection)Items).Rehost(host);
            _subMenu.Child = host;
        }
        readonly Grid _row;
        readonly Border _iconHost;
        readonly TextBlock _headerText;
        readonly TextBlock _gestureText;
        readonly Path _checkGlyph;
        readonly Border _radioGlyph;
        readonly Border _arrow;
        readonly Separator _separator = new Separator();
        VisualElement _headerVisual;
        VisualElement _iconVisual;

        static MenuItem()
        {
            StylePropertyRegistry.Global.RegisterType<MenuItem>(nameof(MenuItem));
        }

        public MenuItem()
        {
            _subMenuItems = new StackPanel();
            _subMenu = new Border { Child = _subMenuItems, StyleClass = "menu-dropdown" };
            Items = new Menu.MenuItemCollection(_subMenuItems, this);

            _iconHost = new Border { StyleClass = "menu-icon-host", IsVisible = false };
            _headerText = new TextBlock { StyleClass = "menu-header", VerticalAlignment = VerticalAlignment.Center };
            _gestureText = new TextBlock { StyleClass = "menu-gesture", VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
            _checkGlyph = new Path
            {
                StyleClass = "menu-check",
                Data = Acrux.Media.Geometry.Parse("M1 6 L5 10 L11 2"),
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _radioGlyph = new Border
            {
                StyleClass = "menu-radio",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _arrow = new Border
            {
                StyleClass = "menu-arrow",
                IsVisible = false,
                OpacityMask = new ImageBrush("RightArrow") { Stretch = Stretch.Uniform }
            };
            _row = new Grid();
            _row.SetColumnDefinitions(GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto);
            _row.Set(_iconHost, 0, 0);
            _row.Set(_headerText, 1, 0);
            _row.Set(_gestureText, 2, 0);
            _row.Set(_arrow, 3, 0);
            PointerEntered += (sender, e) => BubbleItemEvent(PointerEnteredItemEvent, e, (item, args) => Invoke(item.PointerEnteredItem, item, args));
            PointerExited += (sender, e) => BubbleItemEvent(PointerExitedItemEvent, e, (item, args) => Invoke(item.PointerExitedItem, item, args));
            Content = _row;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
        }

        public object Header
        {
            get { return GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }

        public new object Icon
        {
            get { return GetValue(IconProperty); }
            set { SetValue(IconProperty, value); }
        }

        public bool IsSubMenuOpen
        {
            get { return GetValue(IsSubMenuOpenProperty); }
            set { SetValue(IsSubMenuOpenProperty, value); }
        }

        public IList<MenuItem> Items { get; }

        /// <summary>Builds the header from a non-visual Header value (else it shows as text).</summary>
        public IDataTemplate HeaderTemplate
        {
            get { return GetValue(HeaderTemplateProperty); }
            set { SetValue(HeaderTemplateProperty, value); }
        }

        /// <summary>A plain command, a check box (a click toggles IsChecked) or a radio button (a click checks it and
        /// unchecks the others of its group).</summary>
        public MenuItemToggleType ToggleType
        {
            get { return GetValue(ToggleTypeProperty); }
            set { SetValue(ToggleTypeProperty, value); }
        }

        public bool IsChecked
        {
            get { return GetValue(IsCheckedProperty); }
            set { SetValue(IsCheckedProperty, value); }
        }

        /// <summary>The radio group: items of the same menu with this name; without one, the item's siblings.</summary>
        public string GroupName
        {
            get { return GetValue(GroupNameProperty); }
            set { SetValue(GroupNameProperty, value); }
        }

        /// <summary>The shortcut shown beside the header (shown only: it does not run the command).</summary>
        public KeyGesture InputGesture
        {
            get { return GetValue(InputGestureProperty); }
            set { SetValue(InputGestureProperty, value); }
        }

        /// <summary>Whether a click leaves the menu open (for check boxes toggled in a row, say).</summary>
        public bool StaysOpenOnClick
        {
            get { return GetValue(StaysOpenOnClickProperty); }
            set { SetValue(StaysOpenOnClickProperty, value); }
        }

        public bool HasSubMenu => Items.Count > 0;

        public static readonly StyledProperty<System.Collections.IEnumerable> ItemsSourceProperty =
            StyledProperty.Register<MenuItem, System.Collections.IEnumerable>(nameof(ItemsSource), null);
        public static readonly StyledProperty<IDataTemplate> ItemTemplateProperty =
            StyledProperty.Register<MenuItem, IDataTemplate>(nameof(ItemTemplate), null);

        MenuItemsSource _itemsSource;

        /// <summary>ItemsControl.ItemsSource: each item becomes a MenuItem whose Header and DataContext are the item
        /// (a MenuItem item is used as is). It replaces Items while set.</summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return GetValue(ItemsSourceProperty); }
            set { SetValue(ItemsSourceProperty, value); }
        }

        /// <summary>ItemsControl.ItemTemplate: the header template of the MenuItems made for ItemsSource.</summary>
        public IDataTemplate ItemTemplate
        {
            get { return GetValue(ItemTemplateProperty); }
            set { SetValue(ItemTemplateProperty, value); }
        }

        /// <summary>ItemsControl.ItemCount: the number of items.</summary>
        public int ItemCount => Items.Count;

        void ItemsSourcePropertyChanged(IStyledProperty property)
        {
            if (property != ItemsSourceProperty && property != ItemTemplateProperty)
                return;
            if (_itemsSource == null)
                _itemsSource = new MenuItemsSource(Items, () => ItemsSource, () => ItemTemplate);
            _itemsSource.Refresh();
        }


        public bool IsTopLevel => ParentItem == null;

        internal MenuItem ParentItem { get; set; }

        internal int Level => ParentItem == null ? 0 : ParentItem.Level + 1;

        internal Border SubMenu => _subMenu;

        internal Menu OwnerMenu
        {
            get
            {
                MenuItem top = this;
                while (top.ParentItem != null)
                    top = top.ParentItem;
                for (VisualElement current = top.Parent; current != null; current = current.Parent)
                {
                    var menu = current as Menu;
                    if (menu != null)
                        return menu;
                }
                return null;
            }
        }

        internal void ItemsChanged()
        {
            UpdateArrow();
            Invalidate(UiInvalidation.Measure);
        }

        internal void Execute()
        {
            ApplyToggle();
            base.OnClick();
        }

        // A check box flips; a radio button checks itself and unchecks the rest of its group.
        void ApplyToggle()
        {
            if (ToggleType == MenuItemToggleType.CheckBox)
                IsChecked = !IsChecked;
            else if (ToggleType == MenuItemToggleType.Radio)
            {
                foreach (MenuItem other in RadioGroup())
                {
                    if (!ReferenceEquals(other, this) && other.ToggleType == MenuItemToggleType.Radio)
                        other.IsChecked = false;
                }
                IsChecked = true;
            }
        }

        IEnumerable<MenuItem> RadioGroup()
        {
            string group = GroupName;
            if (string.IsNullOrEmpty(group))
            {
                IList<MenuItem> siblings = Siblings();
                if (siblings != null)
                    foreach (MenuItem sibling in siblings)
                        if (string.IsNullOrEmpty(sibling.GroupName))
                            yield return sibling;
                yield break;
            }
            IList<MenuItem> roots = RootItems();
            if (roots == null)
                yield break;
            var pending = new Stack<MenuItem>(roots);
            while (pending.Count > 0)
            {
                MenuItem item = pending.Pop();
                if (item.GroupName == group)
                    yield return item;
                foreach (MenuItem child in item.Items)
                    pending.Push(child);
            }
        }

        IList<MenuItem> Siblings()
        {
            if (ParentItem != null)
                return ParentItem.Items;
            return RootItems();
        }

        IList<MenuItem> RootItems()
        {
            Menu menu = OwnerMenu;
            if (menu != null)
                return menu.Items;
            ContextMenu contextMenu = OwnerContextMenu;
            return contextMenu != null ? contextMenu.Items : null;
        }

        void BubbleItemEvent(RoutedEvent<PointerEventArgs> routed, PointerEventArgs source, Action<MenuItem, PointerEventArgs> raise)
        {
            var e = new PointerEventArgs(routed, this);
            for (MenuItem item = this; item != null && !e.Handled; item = item.ParentItem)
            {
                raise(item, e);
                routed.RaiseClassHandlers(item, e);
            }
        }

        static void Invoke<TArgs>(Action<object, TArgs> handler, object sender, TArgs e) where TArgs : RoutedEventArgs
        {
            if (handler != null && !e.Handled)
                handler(sender, e);
        }

        internal ContextMenu OwnerContextMenu
        {
            get
            {
                for (VisualElement current = Parent; current != null; current = current.Parent)
                {
                    var menu = current as ContextMenu;
                    if (menu != null)
                        return menu;
                }
                return null;
            }
        }

        bool IsSeparator => Header as string == "-" || Header is Separator;

        internal char HeaderAccessKey { get; private set; }

        protected override bool HitTestSelf(Vector2 point)
        {
            return !IsSeparator && base.HitTestSelf(point);
        }

        protected override void OnClick()
        {
            if (!IsEffectivelyEnabled || IsSeparator)
                return;
            Menu menu = OwnerMenu;
            ContextMenu contextMenu = menu == null ? OwnerContextMenu : null;
            if (menu != null)
                menu.Activate(this);
            else if (contextMenu != null)
                contextMenu.Activate(this);
            else
                base.OnClick();
        }

        protected override void OnPropertyChanged(IStyledProperty property)
        {
            base.OnPropertyChanged(property);
            ItemsSourcePropertyChanged(property);
            if (property == ItemsPanelProperty)
                ApplyItemsPanel();
            if (property == IsSubMenuOpenProperty && _overlayCounted != IsSubMenuOpen)
            {
                _overlayCounted = IsSubMenuOpen;
                VisualTree.OverlayOpenChanged(_overlayCounted);
                if (IsSubMenuOpen)
                {
                    var e = new RoutedEventArgs(SubmenuOpenedEvent, this);
                    for (MenuItem item = this; item != null && !e.Handled; item = item.ParentItem)
                    {
                        Invoke(item.SubmenuOpened, item, e);
                        SubmenuOpenedEvent.RaiseClassHandlers(item, e);
                    }
                }
            }
            if (property == HeaderProperty || property == HeaderTemplateProperty)
                UpdateHeader();
            else if (property == IconProperty || property == ToggleTypeProperty || property == IsCheckedProperty)
                UpdateIcon();
            else if (property == InputGestureProperty)
            {
                KeyGesture gesture = InputGesture;
                _gestureText.Text = gesture == null ? string.Empty : gesture.ToString();
                _gestureText.IsVisible = gesture != null;
            }
            if (property == IsCheckedProperty || property == ToggleTypeProperty || property == HeaderProperty)
                UpdatePseudoClasses();
        }

        protected override void UpdatePseudoClasses()
        {
            base.UpdatePseudoClasses();
            PseudoClasses.Set(PseudoClassNames.Open, IsSubMenuOpen);
            PseudoClasses.Set(PseudoClassNames.Checked, IsChecked);
            PseudoClasses.Set(":separator", IsSeparator);
            PseudoClasses.Set(":toggle", ToggleType == MenuItemToggleType.CheckBox);
            PseudoClasses.Set(":radio", ToggleType == MenuItemToggleType.Radio);
            UpdateArrow();
        }

        void UpdateHeader()
        {
            bool separator = IsSeparator;
            VisualElement content = separator ? Header as Separator ?? _separator : (VisualElement)_row;
            if (!ReferenceEquals(Content, content))
                Content = content;
            object header = separator ? null : Header;
            HeaderAccessKey = '\0';
            var visual = header as VisualElement;
            IDataTemplate template = HeaderTemplate;
            if (visual == null && header != null && template != null)
                visual = template.Build(header);
            if (_headerVisual != null && !ReferenceEquals(_headerVisual, visual))
                _row.RemoveChild(_headerVisual);
            _headerVisual = visual;
            if (visual != null)
            {
                if (!ReferenceEquals(visual.Parent, _row))
                    _row.Set(visual, 1, 0);
                _headerText.IsVisible = false;
                return;
            }
            char key;
            Acrux.Controls.Documents.InlineCollection inlines;
            _headerText.Text = AccessKey.Parse(header == null ? string.Empty : header.ToString(), out key, out inlines);
            _headerText.Inlines = inlines;
            HeaderAccessKey = key;
            _headerText.IsVisible = true;
        }

        void UpdateIcon()
        {
            object icon = Icon;
            VisualElement visual = icon as VisualElement;
            string texture = icon as string;
            if (visual == null && !string.IsNullOrEmpty(texture))
                visual = new Border
                {
                    StyleClass = "menu-icon",
                    OpacityMask = new ImageBrush(texture) { Stretch = Stretch.Uniform }
                };
            // Without an icon, a check box or radio item shows its mark there (the space stays when unchecked).
            if (visual == null && ToggleType != MenuItemToggleType.None)
            {
                visual = ToggleType == MenuItemToggleType.CheckBox ? (VisualElement)_checkGlyph : _radioGlyph;
                _checkGlyph.IsVisible = IsChecked;
                _radioGlyph.IsVisible = IsChecked;
            }
            _iconVisual = visual;
            _iconHost.Child = visual;
            _iconHost.IsVisible = visual != null;
        }

        void UpdateArrow()
        {
            bool visible = HasSubMenu && !IsTopLevel;
            if (_arrow.IsVisible != visible)
                _arrow.IsVisible = visible;
        }
    }
}
